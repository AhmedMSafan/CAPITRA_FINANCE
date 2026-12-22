using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Lnd;

/// <summary>Where a finance's final clearance stands, for its page.</summary>
public sealed record LndClearanceDto(string? StatusCode, string? ClearanceNo, string? RequestedBy, DateTime? RequestedAt, string? ClearedBy, DateTime? ClearedAt,
    string? RejectReason, string? Waiting, bool CanAsk, string? CannotAskReason, int PapersHeld);

/// <summary>Ask for final clearance: the approver when the maker picks one.</summary>
public sealed record LndClearanceRequestDto(string? PickedApprover = null);

/// <summary>The clearance letter as printed: its number, and Copy after the first print.</summary>
public sealed record LndClearancePrintDto(string ClearanceNo, DateTime ClearedAt, string ClearedBy, bool IsCopy);

/// <summary>
/// Final clearance confirmed by a second user (RFP 5.C.5; Ahmed, 22 Dec 2026). A closed finance with nothing due is asked for clearance; a second
/// user checks it in the Inbox (approval type LND_CLEARANCE, Consumer finance settings › Approvals, default Yes). On approval the finance is
/// cleared and its letter numbered CLR-yyyy-000001; the letter prints only then, later prints say Copy. A rejection keeps its reason. With
/// LND.CLEARANCE_PAPERS_BACK on (default), every commercial paper must be handed back first.
/// </summary>
public sealed class LndClearanceService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, IModuleSettings settings, IServiceProvider services)
{
    public const string ClearanceApproval = "LND_CLEARANCE";
    public const string Pending = "PENDING";
    public const string Cleared = "CLEARED";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    public async Task<LndClearanceDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var held = await HeldAsync(loanId, ct);
        var blocked = loan.ClearanceStatusCode is not null ? null : await BlockedAsync(loan, held, ct);
        var open = loan.ClearanceStatusCode == Pending ? await Approvals.OpenOfAsync(ClearanceApproval, loanId, ct) : null;
        return new(loan.ClearanceStatusCode, loan.ClearanceNo, loan.ClearanceRequestedBy, loan.ClearanceRequestedAt, loan.ClearedBy, loan.ClearedAt,
            loan.ClearanceRejectReason, loan.ClearanceStatusCode != Pending ? null : open is { } o ? $"In the Inbox · with {o.With}" : "Waiting for approval",
            loan.ClearanceStatusCode is null && blocked is null, blocked, held);
    }

    private Task<int> HeldAsync(long loanId, CancellationToken ct) =>
        db.Set<LndCommercialPaper>().AsNoTracking().CountAsync(x => x.LoanId == loanId && x.StatusCode == LndCommercialPaperService.Held, ct);

    /// <summary>Why clearance cannot be asked for now, or null.</summary>
    private async Task<string?> BlockedAsync(LndLoan loan, int held, CancellationToken ct)
    {
        if (loan.StatusCode != LndLoanService.Statuses.Closed) return "Clearance is asked for once the finance is fully paid and closed.";
        var due = await db.Set<LndInstallment>().AsNoTracking().AnyAsync(x => x.LoanId == loan.LoanId && x.StatusCode != "PAID" && x.StatusCode != "RESCHEDULED", ct);
        if (due) return "Something is still due on this finance.";
        if (held > 0 && await settings.BoolAsync(ModuleSettingCatalog.Codes.LndClearancePapersBack, ct))
            return $"{held} commercial paper(s) are still held. Hand them back to the customer first (Commercial papers).";
        return null;
    }

    public async Task<LndClearanceDto> RequestAsync(long loanId, LndClearanceRequestDto dto, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (loan.ClearanceStatusCode == Cleared) throw new BusinessRuleException($"Finance {loan.LoanNumber} is already cleared ({loan.ClearanceNo}).");
        if (loan.ClearanceStatusCode == Pending) throw new BusinessRuleException("Clearance already waits for approval.");
        if (await BlockedAsync(loan, await HeldAsync(loanId, ct), ct) is { } blocked) throw new BusinessRuleException(blocked);
        loan.ClearanceStatusCode = Pending;
        loan.ClearanceRequestedBy = User;
        loan.ClearanceRequestedAt = clock.UtcNow;
        loan.ClearanceRejectReason = null;
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(ClearanceApproval, ct))
        {
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(ClearanceApproval, loan.LoanId, loan.LoanNumber, $"Final clearance of {loan.LoanNumber}", null, client, dto.PickedApprover), ct);
        }
        else await ClearAsync(loan.LoanId, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(loanId, ct);
    }

    /// <summary>The approver approves (the Inbox), or it is cleared at once with no approval asked for: the letter's number is given.</summary>
    internal async Task ClearAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == loanId, ct);
        if (loan.ClearanceStatusCode != Pending) throw new BusinessRuleException("No clearance of this finance waits for approval.");
        // checked again: something may have changed while it waited
        if (await BlockedAsync(loan, await HeldAsync(loanId, ct), ct) is { } blocked) throw new BusinessRuleException(blocked);
        var year = LndLoanService.CairoToday(clock).Year;
        var prefix = $"CLR-{year}-";
        var last = await db.Set<LndLoan>().Where(x => x.ClearanceNo != null && EF.Functions.Like(x.ClearanceNo, prefix + "%")).Select(x => x.ClearanceNo!).ToListAsync(ct);
        var next = last.Select(x => int.TryParse(x[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        loan.ClearanceNo = prefix + next.ToString("000000", CultureInfo.InvariantCulture);
        loan.ClearanceStatusCode = Cleared;
        loan.ClearedBy = User;
        loan.ClearedAt = clock.UtcNow;
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "CLEARED", EventDate = LndLoanService.CairoToday(clock), EventAmount = 0,
            Notes = $"Final clearance {loan.ClearanceNo} by {User}.",
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The approver rejects (the Inbox): the reason is kept; it is asked for again once fixed.</summary>
    internal async Task RejectAsync(long loanId, string? reason, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == loanId, ct);
        if (loan.ClearanceStatusCode != Pending) throw new BusinessRuleException("No clearance of this finance waits for approval.");
        loan.ClearanceStatusCode = null;
        loan.ClearanceRejectReason = Cut(string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim(), 500);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The letter is printed: only once cleared; the first print is the original, later ones say Copy.</summary>
    public async Task<LndClearancePrintDto> PrintAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (loan.ClearanceStatusCode != Cleared || loan.ClearanceNo is null || loan.ClearedAt is null)
            throw new BusinessRuleException("The clearance letter is printed once the finance is cleared.");
        var copy = loan.ClearancePrintedAt is not null;
        if (!copy)
        {
            loan.ClearancePrintedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return new(loan.ClearanceNo, loan.ClearedAt.Value, loan.ClearedBy ?? "", copy);
    }

    /// <summary>What the approval screen shows: the finance, that nothing is due, and its commercial papers.</summary>
    public async Task<WfeApprovalDetailDto> DescribeAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstAsync(x => x.LoanId == loanId, ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var papers = await db.Set<LndCommercialPaper>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);
        var due = await db.Set<LndInstallment>().AsNoTracking().AnyAsync(x => x.LoanId == loanId && x.StatusCode != "PAID" && x.StatusCode != "RESCHEDULED", ct);
        var held = papers.Count(x => x.StatusCode == LndCommercialPaperService.Held);
        return new([new("Finance", loan.LoanNumber), new("Customer", client ?? "—"), new("Status", loan.StatusCode),
                new("Due now", due ? "Something is still due" : "Nothing due"),
                new("Commercial papers", papers.Count == 0 ? "None" : $"{papers.Count - held} handed back, {held} held"),
                new("Asked by", loan.ClearanceRequestedBy ?? "—")],
            ["On approval, the finance is cleared and its clearance letter is numbered; the letter can then be printed."],
            "Open the finance", "lnd-loan", new Dictionary<string, string> { ["loanId"] = loan.LoanId.ToString(CultureInfo.InvariantCulture) });
    }
}
