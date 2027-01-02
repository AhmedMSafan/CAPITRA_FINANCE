using Capitra.Domain.Modules.Lnd;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The day's rules of Consumer Finance end of day (design deck; Ahmed, 4 Nov 2026), worked out for one loan and one business day.
/// <list type="bullet">
/// <item>Accrual on the amortized balance (Ahmed, 13 Dec 2026): a period runs from the payout or a due date (that day included) to the next
/// due date (not included), so on a due date the amortized balance first drops by that instalment's principal, paid or not, early or
/// late, and the day's interest is on the new balance. Declining balance: the day's interest is the amortized balance (the period's
/// opening principal) × the rate ÷ the day basis (360 or 365); flat: the instalment's interest spread evenly. The period's last day
/// takes the rounding, so the interest accrued always equals the schedule's; an instalment whose period is over and is not fully
/// accrued (a day missed) gets the rest.</item>
/// <item>Days late: the days since the due date of the oldest instalment not paid in full.</item>
/// <item>Late fee: none while an instalment is paid in full within the grace days; once they pass, it is charged from day 1 (a daily
/// fee for every day so far, then each day; a fixed or one-off fee once). No cap.</item>
/// <item>Non-accrual: at the non-accrual days the interest and late fees accrued and not paid move from income to suspense, and new
/// ones go to suspense; suspense follows what is still unpaid (a payment releases its part to income); when the loan is no longer
/// late (days late 0), or is closed, all of it goes back to income.</item>
/// <item>Write-off: a loan at or beyond the write-off days is proposed for write-off (the decision itself comes with its own step).</item>
/// </list>
/// </summary>
public static class LndEod
{
    /// <summary>What one loan's day gave, for GL and for the run's totals.</summary>
    public sealed record Result(
        decimal InterestAccrued, decimal InterestSuspended, decimal LateFeeCharged, decimal LateFeeSuspended,
        decimal InterestToSuspense, decimal InterestFromSuspense, decimal LateFeeToSuspense, decimal LateFeeFromSuspense,
        int DaysLate, bool WentNonAccrual, bool Cured, bool NewlyProposedForWriteOff)
    {
        public IReadOnlyDictionary<string, decimal> Amounts => new Dictionary<string, decimal>
        {
            ["INTEREST_ACCRUED"] = InterestAccrued, ["INTEREST_SUSPENDED"] = InterestSuspended,
            ["LATE_FEE_CHARGED"] = LateFeeCharged, ["LATE_FEE_SUSPENDED"] = LateFeeSuspended,
            ["INTEREST_TO_SUSPENSE"] = InterestToSuspense, ["INTEREST_FROM_SUSPENSE"] = InterestFromSuspense,
            ["LATE_FEE_TO_SUSPENSE"] = LateFeeToSuspense, ["LATE_FEE_FROM_SUSPENSE"] = LateFeeFromSuspense,
        };
    }

    /// <summary>
    /// Runs one business day on one loan and its schedule (changed in place): accrual, days late, late fees, non-accrual and suspense,
    /// cure, and the write-off proposal. An active loan gets the full day; a closed loan only has its last interest accrued and its
    /// suspense released.
    /// </summary>
    // stopLateFees: an open hardship case stops late fees on the day (22 Dec 2026); no fee is charged and the days are counted as if it were,
    // so nothing is charged back once the case ends
    public static Result Process(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day, int nonAccrualDays, int writeOffDays,
        bool stopLateFees = false)
    {
        decimal accrued = 0, suspended = 0, feeCharged = 0, feeSuspended = 0, toSusp = 0, fromSusp = 0, feeToSusp = 0, feeFromSusp = 0;
        bool wentNa = false, cured = false;
        var ordered = schedule.OrderBy(x => x.InstallmentNo).ToList();

        if (loan.StatusCode != "ACTIVE")
        {
            // closed: the interest not accrued yet was paid, so it is income; suspense goes back to income
            foreach (var i in ordered.Where(x => x.InterestAccruedAmount < x.InterestDueAmount))
            {
                accrued += i.InterestDueAmount - i.InterestAccruedAmount;
                i.InterestAccruedAmount = i.InterestDueAmount;
            }
            fromSusp = loan.InterestSuspenseAmount;
            feeFromSusp = loan.LateFeeSuspenseAmount;
            var wasNaClosed = loan.IsNonAccrual;
            loan.InterestSuspenseAmount = 0;
            loan.LateFeeSuspenseAmount = 0;
            loan.IsNonAccrual = false;
            loan.DaysLate = 0;
            loan.LastEodDate = day;
            return new Result(accrued, 0, 0, 0, 0, fromSusp, 0, feeFromSusp, 0, false, wasNaClosed, false);
        }

        var late = DaysLate(ordered, day);
        var wasNa = loan.IsNonAccrual;
        var na = wasNa ? late > 0 : late >= nonAccrualDays;

        if (!wasNa && na)
        {
            wentNa = true;
            toSusp = UnpaidAccrued(ordered);
            feeToSusp = UnpaidLateFee(ordered);
            loan.InterestSuspenseAmount += toSusp;
            loan.LateFeeSuspenseAmount += feeToSusp;
        }

        var (inst, interest) = DailyInterest(ordered, loan, day);
        var parts = CatchUp(ordered, day).ToList();
        if (inst is not null && interest > 0) parts.Add((inst, interest));
        foreach (var (i, amount) in parts)
        {
            i.InterestAccruedAmount += amount;
            if (na) { suspended += amount; loan.InterestSuspenseAmount += amount; }
            else accrued += amount;
        }

        foreach (var i in ordered)
        {
            var (fee, days) = LateFee(loan, i, day);
            i.LateFeeDays = days;
            if (fee <= 0 || stopLateFees) continue;
            i.LateFeeDueAmount += fee;
            if (na) { feeSuspended += fee; loan.LateFeeSuspenseAmount += fee; }
            else feeCharged += fee;
        }

        if (wasNa && !na)
        {
            cured = true;
            fromSusp = loan.InterestSuspenseAmount;
            feeFromSusp = loan.LateFeeSuspenseAmount;
            loan.InterestSuspenseAmount = 0;
            loan.LateFeeSuspenseAmount = 0;
        }
        else if (na)
        {
            // suspense holds what is still unpaid: what was paid since is income, and what is owed again (a receipt reversed) goes back
            var interestGap = loan.InterestSuspenseAmount - UnpaidAccrued(ordered);
            var feeGap = loan.LateFeeSuspenseAmount - UnpaidLateFee(ordered);
            if (interestGap > 0) fromSusp = interestGap; else toSusp += -interestGap;
            if (feeGap > 0) feeFromSusp = feeGap; else feeToSusp += -feeGap;
            loan.InterestSuspenseAmount -= interestGap;
            loan.LateFeeSuspenseAmount -= feeGap;
        }

        var writeOff = late >= writeOffDays;
        var proposed = writeOff && !loan.IsWriteOffProposed;
        loan.IsWriteOffProposed = writeOff;
        loan.IsNonAccrual = na;
        loan.DaysLate = late;
        loan.LastEodDate = day;
        return new Result(accrued, suspended, feeCharged, feeSuspended, toSusp, fromSusp, feeToSusp, feeFromSusp, late, wentNa, cured, proposed);
    }

    /// <summary>Interest accrued and not paid yet (interest paid before end of day accrued it counts as nothing unpaid).</summary>
    public static decimal UnpaidAccrued(IEnumerable<LndInstallment> schedule) =>
        schedule.Sum(i => Math.Max(0, i.InterestAccruedAmount - i.InterestPaidAmount));

    public static decimal UnpaidLateFee(IEnumerable<LndInstallment> schedule) => schedule.Sum(i => i.LateFeeDueAmount - i.LateFeePaidAmount);

    /// <summary>
    /// The interest earned on the day, and the instalment it belongs to: the period [previous due date or payout, due date). Nothing before
    /// the payout or from maturity on.
    /// </summary>
    public static (LndInstallment? Installment, decimal Amount) DailyInterest(IReadOnlyList<LndInstallment> schedule, LndLoan loan, DateOnly day)
    {
        var previous = loan.DisbursementDate;
        foreach (var i in schedule.Where(x => x.StatusCode != Rescheduled).OrderBy(x => x.InstallmentNo))
        {
            // after a Pay & reschedule the new schedule's first period starts on that day (15 Dec 2026)
            if (loan.RescheduledOn is { } r && r > previous && Ends(i) > r) previous = r;
            var end = Ends(i);
            if (day >= previous && day < end)
            {
                var rest = i.InterestDueAmount - i.InterestAccruedAmount;
                if (rest <= 0) return (i, 0);
                if (day == end.AddDays(-1)) return (i, rest);
                var days = end.DayNumber - previous.DayNumber;
                var daily = loan.InterestMethodCode is "DECLINING" or "EQUAL_PRINCIPAL" && loan.AnnualRatePct > 0 && i.OpeningPrincipalAmount > 0
                    ? i.OpeningPrincipalAmount * loan.AnnualRatePct / 100m / DayBasis(loan.DayCountCode)
                    : i.InterestDueAmount / days;
                return (i, Math.Min(rest, Math.Round(daily, 2, MidpointRounding.AwayFromZero)));
            }
            previous = end;
        }
        return (null, 0);
    }

    /// <summary>An instalment replaced by a Pay &amp; reschedule (15 Dec 2026): kept for history, closed at what was paid on it.</summary>
    public const string Rescheduled = "RESCHEDULED";

    /// <summary>Where the instalment's interest period ends: its interest date (the schedule's own date), the due date when none is set.</summary>
    public static DateOnly Ends(LndInstallment i) => i.InterestDate == default ? i.DueDate : i.InterestDate;

    /// <summary>The days of a year in the finance's day count: 360 for the 360-day conventions, else 365.</summary>
    public static decimal DayBasis(string? dayCountCode) => (dayCountCode ?? "").Trim().ToUpperInvariant() is "ACT_360" or "30_360" or "THIRTY_360" ? 360m : 365m;

    /// <summary>The instalments whose period is over (due date reached) but not fully accrued: a day was missed; they take the rest.</summary>
    public static IEnumerable<(LndInstallment Installment, decimal Amount)> CatchUp(IEnumerable<LndInstallment> schedule, DateOnly day) =>
        schedule.Where(i => (Ends(i) <= day || i.StatusCode == Rescheduled) && i.InterestAccruedAmount < i.InterestDueAmount).Select(i => (i, i.InterestDueAmount - i.InterestAccruedAmount));

    public static decimal Owed(LndInstallment i, bool withLateFee = true) =>
        i.PrincipalDueAmount - i.PrincipalPaidAmount + i.InterestDueAmount - i.InterestPaidAmount + i.ChargesDueAmount - i.ChargesPaidAmount
        + i.InsuranceDueAmount - i.InsurancePaidAmount + (withLateFee ? i.LateFeeDueAmount - i.LateFeePaidAmount : 0);

    /// <summary>Days late of one instalment on the day: 0 when paid in full or not yet due.</summary>
    public static int DaysLate(LndInstallment i, DateOnly day) => Owed(i, false) > 0 && day > i.DueDate ? day.DayNumber - i.DueDate.DayNumber : 0;

    /// <summary>The loan's days late: those of its oldest instalment not paid in full.</summary>
    public static int DaysLate(IEnumerable<LndInstallment> schedule, DateOnly day) =>
        schedule.OrderBy(x => x.InstallmentNo).Select(x => DaysLate(x, day)).FirstOrDefault(x => x > 0);

    /// <summary>
    /// The late fee to charge today on one instalment, and its new count of fee days (15 Dec 2026): assessed once (a fixed amount or a
    /// percentage) when the grace days pass, or a yearly rate accrued each day late (rate / the day count's year, per day). The base is the
    /// total bill (without late fees), its unpaid part, or its unpaid principal.
    /// </summary>
    public static (decimal Fee, int Days) LateFee(LndLoan loan, LndInstallment i, DateOnly day)
    {
        var late = DaysLate(i, day);
        if (late <= loan.LateFeeGraceDays || loan.LateFeeTypeCode == "NONE") return (0, i.LateFeeDays);
        var once = loan.LateFeeTypeCode is "FLAT" or "PCT_ONCE";
        if (once && i.LateFeeDays > 0) return (0, i.LateFeeDays);
        var baseAmount = loan.LateFeeBaseCode switch
        {
            "OVERDUE_PRINCIPAL" => i.PrincipalDueAmount - i.PrincipalPaidAmount,
            "TOTAL_BILL" => i.PrincipalDueAmount + i.InterestDueAmount + i.ChargesDueAmount + i.InsuranceDueAmount,
            _ => Owed(i, false),
        };
        var rate = (loan.LateFeeRatePct ?? 0) / 100m;
        var fee = loan.LateFeeTypeCode switch
        {
            "FLAT" => loan.LateFeeFlatAmount ?? 0,
            "PCT_ONCE" => R(baseAmount * rate),
            "PCT_DAILY" => R(baseAmount * rate / DayBasis(loan.DayCountCode)) * (late - i.LateFeeDays),
            _ => 0,
        };
        return (Math.Max(0, fee), late);
    }

    private static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
