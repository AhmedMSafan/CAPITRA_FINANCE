using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

/// <summary>Ask for a reversal: why, and the approver when the maker picks one.</summary>
public sealed record ColReverseDto(string? Reason, string? PickedApprover = null);

/// <summary>
/// Reversals after approval in Collection (agreed with Ahmed, 22 Dec 2026): a legal fee, a repossession not sold, and the sale of the
/// repossessed goods. A Collections supervisor asks with a reason; it waits for approval in the Inbox when Collection settings › Approvals ask
/// for it (default Yes), otherwise it is done at once. The approver approves (the reversal is done) or rejects (nothing changes).
/// </summary>
public sealed class ColReversalService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay, IUserDirectory users,
    GlPostingApi gl, LndLoanService loans, IServiceProvider services)
{
    public const string FeeReverse = "COL_LEGAL_FEE_REVERSE";
    public const string RepossessionReverse = "COL_REPOSSESSION_REVERSE";
    public const string SaleReverse = "COL_REPOSSESSION_SALE_REVERSE";
    public const string Pending = "PENDING";
    public const string Reversed = "REVERSED";
    public static readonly string[] Codes = [FeeReverse, RepossessionReverse, SaleReverse];

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    private static string N(decimal v) => v.ToString("#,0.00", CultureInfo.InvariantCulture);

    private async Task CheckSupervisorAsync(CancellationToken ct)
    {
        if (!await users.HasPermissionAsync(User, Permissions.Collection.Assign, ct)) throw new BusinessRuleException("Only a Collections supervisor reverses it.");
    }

    private static string ReasonOf(ColReverseDto dto)
    {
        var reason = (dto.Reason ?? "").Trim();
        return reason.Length == 0 ? throw BusinessValidationException.For("reason", "Enter why it is reversed.") : Cut(reason, 500);
    }

    // ================================================================ legal fee

    /// <summary>Why the fee cannot be reversed, or null.</summary>
    public static string? FeeBlocked(ColLegalFee f) =>
        f.ReversalStatusCode == Reversed ? "The fee is already reversed."
        : f.ReversalStatusCode == Pending ? "A reversal of this fee already waits for approval."
        : f.GlTranSetId is null ? "The fee has no GL entry to reverse."
        : f.PaidAmount > 0 ? "The customer has paid part or all of this fee; it cannot be reversed."
        : f.LawyerPaidAmount > 0 ? "Treasury has paid the lawyer of this fee. Reverse that lawyer payment first in Transaction Posting."
        : null;

    public async Task<string> RequestFeeAsync(long feeId, ColReverseDto dto, CancellationToken ct)
    {
        await CheckSupervisorAsync(ct);
        var reason = ReasonOf(dto);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var f = await db.Set<ColLegalFee>().FirstOrDefaultAsync(x => x.FeeId == feeId, ct) ?? throw new NotFoundException($"Legal fee {feeId} was not found.");
        if (FeeBlocked(f) is { } blocked) throw new BusinessRuleException(blocked);
        f.ReversalStatusCode = Pending;
        f.ReversalReason = reason;
        f.ReversalRequestedBy = User;
        f.ReversalRequestedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        string message;
        if (await Approvals.IsNeededAsync(FeeReverse, ct))
        {
            var loan = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == f.LoanId).Select(x => x.LoanNumber).FirstAsync(ct);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == f.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(FeeReverse, f.FeeId, loan, $"Reverse the legal fee {f.FeeName} of {loan}", f.Amount, client, dto.PickedApprover), ct);
            message = "Reversal sent to the Inbox for approval.";
        }
        else
        {
            await ApplyFeeAsync(f, ct);
            message = "Legal fee reversed.";
        }
        if (tx is not null) await tx.CommitAsync(ct);
        return message;
    }

    /// <summary>The approver's decision (the Inbox). The caller's transaction holds it.</summary>
    public async Task DecideFeeAsync(long feeId, bool approve, CancellationToken ct)
    {
        var f = await db.Set<ColLegalFee>().FirstOrDefaultAsync(x => x.FeeId == feeId, ct) ?? throw new NotFoundException($"Legal fee {feeId} was not found.");
        if (f.ReversalStatusCode != Pending) throw new BusinessRuleException("No reversal of this fee waits for approval.");
        if (!approve) { Clear(f); await db.SaveChangesAsync(ct); return; }
        f.ReversalStatusCode = null;
        if (FeeBlocked(f) is { } blocked) throw new BusinessRuleException(blocked);
        await ApplyFeeAsync(f, ct);
    }

    private static void Clear(ColLegalFee f)
    {
        f.ReversalStatusCode = null; f.ReversalReason = null; f.ReversalRequestedBy = null; f.ReversalRequestedAt = null;
    }

    private async Task ApplyFeeAsync(ColLegalFee f, CancellationToken ct)
    {
        var day = await businessDay.PostingDateAsync(ct);
        await GlTranSetReversal.ReverseAsync(db, gl, f.GlTranSetId!, day, $"Legal fee {f.FeeName} reversed: {f.ReversalReason}", ct);
        f.ReversalStatusCode = Reversed;
        f.ReversedBy = User;
        f.ReversedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    // ================================================================ repossession and sale

    /// <summary>What a reversal of the finance's latest repossession would undo: REPOSSESSION, SALE, or null with the reason it cannot.</summary>
    private static (string? Kind, string? Blocked) KindOf(ColRepossession r)
    {
        if (r.ReversalStatusCode == Pending) return (null, "A reversal already waits for approval.");
        if (r.StatusCode is "APPROVED" or "TAKEN" && r.SaleStatusCode == "PENDING") return (null, "A sale waits for approval. Reject it first.");
        if (r.StatusCode is "APPROVED" or "TAKEN") return ("REPOSSESSION", null);
        if (r.StatusCode == "SOLD" && r.SaleStatusCode == "POSTED") return ("SALE", null);
        return (null, "Only an approved repossession or a posted sale can be reversed.");
    }

    public async Task<string> RequestRepossessionAsync(long loanId, ColReverseDto dto, CancellationToken ct)
    {
        await CheckSupervisorAsync(ct);
        var reason = ReasonOf(dto);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var r = await db.Set<ColRepossession>().Where(x => x.LoanId == loanId).OrderByDescending(x => x.RepossessionId).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("This finance has no repossession.");
        var (kind, blocked) = KindOf(r);
        if (kind is null) throw new BusinessRuleException(blocked!);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstAsync(x => x.LoanId == loanId, ct);
        if (kind == "SALE") await SaleBlockedAsync(r, loan, ct);
        r.ReversalStatusCode = Pending;
        r.ReversalKindCode = kind;
        r.ReversalReason = reason;
        r.ReversalRequestedBy = User;
        r.ReversalRequestedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        var type = kind == "SALE" ? SaleReverse : RepossessionReverse;
        string message;
        if (await Approvals.IsNeededAsync(type, ct))
        {
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == r.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(type, r.RepossessionId, loan.LoanNumber,
                kind == "SALE" ? $"Reverse the sale of the repossessed goods of {loan.LoanNumber}" : $"Reverse the repossession of {loan.LoanNumber}",
                kind == "SALE" ? r.SalePrice : null, client, dto.PickedApprover), ct);
            message = "Reversal sent to the Inbox for approval.";
        }
        else
        {
            await ApplyRepossessionAsync(r, ct);
            message = kind == "SALE" ? "Sale reversed: the finance is active again." : "Repossession reversed.";
        }
        if (tx is not null) await tx.CommitAsync(ct);
        return message;
    }

    /// <summary>The approver's decision (the Inbox). The caller's transaction holds it.</summary>
    public async Task DecideRepossessionAsync(long repossessionId, bool approve, CancellationToken ct)
    {
        var r = await db.Set<ColRepossession>().FirstOrDefaultAsync(x => x.RepossessionId == repossessionId, ct)
            ?? throw new NotFoundException("The repossession was not found.");
        if (r.ReversalStatusCode != Pending) throw new BusinessRuleException("No reversal of this repossession waits for approval.");
        if (!approve)
        {
            r.ReversalStatusCode = null; r.ReversalKindCode = null; r.ReversalReason = null; r.ReversalRequestedBy = null; r.ReversalRequestedAt = null;
            await db.SaveChangesAsync(ct);
            return;
        }
        await ApplyRepossessionAsync(r, ct);
    }

    /// <summary>A sale is reversed only while the finance is closed by it and the bills as they were are kept.</summary>
    private async Task<LndPaymentUndo> SaleBlockedAsync(ColRepossession r, LndLoan loan, CancellationToken ct)
    {
        if (loan.StatusCode != St.Closed) throw new BusinessRuleException($"Finance {loan.LoanNumber} is {loan.StatusCode.ToLowerInvariant()}; the sale cannot be reversed.");
        var ev = await db.Set<LndLoanEvent>().AsNoTracking()
            .Where(x => x.LoanId == loan.LoanId && x.SourceDocumentType == "COL_REPOSSESSION" && x.SourceDocumentId == r.RepossessionId && x.EventCode == "SETTLEMENT")
            .OrderByDescending(x => x.LoanEventId).FirstOrDefaultAsync(ct);
        if (ev?.ReversalData is null) throw new BusinessRuleException("This sale was posted before sales could be reversed; it cannot be reversed here.");
        return JsonSerializer.Deserialize<LndPaymentUndo>(ev.ReversalData)!;
    }

    private async Task ApplyRepossessionAsync(ColRepossession r, CancellationToken ct)
    {
        var day = await businessDay.PostingDateAsync(ct);
        if (r.ReversalKindCode == "SALE")
        {
            if (r.StatusCode != "SOLD" || r.SaleStatusCode != "POSTED") throw new BusinessRuleException("The sale is no longer posted.");
            var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == r.LoanId, ct);
            var undo = await SaleBlockedAsync(r, loan, ct);
            var price = r.SalePrice ?? 0;
            var surplus = r.Surplus ?? 0;
            var ts = r.GlTranSetId!;
            await GlTranSetReversal.ReverseAsync(db, gl, ts, day, $"Sale of the repossessed goods of {loan.LoanNumber} reversed: {r.ReversalReason}", ct);
            // the bills as they were before the sale settled them
            var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);
            foreach (var b in undo.Before)
                if (schedule.FirstOrDefault(x => x.InstallmentId == b.InstallmentId) is { } i)
                {
                    i.PrincipalDueAmount = b.PrincipalDue; i.PrincipalPaidAmount = b.PrincipalPaid;
                    i.InterestDueAmount = b.InterestDue; i.InterestPaidAmount = b.InterestPaid;
                    i.ChargesDueAmount = b.ChargesDue; i.ChargesPaidAmount = b.ChargesPaid;
                    i.InsuranceDueAmount = b.InsuranceDue; i.InsurancePaidAmount = b.InsurancePaid;
                    i.LateFeeDueAmount = b.LateFeeDue; i.LateFeePaidAmount = b.LateFeePaid;
                    i.StatusCode = b.StatusCode; i.PaidDate = b.PaidDate;
                }
            if (r.AccountId is long acc)
                await TrsAccountBook.MoveAsync(db, acc, day, -price, "COL_REPOSSESSION_REVERSE", $"RPS-{loan.LoanNumber}",
                    $"Sale of the repossessed goods of {loan.LoanNumber} reversed", ts, ct);
            if (surplus > 0 && r.SurplusRule != "INCOME")
                await ColCustomerAccountBook.MoveAsync(db, loan.ClientId, day, -surplus, "COL_REPOSSESSION_REVERSE", null, $"RPS-{loan.LoanNumber}",
                    $"Surplus of the sale of the repossessed goods of {loan.LoanNumber} reversed", ts, ct);
            db.Set<LndLoanEvent>().Add(new LndLoanEvent
            {
                LoanId = loan.LoanId, EventCode = "SALE_REVERSED", EventDate = day, EventAmount = price, GlTranSetId = ts,
                SourceDocumentType = "COL_REPOSSESSION", SourceDocumentId = r.RepossessionId,
                Notes = Cut($"Sale of the repossessed goods for {N(price)} reversed: {r.ReversalReason}", 1000),
            });
            // back to the goods taken back: the sale can be entered again
            r.StatusCode = "TAKEN";
            r.SaleStatusCode = null; r.SaleDate = null; r.Buyer = null; r.SalePrice = null; r.AccountId = null; r.SurplusRule = null; r.SaleBy = null;
            r.SaleApprovedBy = null; r.SaleApprovedAt = null; r.ResaleLoss = null; r.Surplus = null; r.GlTranSetId = null;
            r.ReversalStatusCode = Reversed;
            r.ReversedBy = User;
            r.ReversedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await loans.ChangeStatusAsync(loan.LoanId, St.Active, Cut($"Sale of the repossessed goods reversed ({ts}): {r.ReversalReason}", 500), null, ct);
            return;
        }
        if (r.StatusCode is not ("APPROVED" or "TAKEN") || r.SaleStatusCode == "PENDING") throw new BusinessRuleException("The repossession can no longer be reversed.");
        // a repossession stopped: end of day runs the finance again (interest and late fees)
        r.StatusCode = Reversed;
        r.ReversalStatusCode = Reversed;
        r.ReversedBy = User;
        r.ReversedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    // ================================================================ the approval screen

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken ct)
    {
        if (typeCode == FeeReverse)
        {
            var f = await db.Set<ColLegalFee>().AsNoTracking().FirstOrDefaultAsync(x => x.FeeId == entityId, ct) ?? throw new NotFoundException("The legal fee was not found.");
            var loan = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == f.LoanId).Select(x => x.LoanNumber).FirstAsync(ct);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == f.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            return new([new("Finance", loan), new("Customer", client ?? "—"), new("Fee", f.FeeName), new("Amount", N(f.Amount)),
                    new("Charged to", f.ChargedToCode == ColLegalService.Customer ? "Customer" : "Company"), new("GL of the fee", f.GlTranSetId ?? "—"),
                    new("Reason", f.ReversalReason ?? "—")],
                ["On approval, the fee's GL entry is reversed and the fee is no longer due."], "Open the finance's collection page", "collection-case",
                new Dictionary<string, string> { ["loanId"] = f.LoanId.ToString(CultureInfo.InvariantCulture) }, "tab=legal");
        }
        var r = await db.Set<ColRepossession>().AsNoTracking().FirstOrDefaultAsync(x => x.RepossessionId == entityId, ct)
            ?? throw new NotFoundException("The repossession was not found.");
        var number = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == r.LoanId).Select(x => x.LoanNumber).FirstAsync(ct);
        var name = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == r.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var facts = new List<WfeApprovalFactDto> { new("Finance", number), new("Customer", name ?? "—") };
        var changes = new List<string>();
        if (typeCode == SaleReverse)
        {
            facts.Add(new("Buyer", r.Buyer ?? "—"));
            facts.Add(new("Sale price", N(r.SalePrice ?? 0)));
            facts.Add(new("GL of the sale", r.GlTranSetId ?? "—"));
            changes.Add("On approval, the sale's GL is reversed, the money leaves the bank account, the bills are as they were before the sale and the finance is active again.");
            changes.Add("The goods stay taken back: the sale can be entered again.");
        }
        else
        {
            facts.Add(new("Repossession opened", r.OpenedDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture)));
            facts.Add(new("Status", r.StatusCode == "TAKEN" ? "Goods taken back" : "Approved"));
            changes.Add("On approval, the repossession stops and end of day runs the finance again (interest and late fees).");
        }
        facts.Add(new("Reason", r.ReversalReason ?? "—"));
        return new(facts, changes, "Open the finance's collection page", "collection-case",
            new Dictionary<string, string> { ["loanId"] = r.LoanId.ToString(CultureInfo.InvariantCulture) }, "tab=repossession");
    }
}
