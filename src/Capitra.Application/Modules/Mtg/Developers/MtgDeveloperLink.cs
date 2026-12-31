using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>
/// Real estate developers come from CRM (Ahmed, 31 Dec 2026): when a CRM customer's Real Estate Developer role becomes active its developer is
/// made (or made active again) with the customer's details; a change of the customer in CRM is copied to it; a suspended role makes it inactive.
/// The limit, projects, portfolios and signatories stay in Mortgage.
/// </summary>
public static class MtgDeveloperLink
{
    public const string Role = "REAL_ESTATE_DEVELOPER";

    /// <summary>The role became active, or was suspended: the developer follows. The caller saves.</summary>
    public static async Task RoleChangedAsync(ICapitraDbContext db, CrmClient client, bool active, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().SingleOrDefaultAsync(x => x.ClientId == client.ClientId, ct);
        if (d is null)
        {
            if (!active) return;
            d = new MtgDeveloper { ClientId = client.ClientId, DeveloperCode = client.ClientNumber };
            db.Set<MtgDeveloper>().Add(d);
        }
        Copy(client, d);
        d.IsActive = active;
    }

    /// <summary>The customer was changed in CRM: its developer, if it has one, takes the new details. The caller saves.</summary>
    public static async Task ClientChangedAsync(ICapitraDbContext db, CrmClient client, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().SingleOrDefaultAsync(x => x.ClientId == client.ClientId, ct);
        if (d is not null) Copy(client, d);
    }

    private static void Copy(CrmClient c, MtgDeveloper d)
    {
        d.LegalNameAr = Cut(c.ClientNameAr, 300) ?? c.ClientName;
        d.LegalNameEn = Cut(c.ClientName, 300);
        d.CommercialRegNo = Cut(c.RegistrationNumber, 100);
        d.TaxRegNo = Cut(c.TaxNumber, 100);
        d.IncorporationDate = c.DateOfIncorporationDate;
        d.AddressText = Cut(c.AddressLine, 1000);
        d.PhoneNo = Cut(c.PhoneNumber, 100);
        d.EmailAddress = Cut(c.Email, 320);
    }

    private static string? Cut(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length > max ? s.Trim()[..max] : s.Trim();
}
