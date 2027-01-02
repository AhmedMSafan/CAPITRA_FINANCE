using Capitra.Application.Modules.Tls;
using Capitra.Domain.Modules.Lnd;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// Part prepayment and full early settlement of a retail loan (design deck: "part prepayment needs a product setting: shorter term or
/// lower instalment, and any prepayment fee; full early settlement needs the quote rule: principal, interest accrued to the date,
/// unpaid dues and any fee"). Both are on today's date and use the same model:
/// <list type="bullet">
/// <item>Interest to date: the current period's interest earned from its start (the previous due date, or the payout) to today, evenly,
/// and never less than end of day accrued already.</item>
/// <item>Early settlement = dues not paid (instalments due by today, with late fees) + interest to date + principal not yet due + the
/// settlement fee on that principal. The interest of later periods is not owed. The loan closes.</item>
/// <item>Part prepayment = interest to date + the principal paid early + the prepayment fee on it, with nothing due unpaid. What is left
/// is rebuilt from today over the remaining instalments (lower instalment) or with the same instalment over fewer (shorter term), on the
/// instalments' own due dates; the
/// first rebuilt instalment carries only the interest from today to its due date.</item>
/// </list>
/// </summary>
public static class LndPrepayment
{
    public const string Settle = "SETTLE";
    public const string Prepay = "PREPAY";

    public sealed record Quote(
        string Kind, DateOnly Date, decimal DuesAmount, decimal InterestToDate, decimal PrincipalAmount, decimal FeeAmount, decimal TotalAmount,
        decimal PrincipalNotDue, int? CurrentInstallmentNo, IReadOnlyList<LndScheduleLine> NewSchedule, string? Problem, decimal InsuranceNotDue = 0);

    /// <summary>
    /// The insurance on the bills not yet due and not paid (16 Dec 2026): a premium spread over the bills is owed to the insurer, so paying
    /// off collects it (it is not waived like later interest and charges).
    /// </summary>
    public static decimal InsuranceNotDue(IEnumerable<LndInstallment> schedule, DateOnly day) =>
        schedule.Where(i => i.DueDate > day && i.StatusCode != LndEod.Rescheduled).Sum(i => i.InsuranceDueAmount - i.InsurancePaidAmount);

    /// <summary>The instalment whose period runs today (the first one due after today) and the day its period started.</summary>
    public static (LndInstallment? Current, DateOnly Start) CurrentPeriod(IReadOnlyList<LndInstallment> schedule, DateOnly disbursement, DateOnly day,
        DateOnly? rescheduledOn = null)
    {
        var start = disbursement;
        foreach (var i in schedule.Where(x => x.StatusCode != LndEod.Rescheduled).OrderBy(x => x.InstallmentNo))
        {
            if (rescheduledOn is { } r && r > start && LndEod.Ends(i) > r) start = r;
            if (LndEod.Ends(i) > day) return (i, start);
            start = LndEod.Ends(i);
        }
        return (null, start);
    }

    /// <summary>The current period's interest earned by today and not paid: even over the period, at least what end of day accrued.</summary>
    public static decimal InterestToDate(LndInstallment current, DateOnly start, DateOnly day) =>
        Math.Max(0, Earned(current, start, day) - current.InterestPaidAmount);

    /// <summary>The current period's interest earned by today: even over the period, at least what end of day accrued.</summary>
    public static decimal Earned(LndInstallment current, DateOnly start, DateOnly day)
    {
        var days = LndEod.Ends(current).DayNumber - start.DayNumber;
        var share = day <= start || days <= 0 ? 0 : R(current.InterestDueAmount * (day.DayNumber - start.DayNumber) / days);
        return Math.Min(current.InterestDueAmount, Math.Max(share, current.InterestAccruedAmount));
    }

    /// <summary>
    /// A settlement's interest to date (Ahmed, 14 Dec 2026): the current period's interest earned by today, less the interest already
    /// paid on the current and later periods. Below zero when interest was paid in advance: it then lowers the payoff.
    /// </summary>
    public static decimal SettleInterest(IReadOnlyList<LndInstallment> schedule, LndInstallment? current, DateOnly start, DateOnly day) =>
        current is null ? 0 : Earned(current, start, day) - schedule.Where(i => i.StatusCode != LndEod.Rescheduled && i.DueDate > day && LndEod.Ends(i) > day).Sum(i => i.InterestPaidAmount);

    public static decimal Dues(IEnumerable<LndInstallment> schedule, DateOnly day) =>
        schedule.Where(i => i.DueDate <= day).Sum(i => LndReceiptService.Owed(i).Values.Sum());

    public static decimal PrincipalNotDue(IEnumerable<LndInstallment> schedule, DateOnly day) =>
        schedule.Where(i => i.DueDate > day).Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount);

    /// <summary>The quote of a settlement (principal ignored) or of a part prepayment of that principal, on the day.</summary>
    public static Quote Make(LndLoan loan, IReadOnlyList<LndInstallment> schedule, string kind, decimal? principal, DateOnly day)
    {
        var ordered = schedule.OrderBy(x => x.InstallmentNo).ToList();
        var dues = Dues(ordered, day);
        var notDue = PrincipalNotDue(ordered, day);
        var (current, start) = CurrentPeriod(ordered, loan.DisbursementDate, day, loan.RescheduledOn);
        var toDate = current is null ? 0 : InterestToDate(current, start, day);
        Quote Fail(string problem) => new(kind, day, dues, toDate, 0, 0, 0, notDue, current?.InstallmentNo, [], problem);

        var early = !LndProductTerms.InWindow(loan.EarlyPaymentWindow, loan.MaturityDate, day);
        if (loan.StatusCode != "ACTIVE") return Fail("Only an active loan can be prepaid or settled.");
        // paying off is always allowed (15 Dec 2026); the product's switch is for Pay & reschedule
        if (kind != Settle && !loan.IsPrepaymentAllowed) return Fail("The finance's product does not allow Pay & reschedule.");
        if (kind == Settle)
        {
            // inside the early payment window before maturity paying off is not early: no fee (15 Dec 2026)
            var fee = early ? R(notDue * loan.EarlySettlementFeePct / 100m) : 0;
            var interest = SettleInterest(ordered, current, start, day);
            var insurance = InsuranceNotDue(ordered, day);
            return new Quote(kind, day, dues, interest, notDue, fee, dues + interest + notDue + fee + insurance, notDue, current?.InstallmentNo, [], null, insurance);
        }
        if (kind != Prepay) return Fail("Choose a part prepayment or an early settlement.");
        if (current is null) return Fail("No instalment is left to prepay. Use early settlement.");
        if (dues > 0) return Fail($"{dues:#,0.00} is due and not paid. Receive it first, or settle the loan.");
        var p = R(principal ?? 0);
        if (p <= 0) return Fail("Enter the principal to pay early.");
        if (p >= notDue) return Fail($"That is all the principal left ({notDue:#,0.00}). Use early settlement.");
        var prepayFee = early ? R(p * loan.PrepaymentFeePct / 100m) : 0;
        var rest = ordered.Where(i => i.DueDate > day).ToList();
        var lines = Rebuild(loan, rest, notDue - p, day, start);
        return new Quote(kind, day, 0, toDate, p, prepayFee, toDate + p + prepayFee, notDue, current.InstallmentNo, lines, null);
    }

    /// <summary>
    /// The instalments left after a part prepayment, from the current one: the same count and a lower instalment, or the same
    /// instalment and fewer. The first one's interest is only for the days from today to its due date.
    /// </summary>
    public static IReadOnlyList<LndScheduleLine> Rebuild(LndLoan loan, IReadOnlyList<LndInstallment> rest, decimal balance, DateOnly day, DateOnly start)
    {
        // a schedule that is not level (from the Finance Calculator: equal principal, separate interest dates, a payment at maturity,
        // a rate change) is not rebuilt as level instalments: it keeps its own shape (see KeepShape)
        if (!IsLevel(rest)) return KeepShape(loan, rest, balance, day, start);
        var n = rest.Count;
        var first = rest[0].DueDate;
        var count = n;
        if (loan.PrepaymentRecalcCode == "REDUCE_TERM")
        {
            if (loan.InterestMethodCode == "FLAT")
            {
                var each = rest[0].PrincipalDueAmount - rest[0].PrincipalPaidAmount;
                count = each <= 0 ? n : Math.Clamp((int)Math.Ceiling(balance / each), 1, n);
            }
            else
            {
                var target = loan.InstallmentAmount;
                count = 1;
                while (count < n && LndSchedule.BuildCount(balance, count, loan.RepaymentFrequencyCode, loan.InterestMethodCode, loan.AnnualRatePct, first)[0].Total > target)
                    count++;
            }
        }
        var lines = LndSchedule.BuildCount(balance, count, loan.RepaymentFrequencyCode, loan.InterestMethodCode, loan.AnnualRatePct, first).ToList();
        // the due dates stay as they are (a schedule from the Finance Calculator may have month-end or other dates); only the amounts change
        for (var k = 0; k < lines.Count; k++) lines[k] = lines[k] with { DueDate = rest[k].DueDate };
        var period = first.DayNumber - start.DayNumber;
        if (period > 0 && day > start)
            lines[0] = lines[0] with { Interest = R(lines[0].Interest * (first.DayNumber - day.DayNumber) / period) };
        return lines;
    }

    /// <summary>True when every instalment left but the last has the same total (the product's level or flat instalments).</summary>
    public static bool IsLevel(IReadOnlyList<LndInstallment> rest)
    {
        if (rest.Count <= 2) return true;
        var first = rest[0].PrincipalDueAmount + rest[0].InterestDueAmount;
        return rest.Take(rest.Count - 1).All(i => Math.Abs(i.PrincipalDueAmount + i.InterestDueAmount - first) <= 0.01m);
    }

    /// <summary>
    /// The rest of an irregular schedule after a part prepayment, on the same dates and in the same shape: each instalment's principal
    /// falls in proportion to the principal paid early (the last takes the rounding), and the interest is worked out again on the lower
    /// balance with the loan's rate and day count, from today for the first one. Lines that had no interest (principal-only dates of a
    /// separate calendar) still have none: their interest moves to the next line that has interest, as before. The count stays the
    /// same, also for a shorter-term product, because the payments are not equal and so cannot simply be dropped from the end.
    /// </summary>
    public static IReadOnlyList<LndScheduleLine> KeepShape(LndLoan loan, IReadOnlyList<LndInstallment> rest, decimal balance, DateOnly day, DateOnly start)
    {
        var old = rest.Select(i => i.PrincipalDueAmount - i.PrincipalPaidAmount).ToList();
        var oldTotal = old.Sum();
        var method = LndLoanService.CalculatorDayCount(loan.DayCountCode);
        var lines = new List<LndScheduleLine>(rest.Count);
        var open = balance;
        var from = day > start ? day : start;
        var pending = 0m;
        for (var k = 0; k < rest.Count; k++)
        {
            var last = k == rest.Count - 1;
            var principal = last ? open : Math.Min(open, oldTotal > 0 ? R(old[k] * balance / oldTotal) : 0);
            pending += open * loan.AnnualRatePct / 100m * TlsLoanCalculator.YearFraction(from, rest[k].DueDate, method);
            var interest = 0m;
            if (last || rest[k].InterestDueAmount > 0)
            {
                interest = R(pending);
                pending = 0;
            }
            lines.Add(new LndScheduleLine(k + 1, rest[k].DueDate, open, principal, interest, open - principal));
            open -= principal;
            from = rest[k].DueDate;
        }
        return lines;
    }

    private static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
