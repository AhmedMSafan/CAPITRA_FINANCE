using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using C = Capitra.Application.Modules.Adm.Settings.ModuleSettingCatalog.Codes;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// What a Pay Customer Dues payment of a finance changed (REVERSAL_DATA, 15 Dec 2026), kept so it can be reversed: the amount taken
/// from each payment source, the allocations made, the instalments added by a Pay &amp; reschedule, and the instalments and the
/// finance's schedule fields as they were before.
/// </summary>
public sealed record LndPaymentUndo(string Mode, List<LndPaymentUndo.Src> Sources, List<long> AllocationIds, List<long> NewInstallmentIds,
    List<LndPaymentUndo.Inst> Before, LndPaymentUndo.LoanFields Loan)
{
    public sealed record Src(long RepaymentSourceId, long RepaymentTxnId, decimal Amount);

    public sealed record Inst(long InstallmentId, decimal PrincipalDue, decimal PrincipalPaid, decimal InterestDue, decimal InterestPaid, decimal ChargesDue,
        decimal ChargesPaid, decimal InsuranceDue, decimal InsurancePaid, decimal LateFeeDue, decimal LateFeePaid, string StatusCode, DateOnly? PaidDate);

    public sealed record LoanFields(DateOnly? RescheduledOn, int InstallmentCount, DateOnly MaturityDate, decimal InstallmentAmount, decimal TotalInterestAmount,
        string RepaymentFrequencyCode, string InterestMethodCode, string HolidayRuleCode, string StatusCode);

    public static Inst Of(LndInstallment i) => new(i.InstallmentId, i.PrincipalDueAmount, i.PrincipalPaidAmount, i.InterestDueAmount, i.InterestPaidAmount,
        i.ChargesDueAmount, i.ChargesPaidAmount, i.InsuranceDueAmount, i.InsurancePaidAmount, i.LateFeeDueAmount, i.LateFeePaidAmount, i.StatusCode, i.PaidDate);
}

/// <summary>One bill in a Pay bills plan: what this payment gives it and whether it is then paid in full.</summary>
public sealed record LndPlanBillDto(int InstallmentNo, int Count, DateOnly DueDate, decimal Interest, decimal Principal, decimal Other, decimal Total, bool Full);

/// <summary>One instalment of the new schedule of a Pay &amp; reschedule.</summary>
public sealed record LndPlanLineDto(int No, DateOnly DueDate, decimal Principal, decimal Interest, decimal Total);

/// <summary>
/// How a payment of this amount would pay a finance (Ahmed, 15 Dec 2026, Preview 3): BILLS pays bills in date order at their exact
/// amounts; RESCHEDULE pays the dues and the interest to date, the fee, and the rest (with any interest paid in advance) reduces the
/// principal, which starts a new schedule; PAYOFF pays everything and closes the finance. Used is what the payment takes.
/// The New* fields are the new schedule's shape, filled with the finance's own when not given.
/// </summary>
public sealed record LndFinancePlanDto(
    string Mode, decimal Amount, decimal Used, IReadOnlyList<LndPlanBillDto> Bills, decimal DuesAmount, decimal InterestToDate, decimal FeePct,
    decimal FeeAmount, decimal PrincipalReduced, decimal InterestCredit, decimal PrincipalAfter, IReadOnlyList<LndPlanLineDto> NewSchedule,
    int NewCount, string NewFrequency, string NewScheduleType, DateOnly? NewFirstDue, string NewHolidayRule, decimal RatePct,
    decimal PayoffPrincipal, decimal PayoffTotal, bool InWindow, string? Problem, long? SettlementId = null, decimal SettlementAmount = 0,
    decimal SettlementPaid = 0, decimal SettlementWaived = 0, DateOnly? SettlementPayBy = null, decimal PayoffInsurance = 0);

/// <summary>
/// One bill of a finance (Pay Customer Dues, 18 Dec 2026): its parts, what is paid and left, and its status: PAID, PART (part paid), OVERDUE,
/// DUE (today) or NOT_DUE.
/// </summary>
public sealed record LndFinanceBillDto(int InstallmentNo, int Count, DateOnly DueDate, decimal Principal, decimal Interest, decimal LateFee, decimal Charges,
    decimal Insurance, decimal Total, decimal Paid, decimal Left, string StatusCode);

/// <summary>Plan request: the finance, the mode, the amount and, for RESCHEDULE, the new schedule's shape.</summary>
public sealed record LndFinancePlanRequest(long LoanId, string? Mode, decimal Amount, int? NewCount = null, string? NewFrequency = null,
    string? NewScheduleType = null, DateOnly? NewFirstDue = null, string? NewHolidayRule = null);

/// <summary>Pay a finance from the customer's payment sources (Collection › Pay Customer Dues), an amount from each.</summary>
public sealed record LndPayFinanceDto(long ClientId, long LoanId, string? Mode, IReadOnlyList<ColSourcePartDto>? Sources, int? NewCount = null,
    string? NewFrequency = null, string? NewScheduleType = null, DateOnly? NewFirstDue = null, string? NewHolidayRule = null, string? PickedApprover = null);

/// <summary>
/// Paying a finance from the customer's payment sources (agreed with Ahmed, 13 and 15 Dec 2026). Money already received sits in 230104
/// Customer Unallocated Receipts; a payment posts the finance's rule LND_RECEIPT once, its bank line taking 230104, and the customer
/// account goes down. Interest paid in advance is a credit: it moves to the principal (a debit on interest receivable).
/// </summary>
public sealed class LndDuesPaymentService(ICapitraDbContext db, BusinessDay businessDay, AdmProductEventRuleService rules, ProductActionPosting posting,
    LndLoanService loans, IModuleSettings settings, LndSettlementService settlements, LndLegalRules legal)
{
    public const string Bills = "BILLS";
    public const string Reschedule = "RESCHEDULE";
    public const string Payoff = "PAYOFF";

    /// <summary>The new schedule's shape (Pay &amp; reschedule).</summary>
    public sealed record Shape(int? Count, string? Frequency, string? ScheduleType, DateOnly? FirstDue, string? HolidayRule);

    /// <summary>Every bill of the finance (not the ones replaced by a Pay &amp; reschedule), oldest first, with its parts, paid and left.</summary>
    public async Task<IReadOnlyList<LndFinanceBillDto>> BillsAsync(long loanId, CancellationToken ct)
    {
        if (!await db.Set<LndLoan>().AnyAsync(x => x.LoanId == loanId, ct)) throw new NotFoundException($"Finance {loanId} was not found.");
        var today = await businessDay.TodayAsync(ct);
        var rows = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId && x.StatusCode != LndEod.Rescheduled)
            .OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var count = rows.Count == 0 ? 0 : rows.Max(x => x.InstallmentNo);
        return [.. rows.Select(i =>
        {
            var total = i.PrincipalDueAmount + i.InterestDueAmount + i.LateFeeDueAmount + i.ChargesDueAmount + i.InsuranceDueAmount;
            var paid = i.PrincipalPaidAmount + i.InterestPaidAmount + i.LateFeePaidAmount + i.ChargesPaidAmount + i.InsurancePaidAmount;
            var left = total - paid;
            var status = i.StatusCode == "PAID" || left <= 0 ? "PAID" : paid > 0 ? "PART" : i.DueDate < today ? "OVERDUE" : i.DueDate == today ? "DUE" : "NOT_DUE";
            return new LndFinanceBillDto(i.InstallmentNo, count, i.DueDate, i.PrincipalDueAmount, i.InterestDueAmount, i.LateFeeDueAmount, i.ChargesDueAmount,
                i.InsuranceDueAmount, total, paid, Math.Max(0, left), status);
        })];
    }

    public async Task<LndFinancePlanDto> PlanAsync(LndFinancePlanRequest r, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == r.LoanId, ct)
            ?? throw new NotFoundException($"Finance {r.LoanId} was not found.");
        var schedule = (await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == r.LoanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct))
            .Select(Copy).ToList();
        var shape = new Shape(r.NewCount, r.NewFrequency, r.NewScheduleType, r.NewFirstDue, r.NewHolidayRule);
        var today = await businessDay.TodayAsync(ct);
        var before = schedule.Select(Copy).ToList(); // the plan changes the schedule; the early payment rules read it as it is
        var plan = Plan(loan, schedule, Mode(r.Mode), shape, r.Amount, today, await BusinessCalendar.LoadAsync(db, ct));
        // a finance with an approved settlement (Collections, 17 Dec 2026) is paid off at the settlement's amount
        if (plan.Dto.Mode == Payoff && loan.StatusCode == St.Active && await settlements.ApprovedAsync(loan.LoanId, ct) is { } settlement)
            return (await SettlementPlanAsync(loan, schedule, settlement, r.Amount, today, ct)).Dto;
        return await EarlyPayCheckAsync(loan, before, today, await AgeCheckAsync(loan, plan.Dto, ct), ct);
    }

    /// <summary>
    /// Pay off of a finance with an approved settlement: what is still to pay on the settlement (its amount less what the finance's payments
    /// paid since it was proposed), spread over the parts on the books; the rest is waived. The schedule given is not changed.
    /// </summary>
    private async Task<(LndFinancePlanDto Dto, LndSettlement.Result Result)> SettlementPlanAsync(LndLoan loan, List<LndInstallment> schedule,
        ColSettlement settlement, decimal amount, DateOnly today, CancellationToken ct)
    {
        var paid = await settlements.PaidSinceAsync(loan.LoanId, settlement.ProposedDate, ct);
        var toPay = Math.Max(0, settlement.SettlementAmount - paid);
        var r = LndSettlement.Plan(loan, schedule, LndSettlementService.WaivesOf(settlement), toPay, today);
        var problem = today > settlement.PayByDate ? $"The settlement had to be paid by {settlement.PayByDate:dd MMM yyyy}; it has expired."
            : r.Used <= 0 ? "The payments since the settlement was proposed already cover it: End of Day closes the finance."
            : amount > 0 && Math.Abs(amount - r.Used) > 0.005m ? $"The settlement needs {r.Used:#,0.00} now; use exactly that." : null;
        var payoff = LndPrepayment.Make(loan, schedule, LndPrepayment.Settle, null, today);
        var dto = new LndFinancePlanDto(Payoff, amount, r.Used, [], 0, 0, 0, 0, 0, 0, 0, [], 0, loan.RepaymentFrequencyCode, loan.InterestMethodCode, null,
            loan.HolidayRuleCode, loan.AnnualRatePct, payoff.PrincipalAmount, r.Used, false, problem, settlement.SettlementId, settlement.SettlementAmount, paid,
            r.Waived.Total, settlement.PayByDate);
        return (dto, r);
    }

    private static string Mode(string? mode) => (mode ?? "").Trim().ToUpperInvariant() switch
    {
        Reschedule => Reschedule,
        Payoff => Payoff,
        _ => Bills,
    };

    /// <summary>
    /// Pay off and Pay and reschedule are early payment (Decree 869/2021 Cl 10; 21 Dec 2026): from instalment N and after the written notice,
    /// when the CF line parameters say so. A settlement agreed by Collection is not checked.
    /// </summary>
    private async Task<LndFinancePlanDto> EarlyPayCheckAsync(LndLoan loan, List<LndInstallment> schedule, DateOnly today, LndFinancePlanDto dto, CancellationToken ct)
    {
        if (dto.Mode is not (Payoff or Reschedule) || dto.Problem is not null) return dto;
        return await legal.EarlyPayProblemAsync(loan, schedule, today, ct) is { } early ? dto with { Problem = early } : dto;
    }

    /// <summary>A new schedule may not end after the customer's maximum age (the same check as a new finance).</summary>
    private async Task<LndFinancePlanDto> AgeCheckAsync(LndLoan loan, LndFinancePlanDto dto, CancellationToken ct)
    {
        if (dto.Mode != Reschedule || dto.Problem is not null || dto.NewSchedule.Count == 0) return dto;
        var maxAge = await settings.IntAsync(C.LndCfMaxAgeAtEnd, ct);
        var nationalId = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.NationalId).FirstOrDefaultAsync(ct);
        var end = dto.NewSchedule[^1].DueDate;
        return maxAge > 0 && LndCfEligibility.BirthDate(nationalId) is { } birth && LndCfEligibility.Age(birth, end) > maxAge
            ? dto with { Problem = $"The customer would be {LndCfEligibility.Age(birth, end)} at the last instalment ({end:dd MMM yyyy}); the maximum is {maxAge}." }
            : dto;
    }

    /// <summary>
    /// The plan, worked out on the schedule given (changed in place): the lines paid and, for RESCHEDULE, the new instalments.
    /// </summary>
    internal static (LndFinancePlanDto Dto, List<LndAllocationLine> Lines, List<LndInstallment> NewInstalments) Plan(
        LndLoan loan, List<LndInstallment> schedule, string mode, Shape shape, decimal amount, DateOnly today, BusinessCalendar cal)
    {
        var order = LndProductTerms.Parts(loan.PaymentOrder);
        var count = schedule.Count;
        var live = schedule.Where(i => i.StatusCode != LndEod.Rescheduled).OrderBy(i => i.InstallmentNo).ToList();
        var future = live.Where(i => i.DueDate > today).ToList();
        var inWindow = LndProductTerms.InWindow(loan.EarlyPaymentWindow, loan.MaturityDate, today);

        // the shape the new schedule takes unless the user changes it: the finance's own, over the instalments left
        var nCount = shape.Count ?? Math.Max(1, future.Count);
        var nFrequency = string.IsNullOrWhiteSpace(shape.Frequency) ? loan.RepaymentFrequencyCode : shape.Frequency.Trim().ToUpperInvariant();
        var nType = string.IsNullOrWhiteSpace(shape.ScheduleType) ? loan.InterestMethodCode : shape.ScheduleType.Trim().ToUpperInvariant();
        var nRule = string.IsNullOrWhiteSpace(shape.HolidayRule) ? loan.HolidayRuleCode : shape.HolidayRule.Trim().ToUpperInvariant();
        var nFirst = shape.FirstDue ?? (future.Count > 0 ? LndEod.Ends(future[0]) : (DateOnly?)null);
        if (nFirst is { } f0 && f0 <= today) nFirst = LndSchedule.DueDate(today, 1, LndSchedule.IsFrequency(nFrequency) ? nFrequency : "1_MONTH");

        // the payoff, always shown
        var payoff = LndPrepayment.Make(loan, schedule, LndPrepayment.Settle, null, today);

        LndFinancePlanDto Dto(decimal used, IReadOnlyList<LndPlanBillDto> bills, decimal dues, decimal interest, decimal feePct, decimal fee,
            decimal reduced, decimal credit, decimal after, IReadOnlyList<LndPlanLineDto> lines, string? problem) =>
            new(mode, amount, used, bills, dues, interest, feePct, fee, reduced, credit, after, lines, nCount, nFrequency, nType, nFirst, nRule,
                loan.AnnualRatePct, payoff.PrincipalAmount, payoff.Problem is null ? payoff.TotalAmount : 0, inWindow, problem,
                PayoffInsurance: payoff.Problem is null ? payoff.InsuranceNotDue : 0);
        (LndFinancePlanDto, List<LndAllocationLine>, List<LndInstallment>) Fail(string p) =>
            (Dto(0, [], 0, 0, 0, 0, 0, 0, 0, [], p), [], []);

        if (loan.StatusCode != St.Active) return Fail("Only an active finance can be paid here.");
        if (amount <= 0 && mode != Payoff) return Fail("Enter the amounts to use.");
        var owed = schedule.Where(i => i.StatusCode is not ("PAID" or LndEod.Rescheduled))
            .Select(i => new LndInstallmentOwed(i.InstallmentId, i.InstallmentNo, i.DueDate, LndReceiptService.Owed(i))).ToList();

        if (mode == Bills)
        {
            // any amount below the payoff (Ahmed, 18 Dec 2026); the payoff itself is Pay off, which closes the finance
            if (payoff.Problem is null && amount + 0.005m >= payoff.TotalAmount)
                return Fail($"The payoff is {payoff.TotalAmount:#,0.00}: Pay bills takes less than that. Use Pay off to close the finance.");
            var (lines, left) = LndAllocator.Allocate(owed, order, amount, DateOnly.MaxValue);
            Apply(schedule, lines, today);
            var bills = lines.GroupBy(l => l.InstallmentId).Select(g =>
            {
                var i = schedule.First(x => x.InstallmentId == g.Key);
                return new LndPlanBillDto(i.InstallmentNo, count, i.DueDate, g.Where(x => x.PartCode == "INTEREST").Sum(x => x.Amount),
                    g.Where(x => x.PartCode == "PRINCIPAL").Sum(x => x.Amount), g.Where(x => x.PartCode is not ("INTEREST" or "PRINCIPAL")).Sum(x => x.Amount),
                    g.Sum(x => x.Amount), i.StatusCode == "PAID");
            }).OrderBy(b => b.InstallmentNo).ToList();
            var dto = Dto(amount - left, bills, 0, 0, 0, 0, 0, 0, schedule.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount), [],
                left > 0 ? $"The finance has {amount - left:#,0.00} due in all; use no more than that." : null);
            return (dto, [.. lines], []);
        }

        if (mode == Payoff)
        {
            if (payoff.Problem is not null) return Fail(payoff.Problem);
            if (amount + 0.005m < payoff.TotalAmount)
                return (Dto(0, [], payoff.DuesAmount, payoff.InterestToDate, inWindow ? 0 : loan.EarlySettlementFeePct, payoff.FeeAmount, payoff.PrincipalAmount, 0, 0, [],
                    $"The payoff is {payoff.TotalAmount:#,0.00}; use exactly that."), [], []);
            var lines = LndReceiptService.Settle(loan, schedule, payoff, today);
            return (Dto(payoff.TotalAmount, [], payoff.DuesAmount, payoff.InterestToDate, inWindow ? 0 : loan.EarlySettlementFeePct, payoff.FeeAmount,
                payoff.PrincipalAmount, 0, 0, [], null), lines, []);
        }

        // RESCHEDULE (Pay & reschedule): 1. everything due by today
        if (!loan.IsPrepaymentAllowed) return Fail("The finance's product does not allow Pay & reschedule.");
        var (dueLines, rest) = LndAllocator.Allocate(owed, order, amount, today);
        Apply(schedule, dueLines, today);
        var dues = amount - rest;
        if (schedule.Any(i => i.DueDate <= today && LndReceiptService.Owed(i).Values.Sum() > 0))
            return Fail($"The amount does not cover the dues to today ({dues:#,0.00} used of more). Pay the bills first.");
        var (current, start) = LndPrepayment.CurrentPeriod(live, loan.DisbursementDate, today, loan.RescheduledOn);
        if (current is null || future.Count == 0) return Fail("No instalment is left to reschedule. Use Pay off.");

        // 2. interest to date: the current period's interest earned less the interest paid on it and later (paid in advance = a credit)
        var interestLines = new List<LndAllocationLine>();
        foreach (var i in future)
        {
            var d = i == current ? LndPrepayment.Earned(i, start, today) - i.InterestPaidAmount
                : LndEod.Ends(i) > today ? -i.InterestPaidAmount : i.InterestDueAmount - i.InterestPaidAmount;
            if (d != 0) interestLines.Add(new LndAllocationLine(i.InstallmentId, i.InstallmentNo, "INTEREST", d));
        }
        var interest = interestLines.Sum(l => l.Amount);
        var credit = Math.Max(0, -interest);
        var cash = rest - Math.Max(0, interest);

        // 3. the fee, on the extra principal only, none inside the early payment window
        var feePct = inWindow ? 0 : loan.PrepaymentFeePct;
        var pct = feePct / 100m;
        var p = Math.Floor(cash / (1 + pct) * 100m) / 100m;
        var fee = R(p * pct);
        while (p > 0 && p + fee > cash) fee = R((p -= 0.01m) * pct);
        if (p <= 0)
            return Fail($"Nothing is left for the principal after the dues ({dues:#,0.00}) and the interest to date ({Math.Max(0, interest):#,0.00}).");

        // 4. the principal reduction (the extra principal and the interest credit) on the instalments left, in date order
        var notDue = future.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount);
        var reduced = p + credit;
        var after = notDue - reduced;
        if (after <= 0) return Fail($"That pays all the principal left ({notDue:#,0.00}). Use Pay off.");
        var principalLines = new List<LndAllocationLine>();
        var toCut = reduced;
        foreach (var i in future)
        {
            var take = Math.Min(toCut, i.PrincipalDueAmount - i.PrincipalPaidAmount);
            if (take <= 0) continue;
            principalLines.Add(new LndAllocationLine(i.InstallmentId, i.InstallmentNo, "PRINCIPAL", take));
            toCut -= take;
        }

        // 5. the new schedule
        if (nCount is < 1 or > 600) return Fail("Enter the number of instalments (1 to 600).");
        if (!LndSchedule.IsFrequency(nFrequency)) return Fail("Choose how often the customer pays.");
        if (!LndSchedule.ScheduleTypes.Contains(nType)) return Fail("Choose the schedule type.");
        if (!LndSchedule.HolidayRules.Contains(nRule)) return Fail("Choose the holiday rule.");
        if (nFirst is not { } first || first <= today) return Fail("The first due date must be after today.");
        var built = LndSchedule.BuildCount(after, nCount, nFrequency, nType, loan.AnnualRatePct, first).ToList();
        if (nType != "FLAT")
        {
            // the first period runs from today, not a whole period
            var full = first.DayNumber - LndSchedule.DueDate(first, 0, nFrequency).DayNumber;
            var days = first.DayNumber - today.DayNumber;
            if (full > 0 && days != full) built[0] = built[0] with { Interest = R(built[0].Interest * days / full) };
        }
        var lastNo = schedule.Max(i => i.InstallmentNo);
        var fresh = built.Select((l, k) => new LndInstallment
        {
            LoanId = loan.LoanId, InstallmentNo = lastNo + k + 1, InterestDate = l.DueDate,
            DueDate = LndSchedule.PayDate(l.DueDate, nRule, cal.IsBusinessDay, cal.OnOrAfter, cal.OnOrBefore),
            OpeningPrincipalAmount = l.OpeningPrincipal, PrincipalDueAmount = l.Principal, InterestDueAmount = l.Interest,
            ClosingPrincipalAmount = l.ClosingPrincipal, StatusCode = "DUE",
        }).ToList();

        // the insurance left on the old instalments (16 Dec 2026) is owed to the insurer: spread in equal parts over the new ones
        var insuranceLeft = future.Sum(i => i.InsuranceDueAmount - i.InsurancePaidAmount);
        var insuranceParts = LndCfFinanceRules.SpreadInsurance(insuranceLeft, fresh.Count);
        for (var k = 0; k < fresh.Count; k++) fresh[k].InsuranceDueAmount = insuranceParts[k];

        // the old instalments left are closed at what is paid on them and kept as Rescheduled
        var lines2 = dueLines.Concat(interestLines).Concat(principalLines).ToList();
        foreach (var l in interestLines.Concat(principalLines)) LndReplay.Pay(future.First(i => i.InstallmentId == l.InstallmentId), l.PartCode, l.Amount);
        foreach (var i in future)
        {
            i.PrincipalDueAmount = i.PrincipalPaidAmount;
            i.InterestDueAmount = i.InterestPaidAmount;
            i.ChargesDueAmount = i.ChargesPaidAmount;
            i.InsuranceDueAmount = i.InsurancePaidAmount;
            i.LateFeeDueAmount = i.LateFeePaidAmount;
            i.StatusCode = LndEod.Rescheduled;
            i.PaidDate = today;
        }
        var preview = fresh.Select((i, k) => new LndPlanLineDto(k + 1, i.DueDate, i.PrincipalDueAmount, i.InterestDueAmount,
            i.PrincipalDueAmount + i.InterestDueAmount + i.InsuranceDueAmount)).ToList();
        return (Dto(dues + Math.Max(0, interest) + p + fee, [], dues, interest, feePct, fee, reduced, credit, after, preview, null), lines2, fresh);
    }

    private static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static void Apply(List<LndInstallment> schedule, IEnumerable<LndAllocationLine> lines, DateOnly today)
    {
        var byId = schedule.ToDictionary(x => x.InstallmentId);
        foreach (var l in lines) LndReplay.Pay(byId[l.InstallmentId], l.PartCode, l.Amount);
        foreach (var id in lines.Select(l => l.InstallmentId).Distinct()) LndReplay.SetStatus(byId[id], today);
    }

    private static LndInstallment Copy(LndInstallment i) => new()
    {
        InstallmentId = i.InstallmentId, LoanId = i.LoanId, InstallmentNo = i.InstallmentNo, DueDate = i.DueDate, InterestDate = i.InterestDate,
        OpeningPrincipalAmount = i.OpeningPrincipalAmount, PrincipalDueAmount = i.PrincipalDueAmount, InterestDueAmount = i.InterestDueAmount,
        ChargesDueAmount = i.ChargesDueAmount, InsuranceDueAmount = i.InsuranceDueAmount, LateFeeDueAmount = i.LateFeeDueAmount,
        PrincipalPaidAmount = i.PrincipalPaidAmount, InterestPaidAmount = i.InterestPaidAmount, ChargesPaidAmount = i.ChargesPaidAmount,
        InsurancePaidAmount = i.InsurancePaidAmount, LateFeePaidAmount = i.LateFeePaidAmount, InterestAccruedAmount = i.InterestAccruedAmount,
        LateFeeDays = i.LateFeeDays, ClosingPrincipalAmount = i.ClosingPrincipalAmount, StatusCode = i.StatusCode, PaidDate = i.PaidDate,
    };

    /// <summary>Pays the finance from the payment sources: one GL entry, the allocations, the schedule (rebuilt in PRINCIPAL), the customer account.</summary>
    public async Task<string> PayAsync(LndPayFinanceDto dto, CancellationToken ct)
    {
        var parts = (dto.Sources ?? []).Where(x => x.Amount is > 0).ToList();
        if (parts.Count == 0) throw new BusinessRuleException("Enter the amount to use from at least one payment source.");
        if (parts.Select(x => x.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == dto.LoanId, ct) ?? throw new NotFoundException($"Finance {dto.LoanId} was not found.");
        if (loan.ClientId != dto.ClientId) throw new BusinessRuleException("The finance belongs to another customer.");
        var today = await businessDay.PostingDateAsync(ct);

        // the sources, checked: the customer's, active, within what is left on each
        var picked = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var part in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == part.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {part.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != loan.ClientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED")
                throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount; // money held by a payment waiting in the Inbox is not free
            if (part.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {available:#,0.00} available.");
            picked.Add((source, txn, part.Amount!.Value));
        }
        var amount = picked.Sum(x => x.Amount);

        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var before0 = schedule.Select(Copy).ToList(); // the schedule before the plan changes it, for the early payment rules
        // as it is before the payment, for a reversal (15 Dec 2026)
        var before = schedule.Select(LndPaymentUndo.Of).ToList();
        var loanBefore = new LndPaymentUndo.LoanFields(loan.RescheduledOn, loan.InstallmentCount, loan.MaturityDate, loan.InstallmentAmount,
            loan.TotalInterestAmount, loan.RepaymentFrequencyCode, loan.InterestMethodCode, loan.HolidayRuleCode, loan.StatusCode);
        var mode = Mode(dto.Mode);
        var shape = new Shape(dto.NewCount, dto.NewFrequency, dto.NewScheduleType, dto.NewFirstDue, dto.NewHolidayRule);
        var settlement = mode == Payoff && loan.StatusCode == St.Active ? await settlements.ApprovedAsync(loan.LoanId, ct) : null;
        LndSettlement.Result? settled = null;
        LndFinancePlanDto plan;
        List<LndAllocationLine> lines;
        List<LndInstallment> fresh;
        if (settlement is not null)
        {
            (plan, settled) = await SettlementPlanAsync(loan, schedule, settlement, amount, today, ct);
            lines = [.. settled.Paid];
            fresh = [];
        }
        else
        {
            (var plan0, lines, fresh) = Plan(loan, schedule, mode, shape, amount, today, await BusinessCalendar.LoadAsync(db, ct));
            plan = await EarlyPayCheckAsync(loan, before0, today, await AgeCheckAsync(loan, plan0, ct), ct);
        }
        if (plan.Problem is not null) throw new BusinessRuleException(plan.Problem);
        if (amount - plan.Used > 0.01m) throw new BusinessRuleException($"This pays {plan.Used:#,0.00}; use exactly that from the payment sources.");
        var used = plan.Used;

        if (mode == Reschedule)
        {
            // the new schedule after the old one (kept as Rescheduled); the finance takes its shape
            db.Set<LndInstallment>().AddRange(fresh);
            loan.RescheduledOn = today;
            loan.InstallmentCount = fresh.Count;
            loan.MaturityDate = fresh[^1].DueDate;
            loan.InstallmentAmount = fresh.Count > 1 ? fresh[1].PrincipalDueAmount + fresh[1].InterestDueAmount : fresh[0].PrincipalDueAmount + fresh[0].InterestDueAmount;
            loan.TotalInterestAmount = schedule.Sum(i => i.InterestDueAmount) + fresh.Sum(i => i.InterestDueAmount);
            loan.RepaymentFrequencyCode = plan.NewFrequency;
            loan.InterestMethodCode = plan.NewScheduleType;
            loan.HolidayRuleCode = plan.NewHolidayRule;
        }

        // the allocations, each line split over the sources in the order entered; the sources and their receipts
        var queue = new Queue<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Left)>(picked.Select(x => (x.Source, x.Txn, x.Amount)));
        var current = queue.Dequeue();
        var perTxn = new Dictionary<long, decimal>();
        var perSource = new Dictionary<long, (long Txn, decimal Amount)>();
        var made = new List<LndAllocation>();
        void Track(LndAllocation a)
        {
            made.Add(a);
            db.Set<LndAllocation>().Add(a);
        }
        foreach (var l in lines.Where(l => l.Amount < 0))
            Track(new LndAllocation
            {
                RepaymentTxnId = current.Txn.RepaymentTxnId, LoanId = loan.LoanId, InstallmentId = l.InstallmentId, PartCode = l.PartCode, AllocatedAmount = l.Amount,
                ValueDate = today,
            });
        // what a negative line gives back (interest paid in advance) is not paid by the sources: it pays the next lines
        var credit = -lines.Where(l => l.Amount < 0).Sum(l => l.Amount);
        foreach (var l in lines.Where(l => l.Amount > 0))
        {
            var rest = l.Amount;
            if (credit > 0)
            {
                var c = Math.Min(credit, rest);
                Track(new LndAllocation
                {
                    RepaymentTxnId = current.Txn.RepaymentTxnId, LoanId = loan.LoanId, InstallmentId = l.InstallmentId, PartCode = l.PartCode, AllocatedAmount = c,
                    ValueDate = today,
                });
                credit -= c;
                rest -= c;
            }
            while (rest > 0)
            {
                if (current.Left <= 0) current = queue.Dequeue();
                var take = Math.Min(rest, current.Left);
                Track(new LndAllocation
                {
                    RepaymentTxnId = current.Txn.RepaymentTxnId, LoanId = loan.LoanId, InstallmentId = l.InstallmentId, PartCode = l.PartCode, AllocatedAmount = take,
                    ValueDate = today,
                });
                current.Source.AllocatedAmount += take;
                current.Txn.AllocatedAmount += take;
                perTxn[current.Txn.RepaymentTxnId] = perTxn.GetValueOrDefault(current.Txn.RepaymentTxnId) + take;
                perSource[current.Source.RepaymentSourceId] = (current.Txn.RepaymentTxnId, perSource.GetValueOrDefault(current.Source.RepaymentSourceId).Amount + take);
                current = (current.Source, current.Txn, current.Left - take);
                rest -= take;
            }
        }
        // the fee is taken from the sources too
        var fee = plan.FeeAmount;
        while (fee > 0)
        {
            if (current.Left <= 0) current = queue.Dequeue();
            var take = Math.Min(fee, current.Left);
            current.Source.AllocatedAmount += take;
            current.Txn.AllocatedAmount += take;
            perTxn[current.Txn.RepaymentTxnId] = perTxn.GetValueOrDefault(current.Txn.RepaymentTxnId) + take;
            perSource[current.Source.RepaymentSourceId] = (current.Txn.RepaymentTxnId, perSource.GetValueOrDefault(current.Source.RepaymentSourceId).Amount + take);
            current = (current.Source, current.Txn, current.Left - take);
            fee -= take;
        }

        // GL: LND_RECEIPT once, its bank line taking 230104 Customer Unallocated Receipts
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        var rule = await rules.PlanByCodeAsync(product.ProductCode, LndReceiptService.RuleCode, today, ct)
            ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndReceiptService.RuleCode}.");
        var paid = LndReceiptService.Parts.ToDictionary(p => p, p => lines.Where(l => l.PartCode == p).Sum(l => l.Amount));
        var glLines = LndReceiptService.Lines(rule, paid, [(ColCustomerAccountBook.ReceiptsGlAccount, used)], 0, 0, null, plan.FeeAmount);
        var refs = string.Join(", ", picked.Select(x => x.Txn.RepaymentNumber).Distinct());
        var what = mode switch { Reschedule => "paid and rescheduled", Payoff => "paid off", _ => "bills paid" };
        var doc = new ProductActionDocument("LND_RECEIPT", loan.LoanId.ToString(CultureInfo.InvariantCulture), loan.LoanNumber, today, loan.CurrencyCode,
            $"Finance {loan.LoanNumber}: {what} {used:#,0.00} from {refs}");
        string gl;
        try
        {
            // posted by Collection (18 Dec 2026): CAP-COL, source COLLECTION; the product's accounts
            gl = await posting.PostLinesAsync(rule, glLines, ColCustomerAccountBook.TranSetCode,
                "Finance payment", "3100", product.BusinessLineCode, doc, ct, ColCustomerAccountBook.Source);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        foreach (var (_, txn, _) in picked.DistinctBy(x => x.Txn.RepaymentTxnId))
            await ColCustomerAccountBook.MoveAsync(db, loan.ClientId, today, -perTxn.GetValueOrDefault(txn.RepaymentTxnId), ColCustomerAccountBook.FinancePayment,
                txn.RepaymentTxnId, txn.RepaymentNumber, $"Finance paid · {loan.LoanNumber}", gl, ct);
        var ev = new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = mode switch { Reschedule => "RESCHEDULE", Payoff => "SETTLEMENT", _ => "RECEIPT" }, EventDate = today,
            EventAmount = used, GlTranSetId = gl, SourceDocumentType = "COL_REPAYMENT", SourceDocumentId = picked[0].Txn.RepaymentTxnId,
            Notes = mode switch
            {
                Reschedule => $"From {refs}: dues {plan.DuesAmount:#,0.00}, interest to date {plan.InterestToDate:#,0.00}, fee {plan.FeeAmount:#,0.00}, "
                    + $"principal reduced {plan.PrincipalReduced:#,0.00}. New schedule: {plan.NewCount} instalments of {LndSchedule.FrequencyLabel(plan.NewFrequency)}, "
                    + $"{plan.PrincipalAfter:#,0.00} principal, first due {plan.NewFirstDue:dd MMM yyyy}.",
                Payoff when settlement is not null => $"From {refs}: settlement {settlement.SettlementId} paid {used:#,0.00}; the rest is waived.",
                Payoff => $"From {refs}: paid off {used:#,0.00} (dues {plan.DuesAmount:#,0.00}, principal {plan.PayoffPrincipal:#,0.00}, "
                    + $"interest to date {plan.InterestToDate:#,0.00}, fee {plan.FeeAmount:#,0.00}).",
                _ => $"From {refs}: {plan.Bills.Count} bill(s) paid, " + string.Join(", ", plan.Bills.Select(b => $"{b.InstallmentNo} {b.Total:#,0.00}{(b.Full ? "" : " (part)")}")) + ".",
            },
        };
        db.Set<LndLoanEvent>().Add(ev);
        await db.SaveChangesAsync(ct);
        // what to undo on a reversal, now that the ids are known
        ev.ReversalData = JsonSerializer.Serialize(new LndPaymentUndo(mode, [.. perSource.Select(x => new LndPaymentUndo.Src(x.Key, x.Value.Txn, x.Value.Amount))],
            [.. made.Select(a => a.AllocationId)], [.. fresh.Select(i => i.InstallmentId)], before, loanBefore));
        foreach (var txn in picked.Select(x => x.Txn).Distinct())
        {
            var held = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == txn.RepaymentTxnId && x.StatusCode == "ACTIVE")
                .SumAsync(x => (decimal?)x.SourceAmount, ct) ?? 0;
            txn.StatusCode = txn.AllocatedAmount <= 0 ? "UNALLOCATED" : txn.AllocatedAmount >= held ? "ALLOCATED" : "PARTIALLY_ALLOCATED";
        }
        await db.SaveChangesAsync(ct);
        // the settlement's payment: what is left is waived and the finance closes
        if (settlement is not null && settled is not null)
            await settlements.CompleteAsync(loan, schedule, settlement, settled, today, gl, ct);
        if (mode != Reschedule && schedule.All(x => x.StatusCode is "PAID" or LndEod.Rescheduled))
            await loans.ChangeStatusAsync(loan.LoanId, St.Closed, settlement is not null ? $"Settled from {refs} (settlement {settlement.SettlementId})."
                : mode == Payoff ? $"Paid off from {refs}." : $"Fully repaid from {refs}.", null, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return mode switch
        {
            Reschedule => $"Finance {loan.LoanNumber}: {plan.PrincipalReduced:#,0.00} principal reduced ({gl}); new schedule of {plan.NewCount} instalments.",
            Payoff when settlement is not null => $"Finance {loan.LoanNumber}: settlement paid {used:#,0.00} ({gl}), {settlement.WaivedAmount:#,0.00} waived, and closed.",
            Payoff => $"Finance {loan.LoanNumber}: paid off {used:#,0.00} ({gl}) and closed.",
            _ => $"Finance {loan.LoanNumber}: {used:#,0.00} paid on {plan.Bills.Count} bill(s) ({gl}).",
        };
    }
}
