using System.Globalization;
using Capitra.Application.Modules.Apex;

namespace Capitra.Application.Modules.Mtg.Pages.Custom;

/// <summary>The small formatting functions the App 105 page regions declare (num, nice, txt, pct).</summary>
internal static class MtgHtml
{
    /// <summary>num(p) / to_char(p,'TM9').</summary>
    public static string Num(decimal? n)
    {
        // Oracle writes no zero before the point: .5, -.25
        var s = (n ?? 0).ToString("0.############", CultureInfo.InvariantCulture);
        return s.StartsWith("0.", StringComparison.Ordinal) ? s[1..] : s.StartsWith("-0.", StringComparison.Ordinal) ? "-" + s[2..] : s;
    }

    /// <summary>round(n[, d]) as Oracle rounds: half away from zero.</summary>
    public static decimal Round(decimal n, int d = 0) => Math.Round(n, d, MidpointRounding.AwayFromZero);

    /// <summary>nice(p): initcap of the code with spaces, AML kept.</summary>
    public static string Nice(string? p) =>
        p is null ? string.Empty
        : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(p.ToLowerInvariant().Replace('_', ' ')).Replace("Aml", "AML", StringComparison.Ordinal);

    /// <summary>txt(p): the escaped text, &amp;ndash; when null.</summary>
    public static string Txt(string? p) => string.IsNullOrEmpty(p) ? "&ndash;" : ApexHtml.E(p);

    /// <summary>pct(p): FM999G990D00%, &amp;ndash; when null.</summary>
    public static string Pct(decimal? p) => p is null ? "&ndash;" : ApexHtml.ToChar(p, "FM999G990D00") + "%";

    /// <summary>A date column as load_row printed it: DD Mon YYYY.</summary>
    public static string? Day(IReadOnlyDictionary<string, object?> row, string column) =>
        row.Date(column)?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
}
