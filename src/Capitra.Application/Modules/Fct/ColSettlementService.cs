using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using S = Capitra.Application.Modules.Lnd.LndSettlementService;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

/// <summary>The pay-off parts on the books today (charges and insurance together, as on the screen).</summary>
public sealed record ColPayoffPartsDto(decimal Principal, decimal Interest, decimal LateFee, decimal Charges, decimal Total);

public sealed record ColSettlementDto(
    long SettlementId, DateOnly ProposedDate, string ProposedBy, string ProposedByName, DateOnly PayByDate, string PaidInCode, string Reason,
    ColPayoffPartsDto Due, ColPayoffPartsDto Waive, decimal SettlementAmount, decimal WaiveAmount, string StatusCode, string? DecidedByName,
    DateTime? DecidedAt, string? DecisionComment, decimal PaidAmount, decimal WaivedAmount, DateOnly? ClosedDate, long? WorkflowInstanceId);

/// <summary>The settlement part of the customer collection page.</summary>
public sealed record ColSettlementsDto(
    ColPayoffPartsDto Payoff, bool CanPropose, string? ProposeBlocked, IReadOnlyList<ColSettlementDto> Settlements, int DaysLate, string Me);

public sealed record ColSettlementProposeDto(
    DateOnly? PayByDate, string? PaidInCode, string? Reason, decimal? PrincipalWaive, decimal? InterestWaive, decimal? LateFeeWaive, decimal? ChargesWaive,
    string? PickedApprover = null);

/// <summary>A line of the Settlements tab of the Collections Worklist.</summary>
public sealed record ColSettlementRowDto(
    long SettlementId, long LoanId, string LoanNumber, string ClientName, DateOnly ProposedDate, string ProposedByName, decimal SettlementAmount,
    decimal WaiveAmount, DateOnly PayByDate, string StatusCode);


/// <summary>
/// Collections settlements (Ahmed, 17 Dec 2026, Preview 10). A collector who works the finance proposes paying the pay-off less the parts
/// waived by a date, in one payment or up to 3; the Inbox workflow COL_SETTLEMENT_APPROVAL sends it to the Collections supervisors and any of
/// them other than the proposer approves or rejects it (a comment is required to reject). One PENDING or APPROVED settlement per finance.
/// Paid in full by the date (Pay off in Pay Customer Dues, or End of Day when the payments since the proposal reach it): the rest is
/// waived and the finance closes (<see cref="LndSettlementService"/>). Not paid by the date: End of Day makes it EXPIRED, nothing waived.
/// </summary>
public sealed class ColSettlementService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay, IUserDirectory users,
    LndSettlementService settlements, LndLoanService loans, IServiceProvider services)
{
    /// <summary>The approval type (Collection Settings, Approvals; through the Inbox, Ahmed 20 Dec 2026).</summary>
    public const string SettlementApproval = "COL_SETTLEMENT";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    /// <summary>The workflow of the settlements proposed before 20 Dec 2026 (no longer started).</summary>
    public const string WorkflowCode = "COL_SETTLEMENT_APPROVAL";
    public const string StepCode = "COL_SETTLEMENT_APPROVE";
    public static readonly string[] PaidIn = ["ONE", "UP_TO_3"];

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static ColPayoffPartsDto Dto(LndSettlement.Parts p) => new(p.Principal, p.Interest, p.LateFee, p.Charges + p.Insurance, p.Total);

    public async Task<ColSettlementsDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var today = await businessDay.TodayAsync(ct);
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);
        var list = await db.Set<ColSettlement>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.SettlementId).ToListAsync(ct);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        var blocked = await ProposeBlockedAsync(loan, list, ct);
        return new ColSettlementsDto(Dto(LndSettlement.Outstanding(schedule, today)), blocked is null, blocked,
            [.. list.Select(s => new ColSettlementDto(s.SettlementId, s.ProposedDate, s.CreatedBy, names.GetValueOrDefault(s.CreatedBy, s.CreatedBy), s.PayByDate,
                s.PaidInCode, s.Reason, new(s.PrincipalDueAmount, s.InterestDueAmount, s.LateFeeDueAmount, s.ChargesDueAmount,
                    s.PrincipalDueAmount + s.InterestDueAmount + s.LateFeeDueAmount + s.ChargesDueAmount),
                new(s.PrincipalWaiveAmount, s.InterestWaiveAmount, s.LateFeeWaiveAmount, s.ChargesWaiveAmount, s.WaiveAmount), s.SettlementAmount, s.WaiveAmount,
                s.StatusCode, s.DecidedBy is null ? null : names.GetValueOrDefault(s.DecidedBy, s.DecidedBy), s.DecidedAt, s.DecisionComment, s.PaidAmount,
                s.WaivedAmount, s.ClosedDate, s.WorkflowInstanceId))],
            LndEod.DaysLate(schedule.Where(i => i.StatusCode != LndEod.Rescheduled).OrderBy(i => i.InstallmentNo).ToList(), today), User);
    }

    /// <summary>
    /// The Settlements tab of the Collections Worklist (Ahmed, 17 Dec 2026, Preview 17): every settlement, newest first, whatever its status
    /// and also when the finance is closed. A Collections supervisor sees all; a collector those of the finances assigned to them.
    /// </summary>
    public async Task<IReadOnlyList<ColSettlementRowDto>> ListAsync(CancellationToken ct)
    {
        var all = await users.HasPermissionAsync(User, Permissions.Collection.Assign, ct);
        var mine = (await db.Set<ColCollectionCase>().AsNoTracking().Where(c => c.CollectorUserName != null)
                .Select(c => new { c.LoanId, c.CollectorUserName }).ToListAsync(ct))
            .Where(c => string.Equals(c.CollectorUserName, User, StringComparison.OrdinalIgnoreCase)).Select(c => c.LoanId).ToList();
        var rows = await (from s in db.Set<ColSettlement>().AsNoTracking()
                          join l in db.Set<LndLoan>().AsNoTracking() on s.LoanId equals l.LoanId
                          join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                          where all || mine.Contains(s.LoanId)
                          orderby s.SettlementId descending
                          select new { s, l.LoanNumber, c.ClientName }).ToListAsync(ct);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        return [.. rows.Select(r => new ColSettlementRowDto(r.s.SettlementId, r.s.LoanId, r.LoanNumber, r.ClientName, r.s.ProposedDate,
            names.GetValueOrDefault(r.s.CreatedBy, r.s.CreatedBy), r.s.SettlementAmount, r.s.WaiveAmount, r.s.PayByDate, r.s.StatusCode))];
    }

    /// <summary>Why the signed-in user cannot propose a settlement on the finance now, or null.</summary>
    private async Task<string?> ProposeBlockedAsync(LndLoan loan, List<ColSettlement> list, CancellationToken ct)
    {
        if (loan.StatusCode != St.Active) return "Only an active finance can be settled.";
        if (list.Any(x => x.StatusCode is S.Pending or S.Approved)) return "The finance has an open settlement.";
        var assign = await users.HasPermissionAsync(User, Permissions.Collection.Assign, ct);
        if (assign) return null;
        if (!await users.HasPermissionAsync(User, Permissions.Collection.Work, ct)) return "You are not a collector.";
        var owner = await db.Set<ColCollectionCase>().AsNoTracking().Where(x => x.LoanId == loan.LoanId).Select(x => x.CollectorUserName).FirstOrDefaultAsync(ct);
        if (owner is null) return ColCollectionsService.NotAssignedYet;
        return !string.Equals(owner, User, StringComparison.OrdinalIgnoreCase) ? $"This finance is assigned to {owner}." : null;
    }

    public async Task<ColSettlementsDto> ProposeAsync(long loanId, ColSettlementProposeDto dto, CancellationToken ct)
    {
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw BusinessValidationException.For("reason", "Give the reason for the settlement.");
        if (reason.Length > 500) throw BusinessValidationException.For("reason", "The reason is longer than 500 characters.");
        var paidIn = (dto.PaidInCode ?? "ONE").Trim().ToUpperInvariant();
        if (!PaidIn.Contains(paidIn)) throw BusinessValidationException.For("paidInCode", "Choose how the customer pays.");
        var today = await businessDay.TodayAsync(ct);
        if (dto.PayByDate is not { } payBy || payBy < today) throw BusinessValidationException.For("payByDate", "Enter the date to pay by (today or later).");

        await using var tx = await db.BeginTransactionAsync(ct);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var list = await db.Set<ColSettlement>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);
        if (await ProposeBlockedAsync(loan, list, ct) is { } blocked) throw new BusinessRuleException(blocked);
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);
        var due = LndSettlement.Outstanding(schedule, today);
        var w = new[]
        {
            Waive("principalWaive", dto.PrincipalWaive, due.Principal, "principal"), Waive("interestWaive", dto.InterestWaive, due.Interest, "interest due"),
            Waive("lateFeeWaive", dto.LateFeeWaive, due.LateFee, "late fees"),
            Waive("chargesWaive", dto.ChargesWaive, due.Charges + due.Insurance, "charges and insurance"),
        };
        var amount = due.Total - w.Sum();
        if (amount <= 0) throw new BusinessRuleException("Everything would be waived. Leave something for the customer to pay.");

        var s = new ColSettlement
        {
            LoanId = loanId, ClientId = loan.ClientId, ProposedDate = today, PayByDate = payBy, PaidInCode = paidIn, Reason = reason,
            PrincipalDueAmount = due.Principal, PrincipalWaiveAmount = w[0], InterestDueAmount = due.Interest, InterestWaiveAmount = w[1],
            LateFeeDueAmount = due.LateFee, LateFeeWaiveAmount = w[2], ChargesDueAmount = due.Charges + due.Insurance, ChargesWaiveAmount = w[3],
            SettlementAmount = amount, WaiveAmount = w.Sum(), StatusCode = S.Pending,
        };
        db.Set<ColSettlement>().Add(s);
        await db.SaveChangesAsync(ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        // through the Inbox when Collection Settings ask for approval; otherwise approved at once (20 Dec 2026)
        if (await Approvals.IsNeededAsync(SettlementApproval, ct))
            s.WorkflowInstanceId = await Approvals.RequestAsync(new(SettlementApproval, s.SettlementId, loan.LoanNumber,
                $"Settlement of {loan.LoanNumber}: pay {amount:#,0.00} by {payBy:dd MMM yyyy}, waive {s.WaiveAmount:#,0.00}", amount, client, dto.PickedApprover), ct);
        else await DecideAsync(s.SettlementId, true, null, false, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(loanId, ct);
    }

    private static decimal Waive(string field, decimal? value, decimal due, string what)
    {
        var v = value ?? 0;
        if (v < 0) throw BusinessValidationException.For(field, $"The {what} waived cannot be negative.");
        if (decimal.Round(v, 2) != v) throw BusinessValidationException.For(field, "Use at most 2 decimals.");
        if (v > due) throw BusinessValidationException.For(field, $"The {what} waived is more than the {what} due ({due:#,0.00}).");
        return v;
    }

    /// <summary>
    /// The approver's answer (the Inbox): APPROVED or REJECTED; with no approval asked for it is approved at once (checkMaker false). The
    /// caller's transaction holds it.
    /// </summary>
    public async Task DecideAsync(long settlementId, bool approve, string? comment, bool checkMaker, CancellationToken ct)
    {
        var note = (comment ?? "").Trim();
        if (note.Length > 1000) throw BusinessValidationException.For("comment", "The comment is longer than 1,000 characters.");
        var s = await db.Set<ColSettlement>().FirstOrDefaultAsync(x => x.SettlementId == settlementId, ct)
            ?? throw new NotFoundException($"Settlement {settlementId} was not found.");
        if (s.StatusCode != S.Pending) throw new BusinessRuleException($"The settlement is already {s.StatusCode.ToLowerInvariant()}.");
        if (checkMaker && string.Equals(s.CreatedBy, User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You proposed this settlement. Another user must approve or reject it.");
        var today = await businessDay.TodayAsync(ct);
        if (approve)
        {
            if (today > s.PayByDate) throw new BusinessRuleException($"The pay-by date ({s.PayByDate:dd MMM yyyy}) has passed. Reject it.");
            var status = await db.Set<LndLoan>().Where(x => x.LoanId == s.LoanId).Select(x => x.StatusCode).FirstAsync(ct);
            if (status != St.Active) throw new BusinessRuleException("The finance is no longer active. Reject it.");
        }
        s.StatusCode = approve ? S.Approved : S.Rejected;
        s.DecidedBy = User;
        s.DecidedAt = clock.UtcNow;
        s.DecisionComment = note.Length == 0 ? null : note;
        if (!approve) s.ClosedDate = today;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// End of Day: each approved settlement the finance's payments since the proposal have paid is completed (the rest waived, the finance
    /// closed); one not paid by its date is EXPIRED. Returns (completed, expired).
    /// </summary>
    public async Task<(int Completed, int Expired)> DailyAsync(DateOnly day, CancellationToken ct)
    {
        var open = await db.Set<ColSettlement>().Where(x => x.StatusCode == S.Approved).OrderBy(x => x.SettlementId).ToListAsync(ct);
        int completed = 0, expired = 0;
        foreach (var s in open)
        {
            var paid = await settlements.PaidSinceAsync(s.LoanId, s.ProposedDate, ct);
            var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == s.LoanId, ct);
            if (paid >= s.SettlementAmount && loan.StatusCode == St.Active)
            {
                await using var tx = await db.BeginTransactionAsync(ct);
                var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == s.LoanId).ToListAsync(ct);
                var r = LndSettlement.Plan(loan, schedule, S.WaivesOf(s), 0, day);
                await settlements.CompleteAsync(loan, schedule, s, r, day, null, ct);
                await loans.ChangeStatusAsync(loan.LoanId, St.Closed, $"Settled (settlement {s.SettlementId}), {r.Waived.Total:#,0.00} waived.", null, ct);
                await tx.CommitAsync(ct);
                completed++;
            }
            else if (day > s.PayByDate || loan.StatusCode != St.Active)
            {
                s.PaidAmount = paid;
                s.StatusCode = S.Expired;
                s.ClosedDate = day;
                await db.SaveChangesAsync(ct);
                expired++;
            }
            else if (s.PaidAmount != paid)
            {
                s.PaidAmount = paid;
                await db.SaveChangesAsync(ct);
            }
        }
        return (completed, expired);
    }
}
