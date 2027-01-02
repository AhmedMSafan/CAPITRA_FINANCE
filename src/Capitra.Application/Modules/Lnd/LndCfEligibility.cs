using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using C = Capitra.Application.Modules.Adm.Settings.ModuleSettingCatalog.Codes;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// Eligibility before a consumer finance is entered (Ahmed, 9 Dec 2026; APH Consumer Finance RFP 4.B.5): an active customer, of an
/// age within the limits (from the Egyptian national ID) for the whole term, with no overdue finance with us. Each reason is told.
/// </summary>
public static class LndCfEligibility
{
    /// <summary>
    /// The birth date in an Egyptian national ID: 14 digits, the first the century (2 = 1900s, 3 = 2000s), then YYMMDD.
    /// Null when the ID is missing or not of that form.
    /// </summary>
    public static DateOnly? BirthDate(string? nationalId)
    {
        var id = (nationalId ?? "").Trim();
        if (id.Length != 14 || !id.All(char.IsAsciiDigit)) return null;
        var century = id[0] switch { '2' => 1900, '3' => 2000, _ => 0 };
        if (century == 0) return null;
        var y = century + int.Parse(id.AsSpan(1, 2), CultureInfo.InvariantCulture);
        var m = int.Parse(id.AsSpan(3, 2), CultureInfo.InvariantCulture);
        var d = int.Parse(id.AsSpan(5, 2), CultureInfo.InvariantCulture);
        return m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : null;
    }

    /// <summary>Full years between a birth date and a day.</summary>
    public static int Age(DateOnly birth, DateOnly day) => day.Year - birth.Year - (day < birth.AddYears(day.Year - birth.Year) ? 1 : 0);

    /// <summary>Why the customer cannot take this finance; empty when they can.</summary>
    public static List<string> Check(bool clientActive, string? nationalId, DateOnly today, DateOnly maturity, int minAge, int maxAgeAtEnd,
        bool blockOverdue, IReadOnlyList<(string LoanNumber, int DaysLate)> overdue)
    {
        var p = new List<string>();
        if (!clientActive) p.Add("The customer is not active.");
        if (BirthDate(nationalId) is not { } birth)
            p.Add("The customer has no valid national ID, so the age cannot be checked. Edit the customer and enter the 14-digit National ID.");
        else
        {
            if (Age(birth, today) < minAge) p.Add($"The customer is {Age(birth, today)}; the minimum age is {minAge}.");
            if (Age(birth, maturity) > maxAgeAtEnd)
                p.Add($"The customer would be {Age(birth, maturity)} at the last instalment ({maturity:dd MMM yyyy}); the maximum is {maxAgeAtEnd}.");
        }
        if (blockOverdue && overdue.Count > 0)
            p.Add($"The customer has an overdue finance with us: {string.Join(", ", overdue.Select(x => $"{x.LoanNumber} ({x.DaysLate} days late)"))}.");
        return p;
    }
}

/// <summary>Reads what the eligibility check needs and refuses a finance the customer cannot take.</summary>
public sealed class LndCfEligibilityCheck(ICapitraDbContext db, IModuleSettings settings)
{
    public async Task CheckAsync(long clientId, DateOnly today, DateOnly maturity, CancellationToken ct)
    {
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == clientId)
            .Select(x => new { x.IsActive, x.NationalId }).FirstOrDefaultAsync(ct)
            ?? throw BusinessValidationException.For("clientId", "The customer was not found.");
        var overdue = (await db.Set<LndLoan>().AsNoTracking()
                .Where(x => x.ClientId == clientId && x.StatusCode == LndLoanService.Statuses.Active && x.DaysLate > 0)
                .Select(x => new { x.LoanNumber, x.DaysLate }).ToListAsync(ct))
            .Select(x => (x.LoanNumber, x.DaysLate)).ToList();
        var p = LndCfEligibility.Check(client.IsActive, client.NationalId, today, maturity,
            await settings.IntAsync(C.LndCfMinAge, ct), await settings.IntAsync(C.LndCfMaxAgeAtEnd, ct), await settings.BoolAsync(C.LndCfBlockOverdue, ct), overdue);
        if (p.Count > 0) throw BusinessValidationException.For("clientId", "The customer cannot take this finance: " + string.Join(" ", p));
    }
}
