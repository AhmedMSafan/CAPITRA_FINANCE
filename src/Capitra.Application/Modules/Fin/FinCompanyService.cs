using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Domain.Modules.Fin;
using Microsoft.EntityFrameworkCore;
using C = Capitra.Application.Modules.Adm.Settings.ModuleSettingCatalog.Codes;

namespace Capitra.Application.Modules.Fin;

public sealed record FinCompanyProfileDto(
    long LegalEntityId, string LegalEntityCode, string NameEn, string? NameAr, string? ShortName, string? CommercialRegisterNo,
    string? TaxRegistrationNo, string? LegalFormCode, string? AddressEn, string? AddressAr, string? PhoneNo, string? EmailAddress,
    string? WebsiteUrl, string? FraLicenceNo, DateOnly? FraLicenceDate, DateOnly? ActivityStartDate, string? LicensedActivities,
    decimal? IssuedCapitalAmount, decimal? PaidCapitalAmount);

public sealed record FinShareholderDto(
    long ShareholderId, string ShareholderName, string HolderTypeCode, decimal SharePct, string? BeneficialOwner, string FraStatusCode,
    string? FraReference, DateOnly? FraDate, string? ScreeningResultCode, string? ScreenedBy, DateTime? ScreenedAt, string? FraNeeded);

public sealed record FinBoardMemberDto(
    long BoardMemberId, string MemberName, string BoardRoleCode, string GenderCode, bool IsIndependent, bool IsExecutive, string? Represents,
    DateOnly? StartDate, DateOnly? EndDate, string? ScreeningResultCode, string? ScreenedBy, DateTime? ScreenedAt);

/// <summary>One check of the Checks tab: its switch, what the company has and whether it passes (null while the switch is off).</summary>
public sealed record FinCompanyCheckDto(string Code, string SwitchCode, string? FigureCode, string Label, string Source, bool IsOn, string Actual, bool? IsMet);

public sealed record FinCompanyLogoDto(string FileName, long FileSizeBytes, DateTime ChangedAt);

public sealed record FinCompanyCandidateDto(long LegalEntityId, string LegalEntityCode, string NameEn);

/// <summary>The page: the profile of the primary legal entity, or the active legal entities to choose from when none is primary.</summary>
public sealed record FinCompanyPageDto(
    FinCompanyProfileDto? Profile, IReadOnlyList<FinShareholderDto> Shareholders, IReadOnlyList<FinBoardMemberDto> Board,
    FinCompanyLogoDto? Logo, IReadOnlyList<FinCompanyCheckDto> Checks, IReadOnlyList<FinCompanyCandidateDto> Candidates);

public sealed record FinCompanyHistoryDto(long HistoryId, string AreaCode, string ActionCode, string Details, string By, DateTime At);

public sealed record FinCompanyProfileSaveDto(
    string? NameEn, string? NameAr, string? ShortName, string? CommercialRegisterNo, string? TaxRegistrationNo, string? LegalFormCode,
    string? AddressEn, string? AddressAr, string? PhoneNo, string? EmailAddress, string? WebsiteUrl, string? FraLicenceNo,
    DateOnly? FraLicenceDate, DateOnly? ActivityStartDate, string? LicensedActivities, decimal? IssuedCapitalAmount, decimal? PaidCapitalAmount);

public sealed record FinShareholderSaveDto(
    string? ShareholderName, string? HolderTypeCode, decimal? SharePct, string? BeneficialOwner, string? FraStatusCode, string? FraReference,
    DateOnly? FraDate, string? ScreeningResultCode);

public sealed record FinBoardMemberSaveDto(
    string? MemberName, string? BoardRoleCode, string? GenderCode, bool IsIndependent, bool IsExecutive, string? Represents, DateOnly? StartDate,
    DateOnly? EndDate, string? ScreeningResultCode);

/// <summary>The company shown on the sign-in page and in the top bar. LogoVersion changes when the logo changes (null: no logo).</summary>
public sealed record FinCompanyBrandDto(string NameEn, string? NameAr, string? ShortName, string? LogoVersion);

public sealed record FinCompanyLogoFile(string FileName, string MimeType, byte[] Content);

/// <summary>
/// Administration > Company profile (Ahmed, 21 Dec 2026, Preview 61): the primary legal entity's profile, licence and capital, its shareholders
/// and board, its logo, and the checks of Law 18/2020 Art 9 and Decree 53/2018. Each check is a FIN module setting (a switch and its figure,
/// with a default). Changes take effect at once (setup needs no approval) and are written to FIN_COMPANY_HISTORY.
/// </summary>
public sealed class FinCompanyService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, IModuleSettings settings)
{
    public const long MaxLogoBytes = 512 * 1024;

    public static readonly string[] LegalForms = ["JSC", "LLC"];
    public static readonly string[] HolderTypes = ["PERSON", "COMPANY", "FIN_INSTITUTION"];
    public static readonly string[] FraStatuses = ["NONE", "NOTIFIED", "APPROVED"];
    public static readonly string[] ScreeningResults = ["CLEAR", "MATCH"];
    public static readonly string[] BoardRoles = ["CHAIR", "VICE_CHAIR", "MANAGING_DIRECTOR", "MEMBER"];

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    // ---------- reading ----------

    public async Task<FinCompanyPageDto> GetAsync(CancellationToken ct)
    {
        var le = await PrimaryAsync(ct);
        if (le is null)
        {
            var candidates = await db.Set<FinLegalEntity>().AsNoTracking().Where(x => x.StatusCode == "ACTIVE").OrderBy(x => x.LegalEntityCode)
                .Select(x => new FinCompanyCandidateDto(x.LegalEntityId, x.LegalEntityCode, x.LegalEntityNameEn)).ToListAsync(ct);
            return new FinCompanyPageDto(null, [], [], null, [], candidates);
        }

        var holders = await db.Set<FinShareholder>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId)
            .OrderBy(x => x.SortOrder).ThenByDescending(x => x.SharePct).ThenBy(x => x.ShareholderId).ToListAsync(ct);
        var board = await db.Set<FinBoardMember>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.BoardMemberId).ToListAsync(ct);
        var logo = await db.Set<FinCompanyLogo>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId)
            .Select(x => new FinCompanyLogoDto(x.FileName, x.FileSizeBytes, x.UpdatedAt ?? x.CreatedAt)).FirstOrDefaultAsync(ct);

        var notice = await settings.DecimalAsync(C.FinOwnerNoticePct, ct);
        var approval = await settings.DecimalAsync(C.FinOwnerApprovalPct, ct);
        return new FinCompanyPageDto(
            ToDto(le),
            [.. holders.Select(h => new FinShareholderDto(h.ShareholderId, h.ShareholderName, h.HolderTypeCode, h.SharePct, h.BeneficialOwner,
                h.FraStatusCode, h.FraReference, h.FraDate, h.ScreeningResultCode, h.ScreenedBy, h.ScreenedAt, FraNeeded(h, notice, approval)))],
            [.. board.Select(b => new FinBoardMemberDto(b.BoardMemberId, b.MemberName, b.BoardRoleCode, b.GenderCode, b.IsIndependent, b.IsExecutive,
                b.Represents, b.StartDate, b.EndDate, b.ScreeningResultCode, b.ScreenedBy, b.ScreenedAt))],
            logo, await ChecksAsync(le, holders, board, ct), []);
    }

    /// <summary>What the FRA still has to be given for a stake: APPROVAL, NOTICE, or null when nothing is missing.</summary>
    public static string? FraNeeded(FinShareholder h, decimal noticePct, decimal approvalPct) =>
        h.SharePct >= approvalPct && h.FraStatusCode != "APPROVED" ? "APPROVAL"
        : h.SharePct >= noticePct && h.FraStatusCode == "NONE" ? "NOTICE"
        : null;

    private async Task<IReadOnlyList<FinCompanyCheckDto>> ChecksAsync(FinLegalEntity le, List<FinShareholder> holders, List<FinBoardMember> board, CancellationToken ct)
    {
        var s = await settings.ValuesAsync(ct);
        bool On(string code) => s[code] == "true";
        decimal Num(string code) => decimal.Parse(s[code], NumberStyles.Number, CultureInfo.InvariantCulture);
        static string Pct(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        var list = new List<FinCompanyCheckDto>();

        var paid = le.PaidCapitalAmount ?? 0;
        list.Add(new("PAID_CAPITAL", C.FinCheckPaidCapital, C.FinMinPaidCapital,
            "Minimum paid capital", "Law 18/2020 Art 9 (at least EGP 10 million); FRA Decision 56/2020 Art 2, amended by Decision 94/2023 (EGP 75 million, in cash)",
            On(C.FinCheckPaidCapital), $"EGP {paid.ToString("#,0", CultureInfo.InvariantCulture)}",
            On(C.FinCheckPaidCapital) ? paid >= Num(C.FinMinPaidCapital) : null));

        var legal = holders.Where(h => h.HolderTypeCode is "COMPANY" or "FIN_INSTITUTION").Sum(h => h.SharePct);
        list.Add(new("LEGAL_PERSONS", C.FinCheckLegalPersons, C.FinMinLegalPersonsPct, "Legal persons' minimum share",
            "Law 18/2020 Art 9", On(C.FinCheckLegalPersons), Pct(legal), On(C.FinCheckLegalPersons) ? legal >= Num(C.FinMinLegalPersonsPct) : null));

        var fin = holders.Where(h => h.HolderTypeCode == "FIN_INSTITUTION").Sum(h => h.SharePct);
        list.Add(new("FIN_INSTITUTIONS", C.FinCheckFinInstitutions, C.FinMinFinInstitutionsPct,
            "Financial institutions' minimum share", "Law 18/2020 Art 9", On(C.FinCheckFinInstitutions), Pct(fin),
            On(C.FinCheckFinInstitutions) ? fin >= Num(C.FinMinFinInstitutionsPct) : null));

        var missing = holders.Count(h => FraNeeded(h, Num(C.FinOwnerNoticePct), Num(C.FinOwnerApprovalPct)) is not null);
        list.Add(new("OWNER_FRA", C.FinCheckOwnerFra, null,
            "FRA notice and approval of stakes", "FRA Board Decision 53/2018, ownership rules (to be confirmed by compliance)",
            On(C.FinCheckOwnerFra), missing == 0 ? "All recorded" : $"{missing} missing", On(C.FinCheckOwnerFra) ? missing == 0 : null));

        var today = DateOnly.FromDateTime(clock.UtcNow);
        var sitting = board.Where(b => b.EndDate is null || b.EndDate >= today).ToList();
        var women = sitting.Count(b => b.GenderCode == "F");
        var womenPct = sitting.Count == 0 ? 0 : Money.Round(women * 100m / sitting.Count, 2);
        list.Add(new("BOARD_WOMEN", C.FinCheckBoardWomen, C.FinMinBoardWomenPct, "Women's minimum share of the board",
            "FRA Board Decision 53/2018 (to be confirmed by compliance)", On(C.FinCheckBoardWomen), $"{Pct(womenPct)} ({women} of {sitting.Count})",
            On(C.FinCheckBoardWomen) ? sitting.Count > 0 && womenPct >= Num(C.FinMinBoardWomenPct) : null));

        var people = holders.Select(h => h.ScreeningResultCode).Concat(sitting.Select(b => b.ScreeningResultCode)).ToList();
        var notScreened = people.Count(r => r is null);
        var matches = people.Count(r => r == "MATCH");
        list.Add(new("SCREENING", C.FinCheckScreening, null, "Screening of owners and board", "AML: owners and board members screened against the sanctions lists",
            On(C.FinCheckScreening),
            matches > 0 ? $"{matches} match" : notScreened > 0 ? $"{notScreened} not screened" : people.Count == 0 ? "No one entered" : "Clear",
            On(C.FinCheckScreening) ? matches == 0 && notScreened == 0 && people.Count > 0 : null));
        return list;
    }

    public async Task<IReadOnlyList<FinCompanyHistoryDto>> HistoryAsync(CancellationToken ct)
    {
        var le = await PrimaryAsync(ct) ?? throw new BusinessRuleException("No legal entity is the primary company yet.");
        return await db.Set<FinCompanyHistory>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId).OrderByDescending(x => x.HistoryId).Take(200)
            .Select(x => new FinCompanyHistoryDto(x.HistoryId, x.AreaCode, x.ActionCode, x.Details, x.CreatedBy, x.CreatedAt)).ToListAsync(ct);
    }

    /// <summary>The sign-in page's and the top bar's company: the primary active legal entity, or null.</summary>
    public async Task<FinCompanyBrandDto?> BrandAsync(CancellationToken ct)
    {
        var le = await PrimaryAsync(ct);
        if (le is null) return null;
        var logo = await db.Set<FinCompanyLogo>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId)
            .Select(x => new { x.LogoId, x.RowVersion }).FirstOrDefaultAsync(ct);
        return new FinCompanyBrandDto(le.LegalEntityNameEn, le.LegalEntityNameAr, le.ShortName,
            logo is null ? null : $"{logo.LogoId}-{logo.RowVersion}");
    }

    public async Task<FinCompanyLogoFile?> LogoAsync(CancellationToken ct)
    {
        var le = await PrimaryAsync(ct);
        if (le is null) return null;
        return await db.Set<FinCompanyLogo>().AsNoTracking().Where(x => x.LegalEntityId == le.LegalEntityId)
            .Select(x => new FinCompanyLogoFile(x.FileName, x.MimeType, x.FileBlob)).FirstOrDefaultAsync(ct);
    }

    // ---------- changing ----------

    /// <summary>Makes an active legal entity the primary company (only when none is primary yet).</summary>
    public async Task MakePrimaryAsync(long legalEntityId, CancellationToken ct)
    {
        if (await PrimaryAsync(ct) is not null) throw new BusinessRuleException("A legal entity is already the primary company.");
        var le = await db.Set<FinLegalEntity>().SingleOrDefaultAsync(x => x.LegalEntityId == legalEntityId && x.StatusCode == "ACTIVE", ct)
            ?? throw new NotFoundException("The legal entity was not found or is not active.");
        le.IsPrimary = true;
        Log(le.LegalEntityId, "PROFILE", "CHANGE", $"{le.LegalEntityNameEn} made the primary company.");
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveProfileAsync(FinCompanyProfileSaveDto d, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var errors = new Dictionary<string, string[]>();
        void Need(string field, string? v, string message) { if (string.IsNullOrWhiteSpace(v)) errors[field] = [message]; }
        Need("nameEn", d.NameEn, "Enter the English name.");
        Need("nameAr", d.NameAr, "Enter the Arabic name.");
        Need("shortName", d.ShortName, "Enter the short name shown in the top bar.");
        if (Blank(d.LegalFormCode) is { } form && !LegalForms.Contains(form.ToUpperInvariant())) errors["legalFormCode"] = ["Choose the legal form."];
        if (d.IssuedCapitalAmount < 0) errors["issuedCapitalAmount"] = ["The capital cannot be negative."];
        if (d.PaidCapitalAmount < 0) errors["paidCapitalAmount"] = ["The capital cannot be negative."];
        if (d.PaidCapitalAmount > d.IssuedCapitalAmount) errors["paidCapitalAmount"] = ["The paid capital cannot be more than the issued capital."];
        if (Blank(d.EmailAddress) is { } mail && !mail.Contains('@', StringComparison.Ordinal)) errors["emailAddress"] = ["Enter a valid email address."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        var changes = new List<string>();
        void Set<T>(string label, T current, T next, Action<T> apply)
        {
            if (EqualityComparer<T>.Default.Equals(current, next)) return;
            changes.Add($"{label}: {Show(current)} → {Show(next)}");
            apply(next);
        }
        Set("Name (English)", le.LegalEntityNameEn, d.NameEn!.Trim(), v => le.LegalEntityNameEn = v);
        Set("Name (Arabic)", le.LegalEntityNameAr, Blank(d.NameAr), v => le.LegalEntityNameAr = v);
        Set("Short name", le.ShortName, Blank(d.ShortName), v => le.ShortName = v);
        Set("Commercial register", le.CommercialRegisterNo, Blank(d.CommercialRegisterNo), v => le.CommercialRegisterNo = v);
        Set("Tax registration", le.TaxRegistrationNo, Blank(d.TaxRegistrationNo), v => le.TaxRegistrationNo = v);
        Set("Legal form", le.LegalFormCode, Blank(d.LegalFormCode)?.ToUpperInvariant(), v => le.LegalFormCode = v);
        Set("Address (English)", le.LegalAddressEn, Blank(d.AddressEn), v => le.LegalAddressEn = v);
        Set("Address (Arabic)", le.LegalAddressAr, Blank(d.AddressAr), v => le.LegalAddressAr = v);
        Set("Phone", le.PhoneNo, Blank(d.PhoneNo), v => le.PhoneNo = v);
        Set("Email", le.EmailAddress, Blank(d.EmailAddress), v => le.EmailAddress = v);
        Set("Website", le.WebsiteUrl, Blank(d.WebsiteUrl), v => le.WebsiteUrl = v);
        Set("FRA licence number", le.RegulatorCode, Blank(d.FraLicenceNo), v => le.RegulatorCode = v);
        Set("Licence date", le.FraLicenceDate, d.FraLicenceDate, v => le.FraLicenceDate = v);
        Set("Activity started", le.ActivityStartDate, d.ActivityStartDate, v => le.ActivityStartDate = v);
        Set("Licensed activities", le.LicensedActivities, Blank(d.LicensedActivities), v => le.LicensedActivities = v);
        Set("Issued capital", le.IssuedCapitalAmount, d.IssuedCapitalAmount, v => le.IssuedCapitalAmount = v);
        Set("Paid capital", le.PaidCapitalAmount, d.PaidCapitalAmount, v => le.PaidCapitalAmount = v);
        if (changes.Count == 0) throw new BusinessRuleException("Nothing changed.");
        Log(le.LegalEntityId, "PROFILE", "CHANGE", string.Join("; ", changes));
        await db.SaveChangesAsync(ct);
    }

    public async Task<long> SaveShareholderAsync(long? id, FinShareholderSaveDto d, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(d.ShareholderName)) errors["shareholderName"] = ["Enter the shareholder's name."];
        var type = Blank(d.HolderTypeCode)?.ToUpperInvariant();
        if (type is null || !HolderTypes.Contains(type)) errors["holderTypeCode"] = ["Choose the type."];
        if (d.SharePct is not { } pct || pct <= 0 || pct > 100) errors["sharePct"] = ["Enter a share above 0 and up to 100%."];
        var fra = Blank(d.FraStatusCode)?.ToUpperInvariant() ?? "NONE";
        if (!FraStatuses.Contains(fra)) errors["fraStatusCode"] = ["Choose the FRA status."];
        var screening = Blank(d.ScreeningResultCode)?.ToUpperInvariant();
        if (screening is not null && !ScreeningResults.Contains(screening)) errors["screeningResultCode"] = ["Choose the screening result."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        var others = await db.Set<FinShareholder>().Where(x => x.LegalEntityId == le.LegalEntityId && x.ShareholderId != (id ?? 0)).SumAsync(x => x.SharePct, ct);
        if (others + d.SharePct!.Value > 100)
            throw BusinessValidationException.For("sharePct", $"The shares would add up to {(others + d.SharePct.Value).ToString("0.##", CultureInfo.InvariantCulture)}%, more than 100%.");

        FinShareholder h;
        if (id is { } existing)
            h = await db.Set<FinShareholder>().SingleOrDefaultAsync(x => x.ShareholderId == existing && x.LegalEntityId == le.LegalEntityId, ct)
                ?? throw new NotFoundException("The shareholder was not found.");
        else
        {
            h = new FinShareholder { LegalEntityId = le.LegalEntityId };
            db.Set<FinShareholder>().Add(h);
        }
        if (h.ScreeningResultCode != screening)
        {
            h.ScreenedBy = screening is null ? null : User;
            h.ScreenedAt = screening is null ? null : clock.UtcNow;
        }
        h.ShareholderName = d.ShareholderName!.Trim();
        h.HolderTypeCode = type!;
        h.SharePct = Money.Round(d.SharePct.Value, 6);
        h.BeneficialOwner = Blank(d.BeneficialOwner);
        h.FraStatusCode = fra;
        h.FraReference = fra == "NONE" ? null : Blank(d.FraReference);
        h.FraDate = fra == "NONE" ? null : d.FraDate;
        h.ScreeningResultCode = screening;
        Log(le.LegalEntityId, "SHAREHOLDER", id is null ? "ADD" : "CHANGE",
            $"{h.ShareholderName}: {h.HolderTypeCode}, {h.SharePct.ToString("0.##", CultureInfo.InvariantCulture)}%, FRA {h.FraStatusCode}, screening {h.ScreeningResultCode ?? "not done"}.");
        await db.SaveChangesAsync(ct);
        return h.ShareholderId;
    }

    public async Task RemoveShareholderAsync(long id, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var h = await db.Set<FinShareholder>().SingleOrDefaultAsync(x => x.ShareholderId == id && x.LegalEntityId == le.LegalEntityId, ct)
            ?? throw new NotFoundException("The shareholder was not found.");
        db.Set<FinShareholder>().Remove(h);
        Log(le.LegalEntityId, "SHAREHOLDER", "REMOVE", $"{h.ShareholderName} ({h.SharePct.ToString("0.##", CultureInfo.InvariantCulture)}%) removed.");
        await db.SaveChangesAsync(ct);
    }

    public async Task<long> SaveBoardMemberAsync(long? id, FinBoardMemberSaveDto d, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(d.MemberName)) errors["memberName"] = ["Enter the member's name."];
        var role = Blank(d.BoardRoleCode)?.ToUpperInvariant();
        if (role is null || !BoardRoles.Contains(role)) errors["boardRoleCode"] = ["Choose the role."];
        var gender = Blank(d.GenderCode)?.ToUpperInvariant();
        if (gender is not ("F" or "M")) errors["genderCode"] = ["Choose female or male."];
        if (d.StartDate is { } from && d.EndDate is { } to && to < from) errors["endDate"] = ["The end date cannot be before the start date."];
        var screening = Blank(d.ScreeningResultCode)?.ToUpperInvariant();
        if (screening is not null && !ScreeningResults.Contains(screening)) errors["screeningResultCode"] = ["Choose the screening result."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        FinBoardMember b;
        if (id is { } existing)
            b = await db.Set<FinBoardMember>().SingleOrDefaultAsync(x => x.BoardMemberId == existing && x.LegalEntityId == le.LegalEntityId, ct)
                ?? throw new NotFoundException("The board member was not found.");
        else
        {
            b = new FinBoardMember { LegalEntityId = le.LegalEntityId };
            db.Set<FinBoardMember>().Add(b);
        }
        if (b.ScreeningResultCode != screening)
        {
            b.ScreenedBy = screening is null ? null : User;
            b.ScreenedAt = screening is null ? null : clock.UtcNow;
        }
        b.MemberName = d.MemberName!.Trim();
        b.BoardRoleCode = role!;
        b.GenderCode = gender!;
        b.IsIndependent = d.IsIndependent;
        b.IsExecutive = d.IsExecutive;
        b.Represents = Blank(d.Represents);
        b.StartDate = d.StartDate;
        b.EndDate = d.EndDate;
        b.ScreeningResultCode = screening;
        Log(le.LegalEntityId, "BOARD", id is null ? "ADD" : "CHANGE", $"{b.MemberName}: {b.BoardRoleCode}, screening {b.ScreeningResultCode ?? "not done"}.");
        await db.SaveChangesAsync(ct);
        return b.BoardMemberId;
    }

    public async Task RemoveBoardMemberAsync(long id, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var b = await db.Set<FinBoardMember>().SingleOrDefaultAsync(x => x.BoardMemberId == id && x.LegalEntityId == le.LegalEntityId, ct)
            ?? throw new NotFoundException("The board member was not found.");
        db.Set<FinBoardMember>().Remove(b);
        Log(le.LegalEntityId, "BOARD", "REMOVE", $"{b.MemberName} removed.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Saves the logo: PNG, JPEG or WebP (checked on the file's first bytes), at most 512 KB. It replaces the one before.</summary>
    public async Task SaveLogoAsync(string fileName, byte[] content, CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        if (content.Length == 0 || content.Length > MaxLogoBytes) throw BusinessValidationException.For("file", "The logo is empty or larger than 512 KB.");
        var mime = ImageType(content) ?? throw BusinessValidationException.For("file", "The logo must be a PNG, JPEG or WebP picture.");
        var logo = await db.Set<FinCompanyLogo>().SingleOrDefaultAsync(x => x.LegalEntityId == le.LegalEntityId, ct);
        if (logo is null)
        {
            logo = new FinCompanyLogo { LegalEntityId = le.LegalEntityId };
            db.Set<FinCompanyLogo>().Add(logo);
        }
        logo.FileName = Path.GetFileName(fileName) is { Length: > 0 } n ? n[..Math.Min(n.Length, 200)] : "logo";
        logo.MimeType = mime;
        logo.FileSizeBytes = content.Length;
        logo.FileBlob = content;
        Log(le.LegalEntityId, "LOGO", "CHANGE", $"Logo {logo.FileName} uploaded.");
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveLogoAsync(CancellationToken ct)
    {
        var le = await TrackedPrimaryAsync(ct);
        var logo = await db.Set<FinCompanyLogo>().SingleOrDefaultAsync(x => x.LegalEntityId == le.LegalEntityId, ct)
            ?? throw new NotFoundException("There is no logo.");
        db.Set<FinCompanyLogo>().Remove(logo);
        Log(le.LegalEntityId, "LOGO", "REMOVE", "Logo removed.");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The picture type from the file's first bytes; null when it is not a PNG, JPEG or WebP.</summary>
    public static string? ImageType(byte[] b) =>
        b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 ? "image/png"
        : b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF ? "image/jpeg"
        : b.Length >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50 ? "image/webp"
        : null;

    // ---------- helpers ----------

    private Task<FinLegalEntity?> PrimaryAsync(CancellationToken ct) =>
        db.Set<FinLegalEntity>().AsNoTracking().Where(x => x.IsPrimary && x.StatusCode == "ACTIVE").OrderBy(x => x.LegalEntityId).FirstOrDefaultAsync(ct);

    private async Task<FinLegalEntity> TrackedPrimaryAsync(CancellationToken ct) =>
        await db.Set<FinLegalEntity>().Where(x => x.IsPrimary && x.StatusCode == "ACTIVE").OrderBy(x => x.LegalEntityId).FirstOrDefaultAsync(ct)
        ?? throw new BusinessRuleException("No legal entity is the primary company yet.");

    private void Log(long legalEntityId, string area, string action, string details) =>
        db.Set<FinCompanyHistory>().Add(new FinCompanyHistory
        {
            LegalEntityId = legalEntityId, AreaCode = area, ActionCode = action, Details = details.Length > 2000 ? details[..2000] : details,
        });

    private static FinCompanyProfileDto ToDto(FinLegalEntity x) => new(
        x.LegalEntityId, x.LegalEntityCode, x.LegalEntityNameEn, x.LegalEntityNameAr, x.ShortName, x.CommercialRegisterNo, x.TaxRegistrationNo,
        x.LegalFormCode, x.LegalAddressEn, x.LegalAddressAr, x.PhoneNo, x.EmailAddress, x.WebsiteUrl, x.RegulatorCode, x.FraLicenceDate,
        x.ActivityStartDate, x.LicensedActivities, x.IssuedCapitalAmount, x.PaidCapitalAmount);

    private static string Show<T>(T v) => v switch
    {
        null => "empty",
        decimal m => m.ToString("#,0.##", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "empty",
    };

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
