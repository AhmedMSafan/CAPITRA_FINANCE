using System.Security.Cryptography;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

/// <summary>A consent type as Consent types lists it.</summary>
public sealed record CrmConsentTypeDto(long ConsentTypeId, string ConsentCode, string NameEn, string NameAr, string WordingEn, string WordingAr,
    int VersionNo, DateOnly EffectiveDate, bool IsRequiredForFinance, bool IsActive, int SortOrder, int CustomersOnOldVersion, int RowVersion);

/// <summary>A consent type as it is saved. A new wording makes a new version.</summary>
public sealed record CrmConsentTypeFormDto(string? ConsentCode, string? NameEn, string? NameAr, string? WordingEn, string? WordingAr,
    bool IsRequiredForFinance, bool IsActive, int SortOrder);

/// <summary>One consent given or withdrawn, as the customer's history lists it.</summary>
public sealed record CrmClientConsentRowDto(long ClientConsentId, string ActionCode, DateOnly ActionDate, int VersionNo, string MethodCode, string? Notes,
    string? FileName, string CreatedBy, DateTime CreatedAt, string? MimeType = null);

/// <summary>
/// One consent type for a customer: where it stands (GIVEN on the current version, GIVEN_OLD_VERSION, WITHDRAWN or NONE) and its history.
/// </summary>
public sealed record CrmClientConsentDto(long ConsentTypeId, string NameEn, string NameAr, string WordingAr, int VersionNo, bool IsRequiredForFinance,
    string State, CrmClientConsentRowDto? Latest, IReadOnlyList<CrmClientConsentRowDto> History);

/// <summary>A consent given or withdrawn. SIGNED_PAPER needs the signed copy; VERBAL needs a note.</summary>
public sealed record CrmConsentRecordDto(long ConsentTypeId, string? ActionCode, DateOnly ActionDate, string? MethodCode, string? Notes);

/// <summary>
/// Customer consents (Ahmed, 26 Dec 2026; RFP 4.B.2; Law 151/2020). Consent types are kept in Administration (ADM.SETTINGS.EDIT); a consent is
/// recorded on the customer (CRM.EDIT) with no approval, backed by the signed copy; nothing is edited or deleted, a withdrawal is a new row.
/// Credit of a consumer finance waits for every type IsRequiredForFinance given on its current version (Consumer finance setting LND.CONSENTS_BEFORE_CREDIT).
/// </summary>
public sealed class CrmConsentService(ICapitraDbContext db, IClock clock)
{
    public const long MaxFileBytes = 20 * 1024 * 1024;
    public const string Given = "GIVEN";
    public const string Withdrawn = "WITHDRAWN";
    public const string SignedPaper = "SIGNED_PAPER";
    public const string Verbal = "VERBAL";

    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "image/tiff",
        "application/msword", "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.ms-excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "text/plain",
    };

    public async Task<IReadOnlyList<CrmConsentTypeDto>> TypesAsync(CancellationToken ct)
    {
        var types = await db.Set<CrmConsentType>().AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.NameEn).ToListAsync(ct);
        var latest = await LatestAsync(null, ct);
        return [.. types.Select(t => new CrmConsentTypeDto(t.ConsentTypeId, t.ConsentCode, t.NameEn, t.NameAr, t.WordingEn, t.WordingAr, t.VersionNo,
            t.EffectiveDate, t.IsRequiredForFinance, t.IsActive, t.SortOrder,
            latest.Count(l => l.ConsentTypeId == t.ConsentTypeId && l.ActionCode == Given && l.VersionNo < t.VersionNo), t.RowVersion))];
    }

    /// <summary>Adds a type, or changes one: a new wording (English or Arabic) makes version + 1, in force from today.</summary>
    public async Task SaveTypeAsync(long? consentTypeId, CrmConsentTypeFormDto dto, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        var code = (dto.ConsentCode ?? "").Trim().ToUpperInvariant().Replace(' ', '_');
        if (consentTypeId is null && (code.Length is 0 or > 30)) Err("consentCode", "Enter a code of up to 30 letters.");
        if (string.IsNullOrWhiteSpace(dto.NameEn)) Err("nameEn", "Enter the name in English.");
        if (string.IsNullOrWhiteSpace(dto.NameAr)) Err("nameAr", "Enter the name in Arabic.");
        if (string.IsNullOrWhiteSpace(dto.WordingEn)) Err("wordingEn", "Enter the wording in English.");
        if (string.IsNullOrWhiteSpace(dto.WordingAr)) Err("wordingAr", "Enter the wording in Arabic.");
        if (consentTypeId is null && await db.Set<CrmConsentType>().AnyAsync(x => x.ConsentCode == code, ct)) Err("consentCode", "This code is used already.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        var today = LndLoanService.CairoToday(clock);
        CrmConsentType t;
        if (consentTypeId is long id)
        {
            t = await db.Set<CrmConsentType>().FirstOrDefaultAsync(x => x.ConsentTypeId == id, ct) ?? throw new NotFoundException("The consent type was not found.");
            if (t.WordingEn != dto.WordingEn!.Trim() || t.WordingAr != dto.WordingAr!.Trim())
            {
                t.VersionNo++;
                t.EffectiveDate = today;
            }
        }
        else
        {
            t = new CrmConsentType { ConsentCode = code, VersionNo = 1, EffectiveDate = today };
            db.Add(t);
        }
        t.NameEn = Cut(dto.NameEn!.Trim(), 200);
        t.NameAr = Cut(dto.NameAr!.Trim(), 200);
        t.WordingEn = Cut(dto.WordingEn!.Trim(), 4000);
        t.WordingAr = Cut(dto.WordingAr!.Trim(), 4000);
        t.IsRequiredForFinance = dto.IsRequiredForFinance;
        t.IsActive = dto.IsActive;
        t.SortOrder = dto.SortOrder;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The customer's consents: every active type, where it stands, and its history (newest first).</summary>
    public async Task<IReadOnlyList<CrmClientConsentDto>> ClientAsync(long clientId, CancellationToken ct)
    {
        var types = await db.Set<CrmConsentType>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.NameEn).ToListAsync(ct);
        var rows = await db.Set<CrmClientConsent>().AsNoTracking().Where(x => x.ClientId == clientId).OrderByDescending(x => x.ClientConsentId)
            .Select(x => new { x.ConsentTypeId, Row = new CrmClientConsentRowDto(x.ClientConsentId, x.ActionCode, x.ActionDate, x.VersionNo, x.MethodCode,
                x.Notes, x.FileName, x.CreatedBy, x.CreatedAt, x.MimeType) })
            .ToListAsync(ct);
        return [.. types.Select(t =>
        {
            var mine = rows.Where(r => r.ConsentTypeId == t.ConsentTypeId).Select(r => r.Row).ToList();
            var latest = mine.FirstOrDefault();
            return new CrmClientConsentDto(t.ConsentTypeId, t.NameEn, t.NameAr, t.WordingAr, t.VersionNo, t.IsRequiredForFinance,
                State(latest?.ActionCode, latest?.VersionNo, t.VersionNo), latest, mine);
        })];
    }

    public async Task RecordAsync(long clientId, CrmConsentRecordDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        if (!await db.Set<CrmClient>().AnyAsync(x => x.ClientId == clientId, ct)) throw new NotFoundException($"Customer {clientId} was not found.");
        var t = await db.Set<CrmConsentType>().AsNoTracking().FirstOrDefaultAsync(x => x.ConsentTypeId == dto.ConsentTypeId && x.IsActive, ct)
            ?? throw BusinessValidationException.For("consentTypeId", "Choose the consent.");
        var action = (dto.ActionCode ?? "").Trim().ToUpperInvariant();
        var method = (dto.MethodCode ?? "").Trim().ToUpperInvariant();
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        if (action is not (Given or Withdrawn)) Err("actionCode", "Choose given or withdrawn.");
        if (method is not (SignedPaper or Verbal)) Err("methodCode", "Choose how the customer gave it.");
        if (dto.ActionDate > LndLoanService.CairoToday(clock)) Err("actionDate", "The date cannot be in the future.");
        var hasFile = content is { Length: > 0 };
        if (method == SignedPaper && !hasFile) Err("file", "Attach the signed copy.");
        if (method == Verbal && string.IsNullOrWhiteSpace(dto.Notes)) Err("notes", "Note how and when the customer confirmed it.");
        if (hasFile && content!.Length > MaxFileBytes) Err("file", "The file is larger than 20 MB.");
        if (hasFile && !Mimes.Contains((mimeType ?? "").Trim())) Err("file", "Attach a PDF, image, Word, Excel or text file.");
        var latest = await db.Set<CrmClientConsent>().AsNoTracking().Where(x => x.ClientId == clientId && x.ConsentTypeId == t.ConsentTypeId)
            .OrderByDescending(x => x.ClientConsentId).Select(x => x.ActionCode).FirstOrDefaultAsync(ct);
        if (action == Withdrawn && latest != Given) Err("actionCode", "There is no consent given to withdraw.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        db.Add(new CrmClientConsent
        {
            ClientId = clientId, ConsentTypeId = t.ConsentTypeId, VersionNo = t.VersionNo, WordingAr = t.WordingAr, ActionCode = action,
            ActionDate = dto.ActionDate, MethodCode = method, Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : Cut(dto.Notes.Trim(), 500),
            FileName = hasFile ? Cut(Path.GetFileName((fileName ?? "consent").Trim()), 260) : null,
            MimeType = hasFile ? mimeType!.Trim().ToLowerInvariant() : null, FileSizeBytes = hasFile ? content!.Length : null,
            Sha256Hash = hasFile ? Convert.ToHexStringLower(SHA256.HashData(content!)) : null, FileBlob = hasFile ? content : null,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<CrmCfDocumentFile> FileAsync(long clientConsentId, CancellationToken ct)
    {
        var f = await db.Set<CrmClientConsent>().AsNoTracking().Where(x => x.ClientConsentId == clientConsentId && x.FileBlob != null)
            .Select(x => new CrmCfDocumentFile(x.FileName!, x.MimeType!, x.Sha256Hash!, x.FileBlob!)).FirstOrDefaultAsync(ct);
        return f ?? throw new NotFoundException("The signed copy was not found.");
    }

    /// <summary>
    /// Why Credit of a consumer finance waits, or null: the consents required for a finance that the customer has not given on their
    /// current version (only while the Consumer finance setting LND.CONSENTS_BEFORE_CREDIT is Yes).
    /// </summary>
    public static async Task<string?> CreditProblemAsync(ICapitraDbContext db, IModuleSettings settings, long clientId, CancellationToken ct)
    {
        if (!await settings.BoolAsync(ModuleSettingCatalog.Codes.LndConsentsBeforeCredit, ct)) return null;
        var required = await db.Set<CrmConsentType>().AsNoTracking().Where(x => x.IsActive && x.IsRequiredForFinance)
            .OrderBy(x => x.SortOrder).Select(x => new { x.ConsentTypeId, x.NameEn, x.VersionNo }).ToListAsync(ct);
        if (required.Count == 0) return null;
        var ids = required.Select(r => r.ConsentTypeId).ToList();
        var rows = await db.Set<CrmClientConsent>().AsNoTracking().Where(x => x.ClientId == clientId && ids.Contains(x.ConsentTypeId))
            .Select(x => new { x.ClientConsentId, x.ConsentTypeId, x.ActionCode, x.VersionNo }).ToListAsync(ct);
        var missing = required.Where(r =>
        {
            var latest = rows.Where(x => x.ConsentTypeId == r.ConsentTypeId).MaxBy(x => x.ClientConsentId);
            return State(latest?.ActionCode, latest?.VersionNo, r.VersionNo) != Given;
        }).Select(r => r.NameEn).ToList();
        return missing.Count == 0 ? null
            : $"The customer's consent is missing or on an old version: {string.Join(", ", missing)}. Record it in Customer 360, Consents.";
    }

    private static string State(string? action, int? version, int current) =>
        action == Given ? (version == current ? Given : "GIVEN_OLD_VERSION") : action ?? "NONE";

    private async Task<List<(long ConsentTypeId, string ActionCode, int VersionNo)>> LatestAsync(long? clientId, CancellationToken ct)
    {
        var q = db.Set<CrmClientConsent>().AsNoTracking();
        if (clientId is long c) q = q.Where(x => x.ClientId == c);
        var last = await q.GroupBy(x => new { x.ClientId, x.ConsentTypeId }).Select(g => g.Max(x => x.ClientConsentId)).ToListAsync(ct);
        return [.. (await db.Set<CrmClientConsent>().AsNoTracking().Where(x => last.Contains(x.ClientConsentId))
            .Select(x => new { x.ConsentTypeId, x.ActionCode, x.VersionNo }).ToListAsync(ct)).Select(x => (x.ConsentTypeId, x.ActionCode, x.VersionNo))];
    }

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;
}
