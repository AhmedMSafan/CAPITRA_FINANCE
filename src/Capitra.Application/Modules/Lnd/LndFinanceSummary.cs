using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>One instalment as the summary's Schedule tab shows it: what was due and paid, when, and how early or late (minus early).</summary>
public sealed record LndSummaryInstallmentDto(int InstallmentNo, DateOnly DueDate, DateOnly InterestDate, decimal Principal, decimal Interest, decimal LateFee,
    decimal TotalDue, decimal Paid, DateOnly? PaidDate, int? Days, string StatusCode);

/// <summary>
/// The finance summary (agreed with Ahmed, 13 Dec 2026, fs-preview2): balances, interest, delinquency (with the times past due), schedule,
/// payments and booking, and every instalment. Worked out from the finance as it is, as of the business date.
/// </summary>
public sealed record LndFinanceSummaryDto(
    long LoanId, string LoanNumber, string ClientName, string? Goods, string StatusCode, string StatusLabel, DateOnly AsOf,
    decimal CurrentBalance, decimal AmortizedBalance, decimal? PayoffToday, decimal OverdueNow,
    decimal AnnualRatePct, string InterestMethodCode, string DayCountCode, decimal InterestAccrued, decimal InterestAccruedNotBilled, decimal InterestPaid,
    decimal InterestSuspense, DateOnly? LastEodDate,
    int DaysLate, string Bucket, int OverdueCount, decimal OverdueAmount, decimal LateFeesCharged, decimal LateFeesPaid, bool IsNonAccrual,
    bool IsWriteOffProposed, int WorstDaysLate, int Late1To29, int Late30, int Late60, int Late90, int Late120,
    int InstallmentsPaid, int InstallmentCount, decimal InstallmentAmount, DateOnly? NextDueDate, decimal? NextDueAmount, DateOnly FirstDueDate,
    DateOnly MaturityDate, decimal FinanceAmount, int TermMonths, decimal TotalInterest,
    int PaymentsCount, decimal TotalPaid, decimal PrincipalPaid, decimal InterestPaidTotal, decimal FeesPaid, int PaidEarly, int PaidOnTime, int PaidLate,
    DateOnly? LastPaymentDate, decimal? LastPaymentAmount, string? LastPaymentRef,
    DateOnly? DeliveryDate, decimal? SupplierPaid, string? SupplierPaidFrom, string? ClaimStatusCode, decimal? ClaimAmount, string HolidayRuleCode,
    IReadOnlyList<LndSummaryInstallmentDto> Installments,
    decimal? PayoffPrincipal = null, decimal? PayoffInterest = null, decimal? PayoffFees = null,
    decimal DelinquentPrincipal = 0, decimal DelinquentInterest = 0, decimal DelinquentLateFees = 0, decimal DelinquentOther = 0,
    decimal? PayoffCharges = null, decimal? PayoffLateFees = null, decimal? PayoffSettlementFee = null,
    decimal ClaimCharges = 0, decimal ClaimInsurance = 0, decimal ClaimDownPayment = 0, decimal ClaimPaid = 0);

public sealed class LndFinanceSummaryService(ICapitraDbContext db, BusinessDay businessDay, ILndParameters parameters)
{
    public async Task<LndFinanceSummaryDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var today = await businessDay.TodayAsync(ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct) ?? "";
        var s = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);

        static decimal Total(LndInstallment i) => i.PrincipalDueAmount + i.InterestDueAmount + i.ChargesDueAmount + i.InsuranceDueAmount + i.LateFeeDueAmount;
        static decimal Paid(LndInstallment i) => i.PrincipalPaidAmount + i.InterestPaidAmount + i.ChargesPaidAmount + i.InsurancePaidAmount + i.LateFeePaidAmount;
        // days of an instalment against its due date: paid in full (minus early), else late so far once due
        int? Days(LndInstallment i) => i.StatusCode == LndEod.Rescheduled ? null : i.StatusCode == "PAID" && i.PaidDate is { } p ? p.DayNumber - i.DueDate.DayNumber
            : i.DueDate < today ? today.DayNumber - i.DueDate.DayNumber : null;
        string Status(LndInstallment i) => i.StatusCode == LndEod.Rescheduled ? LndEod.Rescheduled : i.StatusCode == "PAID"
            ? (Days(i) is < 0 ? "PAID_EARLY" : Days(i) is > 0 ? "PAID_LATE" : "PAID_ON_TIME")
            : i.DueDate < today ? "OVERDUE" : i.StatusCode == "PART_PAID" ? "PART_PAID" : "NOT_DUE";

        var rows = s.Select(i => new LndSummaryInstallmentDto(i.InstallmentNo, i.DueDate, LndEod.Ends(i), i.PrincipalDueAmount, i.InterestDueAmount,
            i.LateFeeDueAmount, Total(i), Paid(i), i.StatusCode == "PAID" ? i.PaidDate : null, Days(i), Status(i))).ToList();

        var overdue = s.Where(i => i.DueDate < today && LndEod.Owed(i) > 0).ToList();
        var daysLate = LndEod.DaysLate(s, today);
        var delays = rows.Select(r => r.Days ?? 0).Where(d => d > 0).ToList();
        var next = s.FirstOrDefault(i => i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled && i.DueDate >= today);
        // the payoff and its parts (Financing Balances, 14 Dec 2026): principal owed; interest overdue plus interest to date (below zero when
        // paid in advance); the fees overdue (charges, insurance, late fees) plus the settlement fee
        decimal? payoff = null, payoffP = null, payoffI = null, payoffF = null, payoffLate = null, payoffFee = null;
        if (loan.StatusCode == LndLoanService.Statuses.Active && s.Count > 0 && LndPrepayment.Make(loan, s, LndPrepayment.Settle, null, today) is { Problem: null } q)
        {
            var due = s.Where(i => i.DueDate <= today).ToList();
            payoff = q.TotalAmount;
            payoffP = due.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount) + q.PrincipalNotDue;
            payoffI = due.Sum(i => i.InterestDueAmount - i.InterestPaidAmount) + q.InterestToDate;
            payoffF = payoff - payoffP - payoffI;
            // the fees split (15 Dec 2026): late fees, the early settlement fee, and the rest (charges and insurance on the bills due)
            payoffLate = due.Sum(i => i.LateFeeDueAmount - i.LateFeePaidAmount);
            payoffFee = q.FeeAmount;
        }

        // payments: the receipts allocated to the finance's instalments
        var allocations = await (from a in db.Set<LndAllocation>().AsNoTracking()
                                 join t in db.Set<ColRepaymentTransaction>() on a.RepaymentTxnId equals t.RepaymentTxnId into ts
                                 from t in ts.DefaultIfEmpty()
                                 where a.LoanId == loanId && a.StatusCode == "ACTIVE"
                                 select new { a.RepaymentTxnId, a.InstallmentId, a.PartCode, a.AllocatedAmount, a.ValueDate, Ref = t == null ? null : t.RepaymentNumber })
            .ToListAsync(ct);
        var dueOf = s.ToDictionary(i => i.InstallmentId, i => i.DueDate);
        var payments = allocations.GroupBy(a => a.RepaymentTxnId).Select(g => new
        {
            Date = g.Min(x => x.ValueDate), Amount = g.Sum(x => x.AllocatedAmount), Ref = g.First().Ref,
            Due = g.Select(x => dueOf.TryGetValue(x.InstallmentId, out var d) ? d : (DateOnly?)null).Where(d => d is not null).Min(),
        }).OrderBy(p => p.Date).ToList();
        decimal Part(string code) => allocations.Where(a => a.PartCode == code).Sum(a => a.AllocatedAmount);
        var last = payments.LastOrDefault();

        var funding = await db.Set<LndCfFunding>().AsNoTracking().Where(x => x.LoanId == loanId && x.StatusCode == "EXECUTED").FirstOrDefaultAsync(ct);
        var status = loan.StatusCode switch
        {
            LndLoanService.Statuses.WrittenOff => ("WRITTEN_OFF", "Written off"),
            LndLoanService.Statuses.Closed => ("CLOSED", "Closed"),
            LndLoanService.Statuses.Active when loan.IsNonAccrual => ("NON_ACCRUAL", "Non-accrual"),
            LndLoanService.Statuses.Active when daysLate > 0 => ("DELINQUENT", $"Delinquent · {daysLate} days"),
            LndLoanService.Statuses.Active => ("ACTIVE", "Active"),
            _ => (loan.StatusCode, loan.StatusCode.Replace('_', ' ')),
        };

        return new LndFinanceSummaryDto(loan.LoanId, loan.LoanNumber, client, loan.GoodsDescription, status.Item1, status.Item2, today,
            s.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount), s.Where(i => LndEod.Ends(i) > today).Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount), payoff, overdue.Sum(i => LndEod.Owed(i)),
            loan.AnnualRatePct, loan.InterestMethodCode, loan.DayCountCode, s.Sum(i => i.InterestAccruedAmount),
            s.Where(i => i.DueDate > today).Sum(i => i.InterestAccruedAmount), s.Sum(i => i.InterestPaidAmount), loan.InterestSuspenseAmount, loan.LastEodDate,
            daysLate, Bucket(daysLate, await BucketEndsAsync(loan.LicenceCode, today, ct)), overdue.Count, overdue.Sum(i => LndEod.Owed(i)), s.Sum(i => i.LateFeeDueAmount), s.Sum(i => i.LateFeePaidAmount),
            loan.IsNonAccrual, loan.IsWriteOffProposed, delays.Count == 0 ? 0 : delays.Max(), delays.Count(d => d < 30), delays.Count(d => d >= 30),
            delays.Count(d => d >= 60), delays.Count(d => d >= 90), delays.Count(d => d >= 120),
            s.Count(i => i.StatusCode == "PAID"), s.Count(i => i.StatusCode != LndEod.Rescheduled), loan.InstallmentAmount, next?.DueDate, next is null ? null : LndEod.Owed(next), loan.FirstDueDate,
            loan.MaturityDate, loan.PrincipalAmount, loan.TermMonths, s.Sum(i => i.InterestDueAmount),
            payments.Count, allocations.Sum(a => a.AllocatedAmount), Part("PRINCIPAL"), Part("INTEREST"),
            allocations.Where(a => a.PartCode is not ("PRINCIPAL" or "INTEREST")).Sum(a => a.AllocatedAmount),
            payments.Count(p => p.Due is { } d && p.Date < d), payments.Count(p => p.Due is { } d && p.Date == d), payments.Count(p => p.Due is { } d && p.Date > d),
            last?.Date, last?.Amount, last?.Ref,
            loan.DeliveryDate, funding?.FundedAmount, funding is null ? null : funding.SourceTypeCode == "BANK" ? "From banks" : "Own capital",
            loan.ClaimStatusCode, loan.ClaimStatusCode is null ? null : LndCfClaimService.Total(loan), loan.HolidayRuleCode,
            rows, payoffP, payoffI, payoffF,
            // the delinquent amount split (14 Dec 2026): what is unpaid on the overdue instalments
            overdue.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount), overdue.Sum(i => i.InterestDueAmount - i.InterestPaidAmount),
            overdue.Sum(i => i.LateFeeDueAmount - i.LateFeePaidAmount),
            overdue.Sum(i => i.ChargesDueAmount - i.ChargesPaidAmount + i.InsuranceDueAmount - i.InsurancePaidAmount),
            payoffF - payoffLate - payoffFee, payoffLate, payoffFee,
            loan.ClaimChargesAmount ?? 0, loan.ClaimInsuranceAmount ?? 0, loan.ClaimDownPaymentAmount ?? 0, LndCfClaimService.Paid(loan));
    }

    /// <summary>The days-late bucket: Current, 1-30, 31-60, 61-90 or 90+.</summary>
    public static string Bucket(int daysLate) => Bucket(daysLate, [30, 60, 90]);

    /// <summary>
    /// The days-late bucket from the line's bucket ends (Line parameters, 15 Dec 2026), e.g. 30 · 90 · 120 · 180: Current, 1-30, 31-90,
    /// 91-120, 121-180 or 180+.
    /// </summary>
    public static string Bucket(int daysLate, IReadOnlyList<int> ends)
    {
        if (daysLate <= 0) return "Current";
        var from = 1;
        foreach (var end in ends)
        {
            if (daysLate <= end) return string.Create(CultureInfo.InvariantCulture, $"{from}-{end}");
            from = end + 1;
        }
        return string.Create(CultureInfo.InvariantCulture, $"{ends[^1]}+");
    }

    /// <summary>The bucket ends in force for the licence (bucket 1 to 4); 30 · 60 · 90 when they are not set.</summary>
    private async Task<IReadOnlyList<int>> BucketEndsAsync(string licence, DateOnly day, CancellationToken ct)
    {
        var ends = new List<int>();
        foreach (var code in new[] { LndParameterCatalog.Codes.Bucket1MaxDays, LndParameterCatalog.Codes.Bucket2MaxDays,
                     LndParameterCatalog.Codes.Bucket3MaxDays, LndParameterCatalog.Codes.Bucket4MaxDays })
            if (await parameters.NumberAsync(code, licence, day, ct) is { } v && (ends.Count == 0 || (int)v > ends[^1])) ends.Add((int)v);
        return ends.Count > 0 ? ends : [30, 60, 90];
    }
}
