using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using P = Capitra.Application.Modules.Lnd.LndParameterCatalog.Codes;

namespace Capitra.Application.Modules.Lnd;

/// <summary>A bill with late fees still due: what can be waived on it.</summary>
public sealed record LndLateFeeBillDto(long InstallmentId, int InstallmentNo, DateOnly DueDate, decimal LateFeeLeft);

/// <summary>A waiver as Pay Customer Dues shows it.</summary>
public sealed record LndLateFeeWaiverDto(long WaiverId, string StatusCode, decimal Amount, string ReasonCode, string? Notes, string RequestedBy, DateTime RequestedAt,
    string? DecidedBy, DateTime? DecidedAt, string? RejectReason, DateOnly? WaivedDate, string? GlTranSetId, string? ReversalReason, string? Waiting,
    bool CanReverse, string? CannotReverseReason);

/// <summary>Waive late fees on a finance: its bills with late fees, the most that can be waived, the waiver waiting and the ones done.</summary>
public sealed record LndLateFeeWaiverViewDto(bool Allowed, string? Problem, bool ReasonRequired, decimal LateFeesDue, decimal MaxAmount, decimal MaxPct,
    IReadOnlyList<LndLateFeeBillDto> Bills, LndLateFeeWaiverDto? Waiting, IReadOnlyList<LndLateFeeWaiverDto> Done);

public sealed record LndLateFeeWaiverLineDto(int InstallmentNo, decimal Amount);

/// <summary>Ask for a waiver: the amount per bill, why, and the approver when the maker picks one.</summary>
public sealed record LndLateFeeWaiverRequestDto(IReadOnlyList<LndLateFeeWaiverLineDto>? Lines, string? ReasonCode, string? Notes, long? DocumentId,
    string? PickedApprover = null);

/// <summary>Ask for a waiver's reversal: why, and the approver when the maker picks one.</summary>
public sealed record LndLateFeeWaiverReverseDto(string? Reason, string? PickedApprover = null);

/// <summary>
/// Waive late fees (Ahmed, 22 Dec 2026): a transaction of its own in Pay Customer Dues. The late fees already charged on a finance's bills are
/// waived, all or part, bill by bill, with a reason; it waits for approval in the Inbox (LND_LATE_FEE_WAIVER, Consumer finance settings ›
/// Approvals, default Yes). On approval the bills' late fees come down and the waiver is posted by the product's rule LND_SETTLEMENT_WAIVER (its
/// late fee lines: LATE_FEE_WAIVED, and LATE_FEE_SUSPENSE_WAIVED for the part held in suspense). A rejection changes nothing. Once done, a
/// Collections supervisor can ask to reverse it (LND_LATE_FEE_WAIVER_REVERSE): the fees and the GL are put back. CF parameters: allowed, the
/// most that can be waived (% of the late fees due), and whether a reason is required.
/// </summary>
public sealed class LndLateFeeWaiverService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay, ILndParameters parameters,
    AdmProductEventRuleService rules, ProductActionPosting posting, GlPostingApi gl, IUserDirectory users, LndLoanService loans, IServiceProvider services)
{
    public const string WaiverApproval = "LND_LATE_FEE_WAIVER";
    public const string ReverseApproval = "LND_LATE_FEE_WAIVER_REVERSE";
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string ReversePending = "REVERSE_PENDING";
    public const string Reversed = "REVERSED";

    public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["HARDSHIP"] = "Hardship", ["OUR_ERROR"] = "Our error", ["GOODWILL"] = "Goodwill", ["OTHER"] = "Other",
    };

    private const string Cf = LndParameterCatalog.ConsumerFinance;

    private sealed record Line(long Id, int No, decimal Amount);

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private DateOnly Today => LndLoanService.CairoToday(clock);

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    private static string N(decimal v) => v.ToString("#,0.00", CultureInfo.InvariantCulture);

    private async Task<bool> OnAsync(string code, CancellationToken ct) => await parameters.ValueAsync(code, Cf, Today, ct) == "true";

    private static List<Line> LinesOf(LndLateFeeWaiver w) => JsonSerializer.Deserialize<List<Line>>(w.LinesJson) ?? [];

    private static decimal Left(LndInstallment i) => i.LateFeeDueAmount - i.LateFeePaidAmount;

    // ================================================================ reading

    public async Task<LndLateFeeWaiverViewDto> ViewAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var bills = await BillsAsync(loanId, true, ct);
        var due = bills.Sum(x => x.LateFeeLeft);
        var pct = await parameters.NumberAsync(P.LateFeeWaiverMaxPct, Cf, Today, ct) ?? 100;
        var allowed = await OnAsync(P.LateFeeWaiverAllowed, ct);
        var problem = !allowed ? "Waiving late fees is switched off (Consumer Finance Parameters › Late fee waiver)."
            : loan.StatusCode != LndLoanService.Statuses.Active ? "Late fees are waived only on an active finance." : null;
        var waivers = await db.Set<LndLateFeeWaiver>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.LateFeeWaiverId).ToListAsync(ct);
        var canReverse = await users.HasPermissionAsync(User, Permissions.Collection.Assign, ct);
        var list = new List<LndLateFeeWaiverDto>();
        foreach (var w in waivers) list.Add(await ToDtoAsync(w, loan, canReverse, ct));
        return new(allowed, problem, await OnAsync(P.LateFeeWaiverReason, ct), due, Money.Round(due * pct / 100m), pct,
            [.. bills.Select(x => new LndLateFeeBillDto(x.InstallmentId, x.InstallmentNo, x.DueDate, Left(x)))],
            list.FirstOrDefault(x => x.StatusCode == Pending), [.. list.Where(x => x.StatusCode != Pending)]);
    }

    private async Task<List<LndInstallment>> BillsAsync(long loanId, bool readOnly, CancellationToken ct)
    {
        var q = db.Set<LndInstallment>().Where(x => x.LoanId == loanId && x.StatusCode != LndEod.Rescheduled && x.LateFeeDueAmount > x.LateFeePaidAmount);
        return await (readOnly ? q.AsNoTracking() : q).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
    }

    private async Task<LndLateFeeWaiverDto> ToDtoAsync(LndLateFeeWaiver w, LndLoan loan, bool supervisor, CancellationToken ct)
    {
        string? waiting = null;
        if (w.StatusCode is Pending or ReversePending)
        {
            var open = await Approvals.OpenOfAsync(w.StatusCode == Pending ? WaiverApproval : ReverseApproval, w.LateFeeWaiverId, ct);
            waiting = open is { } o ? $"In the Inbox · with {o.With}" : "Waiting for approval";
        }
        var blocked = w.StatusCode != Approved ? "Not done" : !supervisor ? "Only a Collections supervisor reverses it." : ReverseBlocked(w, loan);
        return new(w.LateFeeWaiverId, w.StatusCode, w.WaiverAmount, w.ReasonCode, w.Notes, w.CreatedBy, w.CreatedAt, w.DecidedBy, w.DecidedAt, w.RejectReason,
            w.WaivedDate, w.GlTranSetId, w.ReversalReason, waiting, blocked is null, w.StatusCode == Approved ? blocked : null);
    }

    /// <summary>Why a done waiver cannot be reversed, or null.</summary>
    private static string? ReverseBlocked(LndLateFeeWaiver w, LndLoan loan) =>
        loan.StatusCode != LndLoanService.Statuses.Active ? "The finance is no longer active."
        : w.SuspenseAmount > 0 && !loan.IsNonAccrual ? "Part of the waiver was in suspense and the finance has left non-accrual since; it cannot be reversed."
        : null;

    // ================================================================ asking

    public async Task<string> RequestAsync(long loanId, LndLateFeeWaiverRequestDto dto, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var view = await ViewAsync(loanId, ct);
        if (view.Problem is not null) throw new BusinessRuleException(view.Problem);
        if (view.Waiting is not null) throw new BusinessRuleException("A waiver of this finance already waits for approval.");
        var reason = (dto.ReasonCode ?? "").Trim().ToUpperInvariant();
        var notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : Cut(dto.Notes.Trim(), 1000);
        if (view.ReasonRequired && !Reasons.ContainsKey(reason)) throw BusinessValidationException.For("reasonCode", "Choose the reason.");
        if (reason.Length > 0 && !Reasons.ContainsKey(reason)) throw BusinessValidationException.For("reasonCode", "Choose the reason.");
        if (reason == "OTHER" && notes is null) throw BusinessValidationException.For("notes", "Write the reason.");
        if (dto.DocumentId is { } doc && !await db.Set<LndLoanDocument>().AnyAsync(x => x.DocumentId == doc && x.LoanId == loanId && x.IsActive, ct))
            throw BusinessValidationException.For("documentId", "The document was not found on this finance.");

        var lines = new List<Line>();
        foreach (var l in (dto.Lines ?? []).Where(x => x.Amount != 0))
        {
            var bill = view.Bills.FirstOrDefault(x => x.InstallmentNo == l.InstallmentNo)
                ?? throw BusinessValidationException.For("lines", $"Bill {l.InstallmentNo} has no late fee due.");
            var amount = Money.Round(l.Amount);
            if (amount < 0 || amount > bill.LateFeeLeft)
                throw BusinessValidationException.For("lines", $"Bill {l.InstallmentNo}: waive between 0 and {N(bill.LateFeeLeft)}.");
            if (lines.Any(x => x.No == l.InstallmentNo)) throw BusinessValidationException.For("lines", $"Bill {l.InstallmentNo} is entered twice.");
            if (amount > 0) lines.Add(new(bill.InstallmentId, bill.InstallmentNo, amount));
        }
        var total = lines.Sum(x => x.Amount);
        if (total <= 0) throw BusinessValidationException.For("lines", "Enter the late fee to waive on at least one bill.");
        if (total > view.MaxAmount) throw BusinessValidationException.For("lines", $"At most {N(view.MaxAmount)} can be waived ({view.MaxPct.ToString("0.##", CultureInfo.InvariantCulture)}% of the late fees due).");

        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == loanId, ct);
        var w = new LndLateFeeWaiver
        {
            LoanId = loanId, ReasonCode = reason.Length == 0 ? "OTHER" : reason, Notes = notes, DocumentId = dto.DocumentId, WaiverAmount = total,
            LinesJson = JsonSerializer.Serialize(lines), StatusCode = Pending,
        };
        db.Add(w);
        History(loan, $"Late fee waiver {N(total)} asked for by {User}: {Reasons.GetValueOrDefault(w.ReasonCode, w.ReasonCode)}"
            + $" (bills {string.Join(", ", lines.Select(x => x.No))})" + (notes is null ? "." : $". {notes}"));
        await db.SaveChangesAsync(ct);
        string message;
        if (await Approvals.IsNeededAsync(WaiverApproval, ct))
        {
            await Approvals.RequestAsync(new(WaiverApproval, w.LateFeeWaiverId, loan.LoanNumber, $"Waive late fees {N(total)} on {loan.LoanNumber}", total,
                await ClientAsync(loan, ct), dto.PickedApprover), ct);
            message = "Waiver sent to the Inbox for approval.";
        }
        else
        {
            await ApproveAsync(w.LateFeeWaiverId, null, ct);
            message = "Late fees waived.";
        }
        if (tx is not null) await tx.CommitAsync(ct);
        return message;
    }

    /// <summary>The approver approves (the Inbox), or it is done at once with no approval asked for: the fees come down and the waiver is posted.</summary>
    internal async Task ApproveAsync(long waiverId, string? comment, CancellationToken ct)
    {
        var w = await db.Set<LndLateFeeWaiver>().FirstAsync(x => x.LateFeeWaiverId == waiverId, ct);
        if (w.StatusCode != Pending) throw new BusinessRuleException("No waiver of this finance waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == w.LoanId, ct);
        if (loan.StatusCode != LndLoanService.Statuses.Active) throw new BusinessRuleException("Late fees are waived only on an active finance.");
        var day = await businessDay.PostingDateAsync(ct);
        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);
        var byId = schedule.ToDictionary(x => x.InstallmentId);
        // checked again: a payment may have paid part of the fees while it waited
        foreach (var l in LinesOf(w))
        {
            if (!byId.TryGetValue(l.Id, out var i) || i.StatusCode == LndEod.Rescheduled || Left(i) < l.Amount)
                throw new BusinessRuleException($"The late fee of bill {l.No} changed while the waiver waited. Reject it and ask again.");
        }
        var suspense = Math.Min(Math.Max(0, loan.LateFeeSuspenseAmount), w.WaiverAmount);
        w.GlTranSetId = await PostAsync(loan, w, w.WaiverAmount - suspense, suspense, day, ct);
        foreach (var l in LinesOf(w))
        {
            var i = byId[l.Id];
            i.LateFeeDueAmount -= l.Amount;
            LndReplay.SetStatus(i, day);
        }
        loan.LateFeeSuspenseAmount -= suspense;
        w.SuspenseAmount = suspense;
        w.StatusCode = Approved;
        w.DecidedBy = User;
        w.DecidedAt = clock.UtcNow;
        w.WaivedDate = day;
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "WAIVER", EventDate = day, EventAmount = w.WaiverAmount, GlTranSetId = w.GlTranSetId,
            SourceDocumentType = "LND_LATE_FEE_WAIVER", SourceDocumentId = w.LateFeeWaiverId,
            Notes = Cut($"Late fees waived {N(w.WaiverAmount)} (asked by {w.CreatedBy}, approved by {User})"
                + (suspense > 0 ? $", of which {N(suspense)} was in suspense." : "."), 1000),
        });
        History(loan, $"Late fees {N(w.WaiverAmount)} waived, approved by {User}" + (string.IsNullOrWhiteSpace(comment) ? "." : $": {comment.Trim()}"));
        await db.SaveChangesAsync(ct);
        // the late fees were all that was left: the finance is fully repaid
        if (schedule.All(x => x.StatusCode is "PAID" or LndEod.Rescheduled))
            await loans.ChangeStatusAsync(loan.LoanId, LndLoanService.Statuses.Closed, "Fully repaid: the late fees left were waived.", null, ct);
    }

    /// <summary>The approver rejects (the Inbox): nothing changes, the reason is kept.</summary>
    internal async Task RejectAsync(long waiverId, string? reason, CancellationToken ct)
    {
        var w = await db.Set<LndLateFeeWaiver>().FirstAsync(x => x.LateFeeWaiverId == waiverId, ct);
        if (w.StatusCode != Pending) throw new BusinessRuleException("No waiver of this finance waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == w.LoanId, ct);
        w.StatusCode = Rejected;
        w.DecidedBy = User;
        w.DecidedAt = clock.UtcNow;
        w.RejectReason = Cut(string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim(), 500);
        History(loan, $"Late fee waiver {N(w.WaiverAmount)} rejected by {User}: {w.RejectReason}");
        await db.SaveChangesAsync(ct);
    }

    private async Task<string?> PostAsync(LndLoan loan, LndLateFeeWaiver w, decimal income, decimal suspense, DateOnly day, CancellationToken ct)
    {
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        var plan = await rules.PlanByCodeAsync(product.ProductCode, LndSettlement.RuleCode, day, ct)
            ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndSettlement.RuleCode}. Add it in Admin > Business Lines > "
                + "Consumer Finance > the product's Accounting rules (see setup-collections-phase2-gl.sql).");
        var amounts = LndSettlement.AmountCodes.ToDictionary(c => c, _ => 0m);
        amounts["LATE_FEE_WAIVED"] = income;
        amounts["LATE_FEE_SUSPENSE_WAIVED"] = suspense;
        var lines = LndGl.Lines(plan, amounts, LndSettlement.AmountCodes, "a late fee waiver");
        var doc = new ProductActionDocument(WaiverApproval, w.LateFeeWaiverId.ToString(CultureInfo.InvariantCulture), $"LFW-{loan.LoanNumber}", day,
            loan.CurrencyCode, $"Late fees of finance {loan.LoanNumber} waived: {N(w.WaiverAmount)}");
        try
        {
            return await posting.PostLinesAsync(plan, lines, ColCustomerAccountBook.TranSetCode, "Late fee waiver", "3100", product.BusinessLineCode, doc, ct,
                ColCustomerAccountBook.Source);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting of the waiver failed, nothing was waived: {GlPostingApi.CleanMessage(ex.Message)}");
        }
    }

    // ================================================================ reversal

    public async Task<string> RequestReverseAsync(long loanId, long waiverId, LndLateFeeWaiverReverseDto dto, CancellationToken ct)
    {
        if (!await users.HasPermissionAsync(User, Permissions.Collection.Assign, ct)) throw new BusinessRuleException("Only a Collections supervisor reverses it.");
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw BusinessValidationException.For("reason", "Enter why it is reversed.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var w = await db.Set<LndLateFeeWaiver>().FirstOrDefaultAsync(x => x.LateFeeWaiverId == waiverId && x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Waiver {waiverId} was not found.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == w.LoanId, ct);
        if (w.StatusCode != Approved) throw new BusinessRuleException(w.StatusCode == ReversePending ? "A reversal of this waiver already waits for approval." : "Only a done waiver is reversed.");
        if (ReverseBlocked(w, loan) is { } blocked) throw new BusinessRuleException(blocked);
        w.StatusCode = ReversePending;
        w.ReversalReason = Cut(reason, 500);
        w.ReversalRequestedBy = User;
        w.ReversalRequestedAt = clock.UtcNow;
        History(loan, $"Reversal of the late fee waiver {N(w.WaiverAmount)} asked for by {User}: {w.ReversalReason}");
        await db.SaveChangesAsync(ct);
        string message;
        if (await Approvals.IsNeededAsync(ReverseApproval, ct))
        {
            await Approvals.RequestAsync(new(ReverseApproval, w.LateFeeWaiverId, loan.LoanNumber, $"Reverse the late fee waiver {N(w.WaiverAmount)} of {loan.LoanNumber}",
                w.WaiverAmount, await ClientAsync(loan, ct), dto.PickedApprover), ct);
            message = "Reversal sent to the Inbox for approval.";
        }
        else
        {
            await ApproveReverseAsync(w.LateFeeWaiverId, ct);
            message = "Waiver reversed.";
        }
        if (tx is not null) await tx.CommitAsync(ct);
        return message;
    }

    /// <summary>The approver approves the reversal (the Inbox): the GL is reversed and the late fees are due again.</summary>
    internal async Task ApproveReverseAsync(long waiverId, CancellationToken ct)
    {
        var w = await db.Set<LndLateFeeWaiver>().FirstAsync(x => x.LateFeeWaiverId == waiverId, ct);
        if (w.StatusCode != ReversePending) throw new BusinessRuleException("No reversal of this waiver waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == w.LoanId, ct);
        if (ReverseBlocked(w, loan) is { } blocked) throw new BusinessRuleException(blocked);
        var day = await businessDay.PostingDateAsync(ct);
        if (w.GlTranSetId is { } ts) await GlTranSetReversal.ReverseAsync(db, gl, ts, day, $"Late fee waiver of {loan.LoanNumber} reversed: {w.ReversalReason}", ct);
        var ids = LinesOf(w).Select(x => x.Id).ToList();
        var byId = await db.Set<LndInstallment>().Where(x => ids.Contains(x.InstallmentId)).ToDictionaryAsync(x => x.InstallmentId, ct);
        foreach (var l in LinesOf(w))
        {
            var i = byId[l.Id];
            i.LateFeeDueAmount += l.Amount;
            LndReplay.SetStatus(i, day);
        }
        loan.LateFeeSuspenseAmount += w.SuspenseAmount;
        w.StatusCode = Reversed;
        w.ReversedBy = User;
        w.ReversedAt = clock.UtcNow;
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "WAIVER_REVERSED", EventDate = day, EventAmount = w.WaiverAmount, GlTranSetId = w.GlTranSetId,
            SourceDocumentType = "LND_LATE_FEE_WAIVER", SourceDocumentId = w.LateFeeWaiverId,
            Notes = Cut($"Late fee waiver {N(w.WaiverAmount)} reversed (asked by {w.ReversalRequestedBy}, approved by {User}): {w.ReversalReason}", 1000),
        });
        History(loan, $"Late fee waiver {N(w.WaiverAmount)} reversed, approved by {User}: the late fees are due again.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The approver rejects the reversal (the Inbox): the waiver stays done.</summary>
    internal async Task RejectReverseAsync(long waiverId, string? reason, CancellationToken ct)
    {
        var w = await db.Set<LndLateFeeWaiver>().FirstAsync(x => x.LateFeeWaiverId == waiverId, ct);
        if (w.StatusCode != ReversePending) throw new BusinessRuleException("No reversal of this waiver waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == w.LoanId, ct);
        History(loan, $"Reversal of the late fee waiver {N(w.WaiverAmount)} rejected by {User}: {(string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim())}");
        w.StatusCode = Approved;
        w.ReversalReason = null;
        w.ReversalRequestedBy = null;
        w.ReversalRequestedAt = null;
        await db.SaveChangesAsync(ct);
    }

    // ================================================================ the approval screen

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long waiverId, CancellationToken ct)
    {
        var w = await db.Set<LndLateFeeWaiver>().AsNoTracking().FirstAsync(x => x.LateFeeWaiverId == waiverId, ct);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstAsync(x => x.LoanId == w.LoanId, ct);
        var bills = await BillsAsync(loan.LoanId, true, ct);
        var facts = new List<WfeApprovalFactDto>
        {
            new("Finance", loan.LoanNumber), new("Customer", await ClientAsync(loan, ct) ?? "—"),
            new("Days late", loan.DaysLate.ToString(CultureInfo.InvariantCulture)), new("Late fees due now", N(bills.Sum(Left))),
            new("Waive", N(w.WaiverAmount)), new("Bills", string.Join(", ", LinesOf(w).Select(x => $"{x.No}: {N(x.Amount)}"))),
            new("Reason", Reasons.GetValueOrDefault(w.ReasonCode, w.ReasonCode)), new("Notes", w.Notes ?? "—"),
            new("Document", w.DocumentId is null ? "None" : "On the finance's documents"), new("Asked by", w.CreatedBy),
        };
        string note;
        if (typeCode == ReverseApproval)
        {
            facts.Add(new("Reverse, why", w.ReversalReason ?? "—"));
            facts.Add(new("Reversal asked by", w.ReversalRequestedBy ?? "—"));
            note = "On approval, the waiver's GL is reversed and the late fees are due again on the bills.";
        }
        else note = "On approval, the late fees come down on the bills and the waiver is posted (the part in suspense comes out of suspense).";
        return new(facts, [note], "Open the finance", "lnd-loan", new Dictionary<string, string> { ["loanId"] = loan.LoanId.ToString(CultureInfo.InvariantCulture) });
    }

    private async Task<string?> ClientAsync(LndLoan loan, CancellationToken ct) =>
        await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);

    private void History(LndLoan loan, string reason) =>
        db.Set<LndLoanStatusHist>().Add(new LndLoanStatusHist
        {
            LoanId = loan.LoanId, FromStatusCode = loan.StatusCode, ToStatusCode = loan.StatusCode, Reason = Cut(reason, 1000),
        });
}
