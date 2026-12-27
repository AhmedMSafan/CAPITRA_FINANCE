using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

/// <summary>
/// What CAPITRA asks the iScore service (27 Dec 2026): CAPITRA's own format, the same for the simulator and, through an adapter, for iScore.
/// </summary>
public sealed record IscoreInquiryRequest(string NationalId, string? Name, string? FinanceRef);

/// <summary>One of the customer's finances with another lender, as the iScore service returns it.</summary>
public sealed record IscoreOtherLender(string Lender, string FacilityType, decimal Balance, decimal MonthlyInstalment, int DaysLate, string Status);

/// <summary>What the iScore service answers, in CAPITRA's own format; the report is a PDF in base 64.</summary>
public sealed record IscoreInquiryResponse(string InquiryRef, DateOnly InquiryDate, int? Score, string? RiskGrade, bool HasNegativeRecord,
    int WrittenOffFinances, IReadOnlyList<IscoreOtherLender> OtherLenders, decimal OtherLendersMonthlyInstalments, string? ReportPdfBase64);

/// <summary>The iScore service: the simulator (TEST) or iScore itself (LIVE).</summary>
public interface IIscoreClient
{
    Task<IscoreInquiryResponse> InquireAsync(IscoreInquiryRequest request, bool live, CancellationToken ct);
}

/// <summary>
/// The iScore simulator (TEST), and the place where the LIVE adapter goes once iScore gives its specification and access. The answer
/// follows the national ID's last digit, so every case can be tried: 1 clean, 2 negative record, 3 high instalments elsewhere,
/// 4 a write-off, 5 no record at iScore; any other digit gives a clean customer with one small finance elsewhere.
/// </summary>
public sealed class IscoreClient(IClock clock) : IIscoreClient
{
    public Task<IscoreInquiryResponse> InquireAsync(IscoreInquiryRequest request, bool live, CancellationToken ct)
    {
        if (live) throw new BusinessRuleException("The live iScore service is not connected yet: use Test or record the inquiry by hand.");
        return Task.FromResult(Simulate(request, LndLoanService.CairoToday(clock)));
    }

    public static IscoreInquiryResponse Simulate(IscoreInquiryRequest r, DateOnly today)
    {
        var id = (r.NationalId ?? "").Trim();
        if (id.Length != 14 || !id.All(char.IsAsciiDigit))
            throw BusinessValidationException.For("nationalId", "The national ID must be 14 digits.");
        var last = id[^1];
        IscoreOtherLender L(string lender, string type, decimal bal, decimal inst, int late, string st) => new(lender, type, bal, inst, late, st);
        var (score, grade, negative, writtenOff, lenders) = last switch
        {
            '1' => (742, "A", false, 0, new List<IscoreOtherLender>()),
            '2' => (512, "D", true, 0, [L("Bank Misr", "Personal loan", 38000, 2100, 95, "Active")]),
            '3' => (655, "B", false, 0, [L("National Bank of Egypt", "Personal loan", 150000, 6500, 0, "Active"), L("Valu", "Consumer finance", 24000, 2400, 0, "Active")]),
            '4' => (430, "E", true, 1, [L("Banque du Caire", "Credit card", 0, 0, 0, "Write-off")]),
            '5' => (0, "No record", false, 0, new List<IscoreOtherLender>()),
            _ => (701, "B", false, 0, [L("CIB", "Credit card", 12000, 600, 0, "Active")]),
        };
        int? s = last == '5' ? null : score;
        var instalments = lenders.Where(x => x.Status == "Active").Sum(x => x.MonthlyInstalment);
        var reference = $"TEST-{today:yyyyMMdd}-{id[^6..]}";
        var pdf = Pdf([
            "iScore TEST REPORT - simulated by CAPITRA, not a real iScore report",
            $"Reference: {reference}   Date: {today:dd MMM yyyy}",
            $"National ID: {id}   Name: {r.Name}",
            $"Score: {(s?.ToString() ?? "no record")}   Grade: {grade}   Negative record: {(negative ? "Yes" : "No")}",
            $"Other lenders' monthly instalments: {instalments:N2}",
            .. lenders.Select(x => $"- {x.Lender}, {x.FacilityType}: balance {x.Balance:N2}, instalment {x.MonthlyInstalment:N2}, {x.DaysLate} days late, {x.Status}"),
        ]);
        return new IscoreInquiryResponse(reference, today, s, grade, negative, writtenOff, lenders, instalments, Convert.ToBase64String(pdf));
    }

    /// <summary>A one-page PDF of plain lines (the simulator's report).</summary>
    private static byte[] Pdf(IReadOnlyList<string> lines)
    {
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        var text = new StringBuilder("BT /F1 11 Tf 50 790 Td 15 TL\n");
        foreach (var l in lines) text.Append('(').Append(Esc(l)).Append(") '\n");
        text.Append("ET");
        var content = text.ToString();
        string[] objs =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream",
        ];
        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objs.Length; i++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(sb.ToString()));
            sb.Append($"{i + 1} 0 obj\n{objs[i]}\nendobj\n");
        }
        var xref = Encoding.ASCII.GetByteCount(sb.ToString());
        sb.Append($"xref\n0 {objs.Length + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {objs.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.ASCII.GetBytes(sb.ToString());
    }
}

/// <summary>An inquiry as the finance shows it.</summary>
public sealed record CrmIscoreInquiryDto(long InquiryId, string SourceCode, string? InquiryRef, DateOnly InquiryDate, int? Score, string? RiskGrade,
    bool HasNegativeRecord, int WrittenOffFinances, decimal OtherLendersInstalmentsAmount, IReadOnlyList<IscoreOtherLender> OtherLenders,
    string? Notes, string? FileName, string? MimeType, string CreatedBy, DateTime CreatedAt, bool IsValid, string? ModuleCode = null, string? ReferenceText = null);

/// <summary>The customer's iScore box: the mode, how long an inquiry counts, whether the consent is there, and the inquiries (newest first).</summary>
public sealed record CrmIscoreDto(string Mode, int ValidDays, bool ConsentGiven, bool RequiredBeforeCredit, bool HasValid,
    IReadOnlyList<CrmIscoreInquiryDto> Inquiries);

/// <summary>An inquiry recorded by hand from the iScore portal.</summary>
public sealed record CrmIscoreManualDto(DateOnly InquiryDate, string? InquiryRef, int? Score, string? RiskGrade, bool HasNegativeRecord,
    int WrittenOffFinances, decimal OtherLendersInstalmentsAmount, string? Notes);

/// <summary>What an inquiry is asked for: the module and its record (a consumer finance), or nothing from Customer 360.</summary>
public sealed record CrmIscoreFor(string? ModuleCode, long? ReferenceId, string? ReferenceText);

/// <summary>
/// iScore credit inquiry on a customer, for every module (Ahmed, 27 Dec 2026; RFP 7.A.1; FRA: a credit inquiry before granting a finance).
/// Asked only with the customer's iScore consent given on its current version (Consents, 26 Dec 2026). The CRM setting CRM.ISCORE_MODE says
/// how: MANUAL (the report from the iScore portal, uploaded), TEST (CAPITRA's simulator) or LIVE (iScore, once connected); an inquiry counts
/// for CRM.ISCORE_VALID_DAYS. Each module says whether it waits for one (Consumer finance: LND.ISCORE_BEFORE_CREDIT, before Credit) and
/// may use the answer (Consumer finance: the other lenders' instalments go on the finance while it is in approval, for the DBR).
/// </summary>
public sealed class CrmIscoreService(ICapitraDbContext db, IClock clock, IModuleSettings settings, IIscoreClient client)
{
    public const string ConsentCode = "ISCORE_INQUIRY";
    public const long MaxFileBytes = 20 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase) { "application/pdf", "image/png", "image/jpeg", "image/tiff" };

    /// <summary>The customer's iScore box. requiredBeforeCredit: the asking module's rule (false from Customer 360).</summary>
    public async Task<CrmIscoreDto> GetAsync(long clientId, bool requiredBeforeCredit, CancellationToken ct)
    {
        await ClientAsync(clientId, ct, needId: false);
        var today = LndLoanService.CairoToday(clock);
        var days = await ValidDaysAsync(ct);
        var rows = await db.Set<CrmIscoreInquiry>().AsNoTracking().Where(x => x.ClientId == clientId).OrderByDescending(x => x.InquiryId)
            .Select(x => new { x.InquiryId, x.SourceCode, x.InquiryRef, x.InquiryDate, x.Score, x.RiskGrade, x.IsNegativeRecord, x.WrittenOffFinances,
                x.OtherLendersInstalmentsAmount, x.OtherLendersJson, x.Notes, x.FileName, x.MimeType, x.CreatedBy, x.CreatedAt, x.ModuleCode, x.ReferenceText })
            .ToListAsync(ct);
        var list = rows.Select(x => new CrmIscoreInquiryDto(x.InquiryId, x.SourceCode, x.InquiryRef, x.InquiryDate, x.Score, x.RiskGrade, x.IsNegativeRecord,
            x.WrittenOffFinances, x.OtherLendersInstalmentsAmount, Lenders(x.OtherLendersJson), x.Notes, x.FileName, x.MimeType, x.CreatedBy, x.CreatedAt,
            IsValid(x.InquiryDate, today, days), x.ModuleCode, x.ReferenceText)).ToList();
        return new CrmIscoreDto(await settings.TextAsync(ModuleSettingCatalog.Codes.CrmIscoreMode, ct), days, await ConsentGivenAsync(clientId, ct),
            requiredBeforeCredit, list.Any(x => x.IsValid), list);
    }

    /// <summary>Asks the iScore service (TEST or LIVE mode) and keeps the answer and its report.</summary>
    public async Task<CrmIscoreInquiry> AskAsync(long clientId, CrmIscoreFor forWhat, CancellationToken ct)
    {
        var mode = await settings.TextAsync(ModuleSettingCatalog.Codes.CrmIscoreMode, ct);
        if (mode == "MANUAL") throw new BusinessRuleException("iScore is set to by hand: record the inquiry from the iScore portal and upload its report.");
        var c = await ClientAsync(clientId, ct);
        await NeedConsentAsync(clientId, ct);
        var answer = await client.InquireAsync(new IscoreInquiryRequest(c.NationalId ?? "", c.ClientName, forWhat.ReferenceText), mode == "LIVE", ct);
        byte[]? pdf = string.IsNullOrEmpty(answer.ReportPdfBase64) ? null : Convert.FromBase64String(answer.ReportPdfBase64);
        var row = New(c, forWhat, mode);
        row.InquiryRef = Cut(answer.InquiryRef, 60);
        row.InquiryDate = answer.InquiryDate;
        row.Score = answer.Score;
        row.RiskGrade = Cut(answer.RiskGrade, 20);
        row.IsNegativeRecord = answer.HasNegativeRecord;
        row.WrittenOffFinances = answer.WrittenOffFinances;
        row.OtherLendersInstalmentsAmount = answer.OtherLendersMonthlyInstalments;
        row.OtherLendersJson = JsonSerializer.Serialize(answer.OtherLenders, Json);
        Attach(row, pdf is null ? null : $"iscore-{answer.InquiryRef}.pdf", pdf is null ? null : "application/pdf", pdf);
        db.Add(row);
        return row;
    }

    /// <summary>An inquiry recorded by hand from the iScore portal, with its report.</summary>
    public async Task<CrmIscoreInquiry> ManualAsync(long clientId, CrmIscoreFor forWhat, CrmIscoreManualDto dto, string? fileName, string? mimeType,
        byte[]? content, CancellationToken ct)
    {
        var c = await ClientAsync(clientId, ct);
        await NeedConsentAsync(clientId, ct);
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        if (dto.InquiryDate > LndLoanService.CairoToday(clock)) Err("inquiryDate", "The inquiry date cannot be in the future.");
        if (dto.Score is < 0 or > 1000) Err("score", "Enter the score as it is on the report.");
        if (dto.OtherLendersInstalmentsAmount < 0) Err("otherLendersInstalmentsAmount", "The instalments cannot be negative.");
        if (dto.WrittenOffFinances < 0) Err("writtenOffFinances", "The number cannot be negative.");
        if (content is not { Length: > 0 }) Err("file", "Upload the iScore report.");
        else if (content.Length > MaxFileBytes) Err("file", "The file is larger than 20 MB.");
        else if (!Mimes.Contains((mimeType ?? "").Trim())) Err("file", "Upload the report as a PDF or an image.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        var row = New(c, forWhat, "MANUAL");
        row.InquiryRef = Cut(dto.InquiryRef, 60);
        row.InquiryDate = dto.InquiryDate;
        row.Score = dto.Score;
        row.RiskGrade = Cut(dto.RiskGrade, 20);
        row.IsNegativeRecord = dto.HasNegativeRecord;
        row.WrittenOffFinances = dto.WrittenOffFinances;
        row.OtherLendersInstalmentsAmount = dto.OtherLendersInstalmentsAmount;
        row.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : Cut(dto.Notes.Trim(), 500);
        Attach(row, fileName, mimeType, content);
        db.Add(row);
        return row;
    }

    /// <summary>Saves an inquiry asked or recorded, and gives it as the screens show it.</summary>
    public async Task<CrmIscoreInquiryDto> SaveAsync(CrmIscoreInquiry row, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        if (await SyncCustomerAsync(db, settings, clock, row.ClientId, ct)) await db.SaveChangesAsync(ct);
        var today = LndLoanService.CairoToday(clock);
        return new CrmIscoreInquiryDto(row.InquiryId, row.SourceCode, row.InquiryRef, row.InquiryDate, row.Score, row.RiskGrade, row.IsNegativeRecord,
            row.WrittenOffFinances, row.OtherLendersInstalmentsAmount, Lenders(row.OtherLendersJson), row.Notes, row.FileName, row.MimeType,
            row.CreatedBy, row.CreatedAt, IsValid(row.InquiryDate, today, await ValidDaysAsync(ct)), row.ModuleCode, row.ReferenceText);
    }

    public async Task<CrmCfDocumentFile> ReportAsync(long inquiryId, CancellationToken ct) =>
        await db.Set<CrmIscoreInquiry>().AsNoTracking().Where(x => x.InquiryId == inquiryId && x.FileBlob != null)
            .Select(x => new CrmCfDocumentFile(x.FileName!, x.MimeType!, x.Sha256Hash!, x.FileBlob!)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("The iScore report was not found.");

    /// <summary>
    /// Why a module's step waits for iScore, or null: no inquiry on the customer within CRM.ISCORE_VALID_DAYS. The module's own rule says whether
    /// to ask (Consumer finance: LND.ISCORE_BEFORE_CREDIT).
    /// </summary>
    public static async Task<string?> MissingAsync(ICapitraDbContext db, IModuleSettings settings, IClock clock, long clientId, CancellationToken ct)
    {
        var days = await settings.IntAsync(ModuleSettingCatalog.Codes.CrmIscoreValidDays, ct);
        var from = LndLoanService.CairoToday(clock).AddDays(-days);
        return await db.Set<CrmIscoreInquiry>().AnyAsync(x => x.ClientId == clientId && x.InquiryDate >= from, ct) ? null
            : $"No iScore inquiry in the last {days} days. Ask iScore from the iScore box.";
    }

    /// <summary>
    /// The customer's other lenders' instalments in CRM (the DBR figure) take those of the newest iScore inquiry within CRM.ISCORE_VALID_DAYS
    /// (28 Dec 2026). True when it changed; the caller saves.
    /// </summary>
    public static async Task<bool> SyncCustomerAsync(ICapitraDbContext db, IModuleSettings settings, IClock clock, long clientId, CancellationToken ct)
    {
        var from = LndLoanService.CairoToday(clock).AddDays(-await settings.IntAsync(ModuleSettingCatalog.Codes.CrmIscoreValidDays, ct));
        var newest = await db.Set<CrmIscoreInquiry>().AsNoTracking().Where(x => x.ClientId == clientId && x.InquiryDate >= from)
            .OrderByDescending(x => x.InquiryDate).ThenByDescending(x => x.InquiryId).Select(x => (decimal?)x.OtherLendersInstalmentsAmount).FirstOrDefaultAsync(ct);
        if (newest is not decimal amount) return false;
        var c = await db.Set<CrmClient>().FirstOrDefaultAsync(x => x.ClientId == clientId, ct);
        if (c is null || c.OtherLendersInstalmentsAmount == amount) return false;
        c.OtherLendersInstalmentsAmount = amount;
        return true;
    }

    private static CrmIscoreInquiry New(CrmClient c, CrmIscoreFor f, string source) => new()
    {
        ClientId = c.ClientId, NationalId = c.NationalId ?? "", SourceCode = source, ModuleCode = Cut(f.ModuleCode, 10), ReferenceId = f.ReferenceId,
        ReferenceText = Cut(f.ReferenceText, 60),
    };

    private async Task<CrmClient> ClientAsync(long clientId, CancellationToken ct, bool needId = true)
    {
        var c = await db.Set<CrmClient>().AsNoTracking().FirstOrDefaultAsync(x => x.ClientId == clientId, ct)
            ?? throw new NotFoundException($"Customer {clientId} was not found.");
        if (needId && string.IsNullOrWhiteSpace(c.NationalId)) throw new BusinessRuleException("The customer has no national ID: add it in Customer 360 first.");
        return c;
    }

    private async Task<bool> ConsentGivenAsync(long clientId, CancellationToken ct)
    {
        var type = await db.Set<CrmConsentType>().AsNoTracking().Where(x => x.ConsentCode == ConsentCode && x.IsActive)
            .Select(x => new { x.ConsentTypeId, x.VersionNo }).FirstOrDefaultAsync(ct);
        if (type is null) return true;
        var latest = await db.Set<CrmClientConsent>().AsNoTracking().Where(x => x.ClientId == clientId && x.ConsentTypeId == type.ConsentTypeId)
            .OrderByDescending(x => x.ClientConsentId).Select(x => new { x.ActionCode, x.VersionNo }).FirstOrDefaultAsync(ct);
        return latest is { ActionCode: CrmConsentService.Given } && latest.VersionNo == type.VersionNo;
    }

    private async Task NeedConsentAsync(long clientId, CancellationToken ct)
    {
        if (!await ConsentGivenAsync(clientId, ct))
            throw new BusinessRuleException("The customer's iScore consent is missing or on an old version: record it in Customer 360, Consents, first.");
    }

    private Task<int> ValidDaysAsync(CancellationToken ct) => settings.IntAsync(ModuleSettingCatalog.Codes.CrmIscoreValidDays, ct);

    private static bool IsValid(DateOnly inquiry, DateOnly today, int days) => inquiry >= today.AddDays(-days);

    private static List<IscoreOtherLender> Lenders(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<IscoreOtherLender>>(json, Json) ?? [];

    private static void Attach(CrmIscoreInquiry row, string? fileName, string? mimeType, byte[]? content)
    {
        if (content is not { Length: > 0 }) return;
        row.FileName = Cut(Path.GetFileName((fileName ?? "iscore-report.pdf").Trim()), 260);
        row.MimeType = (mimeType ?? "application/pdf").Trim().ToLowerInvariant();
        row.FileSizeBytes = content.Length;
        row.Sha256Hash = Convert.ToHexStringLower(SHA256.HashData(content));
        row.FileBlob = content;
    }

    private static string? Cut(string? s, int max) => s is null ? null : s.Length > max ? s[..max] : s;
}

/// <summary>
/// The iScore box of a consumer finance (27 Dec 2026): the customer's inquiries, asked or recorded for this finance. While the finance is in
/// approval the newest valid inquiry's other lenders' instalments go on the customer record, which the DBR reads (28 Dec 2026). Credit waits for an inquiry within
/// CRM.ISCORE_VALID_DAYS while LND.ISCORE_BEFORE_CREDIT is Yes.
/// </summary>
public sealed class LndIscoreService(ICapitraDbContext db, IModuleSettings settings, IClock clock, CrmIscoreService iscore)
{
    public async Task<CrmIscoreDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        // the DBR follows the newest valid inquiry, wherever it was recorded (28 Dec 2026)
        if (await SyncDbrAsync(db, settings, clock, loan, ct)) await db.SaveChangesAsync(ct);
        return await iscore.GetAsync(loan.ClientId, await settings.BoolAsync(ModuleSettingCatalog.Codes.LndIscoreBeforeCredit, ct), ct);
    }

    /// <summary>
    /// The customer's other lenders' instalments (the DBR figure in CRM, which New Finance and Credit approval use) follow the customer's newest
    /// iScore inquiry within CRM.ISCORE_VALID_DAYS, wherever it was recorded (Ahmed, 28 Dec 2026). True when it changed. Only while the
    /// finance is in approval: a decided finance keeps the figures its decision used.
    /// </summary>
    public static async Task<bool> SyncDbrAsync(ICapitraDbContext db, IModuleSettings settings, IClock clock, LndLoan loan, CancellationToken ct) =>
        loan.StatusCode == LndLoanService.Statuses.InApproval && await CrmIscoreService.SyncCustomerAsync(db, settings, clock, loan.ClientId, ct);

    public async Task<CrmIscoreInquiryDto> AskAsync(long loanId, CancellationToken ct)
    {
        var loan = await LoanAsync(loanId, ct);
        var row = await iscore.AskAsync(loan.ClientId, new CrmIscoreFor("LND", loan.LoanId, loan.LoanNumber), ct);
        return await iscore.SaveAsync(row, ct);
    }

    public async Task<CrmIscoreInquiryDto> ManualAsync(long loanId, CrmIscoreManualDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        var loan = await LoanAsync(loanId, ct);
        var row = await iscore.ManualAsync(loan.ClientId, new CrmIscoreFor("LND", loan.LoanId, loan.LoanNumber), dto, fileName, mimeType, content, ct);
        return await iscore.SaveAsync(row, ct);
    }

    /// <summary>Why Credit of a consumer finance waits for iScore, or null (LND.ISCORE_BEFORE_CREDIT).</summary>
    public static async Task<string?> CreditProblemAsync(ICapitraDbContext db, IModuleSettings settings, IClock clock, long clientId, CancellationToken ct) =>
        await settings.BoolAsync(ModuleSettingCatalog.Codes.LndIscoreBeforeCredit, ct) ? await CrmIscoreService.MissingAsync(db, settings, clock, clientId, ct) : null;

    private async Task<LndLoan> LoanAsync(long loanId, CancellationToken ct) =>
        await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
}
