using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

/// <summary>
/// CRM_CLIENTS, as the CRM home lists them, with the client's latest transaction: the newest of its factoring applications
/// (FCT_OFFERS), agreements and disbursement requests by creation time (Ahmed, 31 Oct 2026); null when it has none.
/// </summary>
/// <summary>A customer the user opened in Customer 360 ("Recently opened").</summary>
public sealed record CrmRecentClientDto(long ClientId, string ClientNumber, string ClientName, DateTime OpenedAt);

public sealed record CrmClientListDto(
    long ClientId, string ClientNumber, string ClientName, string ClientType, string? PhoneNumber, string? Email, bool IsActive,
    DateTime? LastActivityAt, string? LastActivityType, string? LastActivityRef);

/// <summary>
/// The fields of the client dialog (Basic Information, Contact Information, Classification). A new customer gets the CLIENT role
/// (CRM_CLIENT_ROLES, ONBOARDING); its other roles are added in Customer 360.
/// </summary>
public sealed record CrmClientFormDto(
    long? ClientId, string ClientNumber, string ClientName, string ClientNameAr, string? ShortName, string ClientType, string? ClientRoleCode,
    string LegalStructure, string? RegistrationNumber, string? TaxNumber, string? Email, string? PhoneNumber, string? MobileNumber,
    string? Website, long CountryId, long BaseCurrencyId, long StatusId, bool IsActive, bool IsSupplier, bool IsRelatedParty, string? NationalId = null,
    string? Nationality = null, DateOnly? IdExpiryDate = null, string? Gender = null, string? Religion = null, string? MaritalStatus = null,
    string? Occupation = null, string? AddressLine = null, string? Governorate = null, string? VatNumber = null, string? BusinessActivity = null,
    DateOnly? EstablishedDate = null, decimal? MonthlyIncomeAmount = null, decimal? OtherLendersInstalmentsAmount = null, DateOnly? IncomeVerifiedDate = null);

public sealed record CrmOptionDto(string Value, string Label);

/// <summary>The dialog's lists: countries and currencies (CRM_LKP_*) and the client roles.</summary>
public sealed record CrmClientOptionsDto(IReadOnlyList<CrmOptionDto> Countries, IReadOnlyList<CrmOptionDto> Currencies, IReadOnlyList<CrmOptionDto> ClientRoles);

/// <summary>
/// The CRM clients, from FINOVA_FINANCEING ClientsController / ClientService and its LOVs: list, read, create and update
/// CRM_CLIENTS. Only the dialog's fields are written; the other columns keep their values.
/// </summary>
public sealed class CrmClientService(ICapitraDbContext db, ICurrentUser currentUser)
{
    /// <summary>How many customers "Recently opened" keeps per user.</summary>
    public const int RecentCount = 8;

    /// <summary>The client roles FINOVA's code knows (no roles table in the database): the developer and investor lists use them.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> ClientRoles =
    [
        new("REAL_ESTATE_DEVELOPER", "Real Estate Developer"),
        new("INVESTOR", "Investor"),
    ];

    public async Task<IReadOnlyList<CrmClientListDto>> ListAsync(CancellationToken cancellationToken)
    {
        var clients = await db.Set<CrmClient>().AsNoTracking().OrderBy(x => x.ClientId).ToListAsync(cancellationToken);
        var latest = await LatestActivityAsync(cancellationToken);
        return [.. clients.Select(x =>
        {
            var a = latest.GetValueOrDefault(x.ClientId);
            return new CrmClientListDto(x.ClientId, x.ClientNumber, x.ClientName, x.ClientType, x.PhoneNumber, x.Email, x.IsActive,
                a?.At, a?.Type, a?.Ref);
        })];
    }

    private sealed record Activity(long ClientId, string Type, string Ref, DateTime At);

    /// <summary>Per client, its newest application, agreement or disbursement request.</summary>
    private async Task<Dictionary<long, Activity>> LatestActivityAsync(CancellationToken cancellationToken)
    {
        var offers = await db.Set<FctOffer>().AsNoTracking()
            .Select(x => new Activity(x.ClientId, "Application", x.OfferRef, x.CreatedAt)).ToListAsync(cancellationToken);
        var agreements = await db.Set<FctAgreement>().AsNoTracking()
            .Select(x => new Activity(x.ClientId, "Agreement", x.AgreementNumber, x.CreatedAt)).ToListAsync(cancellationToken);
        var disbursements = await db.Set<FctDisbursement>().AsNoTracking()
            .Select(x => new Activity(x.ClientId, "Disbursement", x.DisbursementNumber, x.CreatedAt)).ToListAsync(cancellationToken);
        // Consumer Finance supplier applications count too (Ahmed, 25 Nov 2026)
        var suppliers = await db.Set<CrmCfSupplierApplication>().AsNoTracking()
            .Select(x => new Activity(x.ClientId, "Supplier application", x.ApplicationRef, x.CreatedAt)).ToListAsync(cancellationToken);
        return offers.Concat(agreements).Concat(disbursements).Concat(suppliers)
            .GroupBy(x => x.ClientId)
            .ToDictionary(g => g.Key, g => g.MaxBy(x => x.At)!);
    }

    /// <summary>The customers the signed-in user opened last in Customer 360, newest first ("Recently opened").</summary>
    public async Task<IReadOnlyList<CrmRecentClientDto>> RecentAsync(CancellationToken cancellationToken)
    {
        var user = currentUser.UserName ?? "";
        return await (
            from r in db.Set<CrmRecentClient>().AsNoTracking()
            join c in db.Set<CrmClient>().AsNoTracking() on r.ClientId equals c.ClientId
            where r.UserName == user
            orderby r.OpenedAt descending
            select new CrmRecentClientDto(c.ClientId, c.ClientNumber, c.ClientName, r.OpenedAt))
            .Take(RecentCount).ToListAsync(cancellationToken);
    }

    /// <summary>Notes that the signed-in user opened the customer in Customer 360; only the newest few are kept per user.</summary>
    public async Task OpenedAsync(long clientId, CancellationToken cancellationToken)
    {
        var user = currentUser.UserName;
        if (string.IsNullOrEmpty(user) || !await db.Set<CrmClient>().AnyAsync(x => x.ClientId == clientId, cancellationToken)) return;
        var mine = await db.Set<CrmRecentClient>().Where(x => x.UserName == user).OrderByDescending(x => x.OpenedAt).ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var row = mine.FirstOrDefault(x => x.ClientId == clientId);
        if (row is null)
        {
            row = new CrmRecentClient { UserName = user, ClientId = clientId, OpenedAt = now };
            db.Set<CrmRecentClient>().Add(row);
            mine.Insert(0, row);
        }
        else row.OpenedAt = now;
        foreach (var old in mine.Where(x => x != row).Skip(RecentCount - 1)) db.Set<CrmRecentClient>().Remove(old);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CrmClientFormDto> GetAsync(long clientId, CancellationToken cancellationToken) =>
        await db.Set<CrmClient>().AsNoTracking()
            .Where(x => x.ClientId == clientId)
            .Select(x => new CrmClientFormDto(x.ClientId, x.ClientNumber, x.ClientName, x.ClientNameAr, x.ShortName, x.ClientType, x.ClientRoleCode,
                x.LegalStructure, x.RegistrationNumber, x.TaxNumber, x.Email, x.PhoneNumber, x.MobileNumber, x.Website,
                x.CountryId, x.BaseCurrencyId, x.StatusId, x.IsActive, x.IsSupplier, x.IsRelatedParty, x.NationalId,
                x.Nationality, x.IdExpiryDate, x.Gender, x.Religion, x.MaritalStatus, x.Occupation, x.AddressLine, x.Governorate, x.VatNumber,
                x.BusinessActivity, x.DateOfIncorporationDate, x.MonthlyIncomeAmount, x.OtherLendersInstalmentsAmount, x.IncomeVerifiedDate))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException($"Client with ID {clientId} was not found.");

    // FINOVA LovService: countries by name, currencies by code
    public async Task<CrmClientOptionsDto> OptionsAsync(CancellationToken cancellationToken)
    {
        var countries = await db.Set<CrmLkpCountry>().AsNoTracking().OrderBy(x => x.CountryName)
            .Select(x => new CrmOptionDto(x.CountryId.ToString(), x.CountryName)).ToListAsync(cancellationToken);
        var currencies = await db.Set<CrmLkpCurrency>().AsNoTracking().OrderBy(x => x.CurrencyCode)
            .Select(x => new CrmOptionDto(x.CurrencyId.ToString(), x.CurrencyCode)).ToListAsync(cancellationToken);
        return new CrmClientOptionsDto(countries, currencies, ClientRoles);
    }

    public async Task<CrmClientFormDto> CreateAsync(CrmClientFormDto dto, CancellationToken cancellationToken)
    {
        var number = dto.ClientNumber?.Trim() ?? string.Empty;
        await ValidateAsync(dto, requireNumber: true, cancellationToken);
        if (await db.Set<CrmClient>().AnyAsync(x => x.ClientNumber == number, cancellationToken))
            throw BusinessValidationException.For("clientNumber", $"Client Number {number} already exists.");

        // FINOVA's defaults: active, not blacklisted, not a related party, not a supplier unless chosen
        var client = new CrmClient { ClientNumber = number };
        Apply(client, dto);
        client.StatusId = await StatusIdAsync(dto.IsActive, null, cancellationToken);
        db.Set<CrmClient>().Add(client);
        await db.SaveChangesAsync(cancellationToken);
        // an individual starts as a Client, its only role; a company starts with no role (Ahmed, 31 Dec 2026): its roles (factoring client,
        // supplier, debtor, real estate developer) are added in Customer 360
        if (IsIndividual(dto))
        {
            db.Set<CrmClientRole>().Add(new CrmClientRole { ClientId = client.ClientId, RoleCode = "CLIENT", StatusCode = CrmClientRole.Onboarding });
            await db.SaveChangesAsync(cancellationToken);
        }
        return await GetAsync(client.ClientId, cancellationToken);
    }

    public async Task<CrmClientFormDto> UpdateAsync(long clientId, CrmClientFormDto dto, CancellationToken cancellationToken)
    {
        var client = await db.Set<CrmClient>().SingleOrDefaultAsync(x => x.ClientId == clientId, cancellationToken)
            ?? throw new NotFoundException($"Client with ID {clientId} was not found.");
        await ValidateAsync(dto, requireNumber: false, cancellationToken);

        // the client number cannot be changed once the client exists (disabled in FINOVA's edit dialog)
        Apply(client, dto);
        client.StatusId = await StatusIdAsync(dto.IsActive, client.StatusId, cancellationToken);
        // its real estate developer, if it has one, takes the new details (31 Dec 2026)
        await Mtg.Developers.MtgDeveloperLink.ClientChangedAsync(db, client, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(clientId, cancellationToken);
    }

    /// <summary>
    /// The customer's status (31 Dec 2026): no longer typed on the form; the CLIENT status ACTIVE or INACTIVE of the CRM status list, by the
    /// Active switch. A customer being changed keeps its status when the list has neither.
    /// </summary>
    private async Task<long> StatusIdAsync(bool active, long? current, CancellationToken cancellationToken)
    {
        var codes = active ? new[] { "ACTIVE" } : ["INACTIVE", "ACTIVE"];
        foreach (var code in codes)
        {
            var id = await db.Set<CrmLkpStatusCode>().Where(x => x.ModuleCode == "CLIENT" && x.StatusCode == code).MinAsync(x => (long?)x.StatusId, cancellationToken);
            if (id is not null) return id.Value;
        }
        return current ?? throw new BusinessRuleException("The CRM status list has no CLIENT status ACTIVE: add it before adding customers.");
    }

    private static void Apply(CrmClient client, CrmClientFormDto dto)
    {
        client.ClientName = dto.ClientName.Trim();
        client.ClientNameAr = dto.ClientNameAr.Trim();
        client.ShortName = Blank(dto.ShortName);
        client.ClientType = dto.ClientType.Trim();
        // FINOVA stores the role code in upper case
        client.ClientRoleCode = Blank(dto.ClientRoleCode)?.ToUpperInvariant();
        client.AddressLine = Cut(Blank(dto.AddressLine), 300);
        client.Governorate = Cut(Blank(dto.Governorate), 100);
        if (IsIndividual(dto))
        {
            // an individual (9 Dec 2026): no company fields; the legal structure is INDIVIDUAL
            client.LegalStructure = Individual;
            client.RegistrationNumber = null;
            client.TaxNumber = null;
            client.VatNumber = null;
            client.BusinessActivity = null;
            client.DateOfIncorporationDate = null;
            client.Website = null;
            client.NationalId = Blank(dto.NationalId);
            client.Nationality = Cut(Blank(dto.Nationality), 100);
            client.IdExpiryDate = dto.IdExpiryDate;
            client.Gender = Blank(dto.Gender)?.ToUpperInvariant();
            client.Religion = Blank(dto.Religion)?.ToUpperInvariant();
            client.MaritalStatus = Blank(dto.MaritalStatus)?.ToUpperInvariant();
            client.Occupation = Cut(Blank(dto.Occupation), 150);
            // FRA income check (16 Dec 2026): what New Finance starts from; an income needs the day it was verified
            if (dto.MonthlyIncomeAmount < 0 || dto.OtherLendersInstalmentsAmount < 0)
                throw new BusinessRuleException("The income and the other lenders' instalments cannot be negative.");
            if (dto.MonthlyIncomeAmount is not null && dto.IncomeVerifiedDate is null)
                throw new BusinessRuleException("Enter the day the income was verified.");
            client.MonthlyIncomeAmount = dto.MonthlyIncomeAmount;
            client.OtherLendersInstalmentsAmount = dto.OtherLendersInstalmentsAmount;
            client.IncomeVerifiedDate = dto.IncomeVerifiedDate;
        }
        else
        {
            client.LegalStructure = dto.LegalStructure.Trim();
            client.RegistrationNumber = Blank(dto.RegistrationNumber);
            client.TaxNumber = Blank(dto.TaxNumber);
            client.VatNumber = Cut(Blank(dto.VatNumber), 50);
            client.BusinessActivity = Cut(Blank(dto.BusinessActivity), 200);
            client.DateOfIncorporationDate = dto.EstablishedDate;
            client.NationalId = null;
            client.Nationality = null;
            client.IdExpiryDate = null;
            client.Gender = null;
            client.Religion = null;
            client.MaritalStatus = null;
            client.Occupation = null;
            client.MonthlyIncomeAmount = null;
            client.OtherLendersInstalmentsAmount = null;
            client.IncomeVerifiedDate = null;
        }
        client.Email = Blank(dto.Email);
        client.PhoneNumber = Blank(dto.PhoneNumber);
        client.MobileNumber = Blank(dto.MobileNumber);
        if (!IsIndividual(dto)) client.Website = Blank(dto.Website);
        client.CountryId = dto.CountryId;
        client.BaseCurrencyId = dto.BaseCurrencyId;
        client.IsActive = dto.IsActive;
        client.IsSupplier = dto.IsSupplier;
        client.IsRelatedParty = dto.IsRelatedParty;
    }

    // FINOVA's required fields, plus the lists the columns reference (FINOVA left those to the database)
    private async Task ValidateAsync(CrmClientFormDto dto, bool requireNumber, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (requireNumber && string.IsNullOrWhiteSpace(dto.ClientNumber)) errors["clientNumber"] = ["Client Number is required."];
        if (string.IsNullOrWhiteSpace(dto.ClientName)) errors["clientName"] = ["Client Name is required."];
        if (string.IsNullOrWhiteSpace(dto.ClientNameAr)) errors["clientNameAr"] = ["Arabic Client Name is required."];
        if (string.IsNullOrWhiteSpace(dto.ClientType)) errors["clientType"] = ["Client Type is required."];
        if (IsIndividual(dto))
        {
            // an individual (9 Dec 2026): national ID and mobile; gender, religion and marital status from their lists
            if (string.IsNullOrWhiteSpace(dto.NationalId)) errors["nationalId"] = ["National ID is required."];
            if (string.IsNullOrWhiteSpace(dto.MobileNumber)) errors["mobileNumber"] = ["Mobile is required."];
            if (Blank(dto.Gender) is { } g && !Genders.Contains(g.ToUpperInvariant())) errors["gender"] = ["Choose the gender."];
            if (Blank(dto.Religion) is { } r && !Religions.Contains(r.ToUpperInvariant())) errors["religion"] = ["Choose the religion."];
            if (Blank(dto.MaritalStatus) is { } m && !MaritalStatuses.Contains(m.ToUpperInvariant())) errors["maritalStatus"] = ["Choose the marital status."];
        }
        else
        {
            if (string.IsNullOrWhiteSpace(dto.LegalStructure)) errors["legalStructure"] = ["Legal Structure is required."];
            // a company needs its commercial register and tax card; a government body may have neither
            if (!IsGovernment(dto) && string.IsNullOrWhiteSpace(dto.RegistrationNumber)) errors["registrationNumber"] = ["Commercial register no. is required."];
            if (!IsGovernment(dto) && string.IsNullOrWhiteSpace(dto.TaxNumber)) errors["taxNumber"] = ["Tax card no. is required."];
        }
        if (!await db.Set<CrmLkpCountry>().AnyAsync(x => x.CountryId == dto.CountryId, cancellationToken)) errors["countryId"] = ["Country is required."];
        if (!await db.Set<CrmLkpCurrency>().AnyAsync(x => x.CurrencyId == dto.BaseCurrencyId, cancellationToken)) errors["baseCurrencyId"] = ["Base Currency is required."];
        // the upload files find a customer by its tax number, so it is unique within a country
        var tax = Blank(dto.TaxNumber);
        if (tax is not null && await db.Set<CrmClient>().AnyAsync(x => x.TaxNumber == tax && x.CountryId == dto.CountryId
                && x.ClientId != (dto.ClientId ?? 0), cancellationToken))
            errors["taxNumber"] = [$"Another customer in this country already has tax number {tax}."];
        // an individual's national ID (9 Dec 2026): 14 digits, unique; Consumer finance reads the age from it
        var nid = Blank(dto.NationalId);
        if (nid is not null)
        {
            if (nid.Length != 14 || !nid.All(char.IsAsciiDigit)) errors["nationalId"] = ["The national ID is 14 digits."];
            else if (await db.Set<CrmClient>().AnyAsync(x => x.NationalId == nid && x.ClientId != (dto.ClientId ?? 0), cancellationToken))
                errors["nationalId"] = [$"Another customer already has national ID {nid}."];
        }
        var role = Blank(dto.ClientRoleCode)?.ToUpperInvariant();
        if (role is not null && ClientRoles.All(x => x.Value != role)) errors["clientRoleCode"] = [$"Client Role {role} does not exist."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Cut(string? value, int max) => value is { Length: var n } && n > max ? value[..max] : value;

    public const string Individual = "INDIVIDUAL";
    public static readonly string[] Genders = ["MALE", "FEMALE"];
    public static readonly string[] Religions = ["MUSLIM", "CHRISTIAN", "OTHER"];
    public static readonly string[] MaritalStatuses = ["SINGLE", "MARRIED", "DIVORCED", "WIDOWED"];

    private static bool IsGovernment(CrmClientFormDto dto) => string.Equals(dto.ClientType?.Trim(), "GOVERNMENT", StringComparison.OrdinalIgnoreCase);

    private static bool IsIndividual(CrmClientFormDto dto) => string.Equals(dto.ClientType?.Trim(), Individual, StringComparison.OrdinalIgnoreCase);
}
