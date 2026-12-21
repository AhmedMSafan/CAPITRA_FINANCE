using System.Globalization;
using System.Text.RegularExpressions;
using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Lnd;
using P = Capitra.Application.Modules.Lnd.LndParameterCatalog.Codes;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The FRA rules of a consumer finance that are CF line parameters, each with its switch (Ahmed, 21 Dec 2026, Preview 61, A1-A3):
/// <list type="bullet">
/// <item>Early payment (Law 18/2020 Art 10.6, Decree 869/2021 Cl 10): Pay off and Pay and reschedule only from instalment N, and only the notice
/// days after the customer's written notice; inside the product's early payment window before maturity, paying is not early and is not checked.
/// A product's prepayment and early settlement fees cannot be above the maximum fee.</item>
/// <item>The minimum term (Law 18/2020 Art 1.3): New Finance and Credit approval stop a shorter term.</item>
/// <item>Banned goods (Decree 83/2021, FRA circular Sep 2026): New Finance stops goods whose category or description holds a banned word.</item>
/// </list>
/// A switch off, or a parameter with no approved value, means no check.
/// </summary>
public sealed class LndLegalRules(ILndParameters parameters, IClock clock)
{
    private const string Cf = LndParameterCatalog.ConsumerFinance;

    private DateOnly Today => LndLoanService.CairoToday(clock);

    private async Task<bool> OnAsync(string code, CancellationToken ct) => await parameters.ValueAsync(code, Cf, Today, ct) == "true";

    /// <summary>Why the finance cannot be paid early today, or null. Only for a consumer finance outside its early payment window.</summary>
    public async Task<string?> EarlyPayProblemAsync(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day, CancellationToken ct)
    {
        if (loan.LicenceCode != Cf || LndProductTerms.InWindow(loan.EarlyPaymentWindow, loan.MaturityDate, day)) return null;
        if (!await OnAsync(P.EarlyPayCheck, ct)) return null;
        var from = (int)(await parameters.NumberAsync(P.EarlyPayFromInstalment, Cf, Today, ct) ?? 0);
        var notice = (int)(await parameters.NumberAsync(P.EarlyPayNoticeDays, Cf, Today, ct) ?? 0);
        return EarlyPayProblem(loan, schedule, day, from, notice);
    }

    /// <summary>The rule itself: the current instalment must be at least <paramref name="fromInstalment"/>, and the notice old enough.</summary>
    public static string? EarlyPayProblem(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day, int fromInstalment, int noticeDays)
    {
        var (current, _) = LndPrepayment.CurrentPeriod([.. schedule.OrderBy(x => x.InstallmentNo)], loan.DisbursementDate, day, loan.RescheduledOn);
        if (current is not null && current.InstallmentNo < fromInstalment)
        {
            var allowed = schedule.Where(x => x.InstallmentNo == fromInstalment - 1).Select(x => (DateOnly?)LndEod.Ends(x)).FirstOrDefault();
            return $"Paying early is allowed from instalment {fromInstalment}" + (allowed is { } a ? $" (from {a:dd MMM yyyy})." : ".");
        }
        if (noticeDays <= 0) return null;
        if (loan.EarlyPayNoticeDate is not { } given)
            return $"Record the customer's written notice to pay early on the finance first; paying is allowed {noticeDays} days after it.";
        var from = given.AddDays(noticeDays);
        return day < from ? $"The written notice is dated {given:dd MMM yyyy}; paying early is allowed from {from:dd MMM yyyy} ({noticeDays} days)." : null;
    }

    /// <summary>Why a product's fees are above the maximum early payment fee, or null.</summary>
    public async Task<string?> FeeProblemAsync(decimal prepaymentFeePct, decimal earlySettlementFeePct, CancellationToken ct)
    {
        if (!await OnAsync(P.EarlyPayCheck, ct) || await parameters.NumberAsync(P.EarlyPayMaxFeePct, Cf, Today, ct) is not { } max) return null;
        var top = Math.Max(prepaymentFeePct, earlySettlementFeePct);
        return top > max ? $"The early payment fee ({top.ToString("0.##", CultureInfo.InvariantCulture)}%) is above the maximum of {max.ToString("0.##", CultureInfo.InvariantCulture)}% (CF line parameters)." : null;
    }

    /// <summary>Why the term is too short, or null.</summary>
    public async Task<string?> TermProblemAsync(int termMonths, CancellationToken ct)
    {
        if (!await OnAsync(P.MinTermCheck, ct) || await parameters.NumberAsync(P.MinTermMonths, Cf, Today, ct) is not { } min) return null;
        return termMonths < min ? $"The term is {termMonths} months; a consumer finance is at least {min:0} months." : null;
    }

    /// <summary>Why the goods cannot be financed, or null: the banned word found in the category or the description.</summary>
    public async Task<string?> GoodsProblemAsync(string? categoryCode, string? categoryName, string? description, CancellationToken ct)
    {
        if (!await OnAsync(P.BannedGoodsCheck, ct)) return null;
        var list = await parameters.ValueAsync(P.BannedGoods, Cf, Today, ct);
        return BannedWord(list, categoryCode, categoryName, description) is { } word
            ? $"Consumer finance cannot finance \"{word}\" (banned goods, CF line parameters)."
            : null;
    }

    /// <summary>
    /// The first banned word in the texts, any case; the code's underscores count as spaces. A word in Latin letters must stand alone ("gold",
    /// not "golden"); an Arabic word may carry its prefixes ("الذهب").
    /// </summary>
    public static string? BannedWord(string? list, params string?[] texts)
    {
        var words = (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var text = string.Join(" | ", texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Replace('_', ' ')));
        if (text.Length == 0) return null;
        return words.FirstOrDefault(w => w.Any(c => c is >= '\u0600' and <= '\u06FF')
            ? text.Contains(w, StringComparison.Ordinal)
            : Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(w)}(?![\p{{L}}\p{{N}}])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));
    }
}
