namespace Capitra.Application.Modules.Lnd;

/// <summary>One instalment of a schedule: its due date, principal and interest, and the principal before and after it.</summary>
public sealed record LndScheduleLine(int InstallmentNo, DateOnly DueDate, decimal OpeningPrincipal, decimal Principal, decimal Interest, decimal ClosingPrincipal)
{
    public decimal Total => Principal + Interest;
}

/// <summary>
/// The repayment schedule of a retail loan (design deck: one schedule engine for every lending product).
/// Three schedule types (see ScheduleTypes); each period's interest on a balance is the balance times the yearly rate divided by the
/// periods in a year. Every amount is in 2 decimals; the last instalment takes the rounding, so the principal always adds up.
/// </summary>
public static class LndSchedule
{
    /// <summary>What happens to a due date on a weekend or holiday (13 Dec 2026, T24's date convention); interest still runs to the schedule's date.</summary>
    public static readonly string[] HolidayRules = ["MODIFIED_FORWARD", "FORWARD", "BACKWARD", "NONE"];

    /// <summary>
    /// The day to pay for a schedule date: the date itself on a business day; else the next business day (FORWARD), the one before
    /// (BACKWARD), or the next one unless it falls in the next month, then the one before (MODIFIED_FORWARD); NONE keeps the date.
    /// </summary>
    public static DateOnly PayDate(DateOnly date, string? rule, Func<DateOnly, bool> isBusinessDay, Func<DateOnly, DateOnly> onOrAfter, Func<DateOnly, DateOnly> onOrBefore)
    {
        if (rule == "NONE" || isBusinessDay(date)) return date;
        if (rule == "BACKWARD") return onOrBefore(date);
        var forward = onOrAfter(date);
        return rule == "FORWARD" || forward.Month == date.Month ? forward : onOrBefore(date);
    }

    /// <summary>
    /// How often the customer pays (Ahmed, 15 Dec 2026): "every N week, month or year", stored as N_UNIT (1_MONTH, 2_WEEK, 1_YEAR).
    /// The codes before it (WEEKLY, FORTNIGHTLY, MONTHLY) still read as 1_WEEK, 2_WEEK and 1_MONTH.
    /// </summary>
    public static readonly string[] Units = ["WEEK", "MONTH", "YEAR"];

    public static (int Every, string Unit) Every(string? frequency)
    {
        var f = (frequency ?? "").Trim().ToUpperInvariant();
        switch (f)
        {
            case "WEEKLY": return (1, "WEEK");
            case "FORTNIGHTLY": return (2, "WEEK");
            case "MONTHLY": return (1, "MONTH");
        }
        var parts = f.Split('_');
        if (parts.Length == 2 && int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            && n is >= 1 and <= 99 && Units.Contains(parts[1]))
            return (n, parts[1]);
        throw new ArgumentException($"Unknown repayment frequency {frequency}.", nameof(frequency));
    }

    public static bool IsFrequency(string? frequency)
    {
        try { _ = Every(frequency); return true; }
        catch (ArgumentException) { return false; }
    }

    public static string Frequency(int every, string unit) => $"{every.ToString(System.Globalization.CultureInfo.InvariantCulture)}_{unit}";

    /// <summary>The frequency as the screen and the documents word it: "every month", "every 2 weeks".</summary>
    public static string FrequencyLabel(string? frequency)
    {
        if (!IsFrequency(frequency)) return frequency ?? "—";
        var (n, unit) = Every(frequency);
        var u = unit.ToLowerInvariant();
        return n == 1 ? $"every {u}" : $"every {n.ToString(System.Globalization.CultureInfo.InvariantCulture)} {u}s";
    }

    /// <summary>Instalments in a year: 52, 12 or 1 divided by the number of units between them.</summary>
    public static decimal PeriodsPerYear(string frequency)
    {
        var (n, unit) = Every(frequency);
        return unit switch { "WEEK" => 52m, "MONTH" => 12m, _ => 1m } / n;
    }

    /// <summary>How many instalments a term in months makes, at least one.</summary>
    public static int InstallmentCount(int termMonths, string frequency) =>
        Math.Max(1, (int)Math.Round(termMonths * PeriodsPerYear(frequency) / 12m, MidpointRounding.AwayFromZero));

    /// <summary>The due date of instalment i (1-based): the first due date, then every N weeks, months or years.</summary>
    public static DateOnly DueDate(DateOnly first, int i, string frequency)
    {
        var (n, unit) = Every(frequency);
        return unit switch
        {
            "WEEK" => first.AddDays(7 * n * (i - 1)),
            "YEAR" => first.AddYears(n * (i - 1)),
            _ => first.AddMonths(n * (i - 1)),
        };
    }

    /// <summary>The usual first due date: one period after the disbursement.</summary>
    public static DateOnly DefaultFirstDueDate(DateOnly disbursement, string frequency) => DueDate(disbursement, 2, frequency);

    /// <summary>
    /// The schedule types (Ahmed, 15 Dec 2026): DECLINING equal instalments, interest on the balance due; FLAT equal instalments with
    /// equal principal and equal interest, the interest on the original amount; EQUAL_PRINCIPAL the same principal each time and the
    /// interest on the balance due, so the instalment goes down.
    /// </summary>
    public static readonly string[] ScheduleTypes = ["DECLINING", "FLAT", "EQUAL_PRINCIPAL"];

    public static IReadOnlyList<LndScheduleLine> Build(
        decimal amount, int termMonths, string frequency, string interestMethod, decimal annualRatePct, DateOnly firstDueDate) =>
        Lines(amount, InstallmentCount(termMonths, frequency), frequency, interestMethod, annualRatePct, firstDueDate, termMonths / 12m);

    /// <summary>A schedule of a given number of instalments (a rebuilt schedule): the flat interest is that of n periods.</summary>
    public static IReadOnlyList<LndScheduleLine> BuildCount(decimal amount, int n, string frequency, string interestMethod, decimal annualRatePct, DateOnly firstDueDate)
    {
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(n), "At least one instalment.");
        return Lines(amount, n, frequency, interestMethod, annualRatePct, firstDueDate, n / PeriodsPerYear(frequency));
    }

    private static List<LndScheduleLine> Lines(decimal amount, int n, string frequency, string interestMethod, decimal annualRatePct, DateOnly firstDueDate, decimal flatYears)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "The amount must be more than zero.");
        var lines = new List<LndScheduleLine>(n);
        var balance = amount;
        switch (interestMethod)
        {
            case "FLAT":
            {
                var totalInterest = R(amount * annualRatePct / 100m * flatYears);
                var principalEach = R(amount / n);
                var interestEach = R(totalInterest / n);
                var interestLeft = totalInterest;
                for (var i = 1; i <= n; i++)
                {
                    var last = i == n;
                    var principal = last ? balance : principalEach;
                    var interest = last ? interestLeft : interestEach;
                    lines.Add(new LndScheduleLine(i, DueDate(firstDueDate, i, frequency), balance, principal, interest, balance - principal));
                    balance -= principal;
                    interestLeft -= interest;
                }
                return lines;
            }
            case "EQUAL_PRINCIPAL":
            {
                var rate = annualRatePct / 100m / PeriodsPerYear(frequency);
                var principalEach = R(amount / n);
                for (var i = 1; i <= n; i++)
                {
                    var interest = R(balance * rate);
                    var principal = i == n ? balance : Math.Min(balance, principalEach);
                    lines.Add(new LndScheduleLine(i, DueDate(firstDueDate, i, frequency), balance, principal, interest, balance - principal));
                    balance -= principal;
                }
                return lines;
            }
            case "DECLINING":
            {
                var rate = annualRatePct / 100m / PeriodsPerYear(frequency);
                var instalment = rate == 0 ? R(amount / n) : R(amount * rate / (1 - 1 / Power(1 + rate, n)));
                for (var i = 1; i <= n; i++)
                {
                    var interest = R(balance * rate);
                    var principal = i == n ? balance : Math.Min(balance, instalment - interest);
                    lines.Add(new LndScheduleLine(i, DueDate(firstDueDate, i, frequency), balance, principal, interest, balance - principal));
                    balance -= principal;
                }
                return lines;
            }
            default:
                throw new ArgumentException($"Unknown schedule type {interestMethod}.", nameof(interestMethod));
        }
    }

    private static decimal R(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal Power(decimal value, int n)
    {
        var result = 1m;
        for (var i = 0; i < n; i++) result *= value;
        return result;
    }
}
