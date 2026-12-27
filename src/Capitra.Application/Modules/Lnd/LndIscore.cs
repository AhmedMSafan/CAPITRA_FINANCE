using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using P = Capitra.Application.Modules.Lnd.LndParameterCatalog.Codes;

namespace Capitra.Application.Modules.Lnd;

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
public sealed record LndIscoreInquiryDto(long InquiryId, string SourceCode, string? InquiryRef, DateOnly InquiryDate, int? Score, string? RiskGrade,
    bool HasNegativeRecord, int WrittenOffFinances, decimal OtherLendersInstalmentsAmount, IReadOnlyList<IscoreOtherLender> OtherLenders,
    string? Notes, string? FileName, string? MimeType, string CreatedBy, DateTime CreatedAt, bool IsValid);

/// <summary>The finance's iScore box: the mode, how long an inquiry counts, whether the consent is there, and the inquiries.</summary>
public sealed record LndIscoreDto(string Mode, int ValidDays, bool ConsentGiven, bool RequiredBeforeCredit, bool HasValid,
    IReadOnlyList<LndIscoreInquiryDto> Inquiries);

/// <summary>An inquiry recorded by hand from the iScore portal.</summary>
public sealed record LndIscoreManualDto(DateOnly InquiryDate, string? InquiryRef, int? Score, string? RiskGrade, bool HasNegativeRecord,
    int WrittenOffFinances, decimal OtherLendersInstalmentsAmount, string? Notes);

/// <summary>
/// iScore credit inquiry on a consumer finance (Ahmed, 27 Dec 2026; RFP 7.A.1; FRA: a credit inquiry before granting a finance).
/// Asked only with the customer's iScore consent given on its current version (Consents, 26 Dec 2026). The mode (Module Settings
/// LND.ISCORE_MODE) says how: MANUAL (the report from the iScore portal, uploaded), TEST (CAPITRA's simulator) or LIVE (iScore, once
/// connected). The other lenders' instalments of the newest inquiry are written on the finance while it is before Credit, for the DBR.
/// Credit waits for an inquiry not older than LND.ISCORE_VALID_DAYS (setting LND.ISCORE_BEFORE_CREDIT).
/// </summary>
public sealed class LndIscoreService(ICapitraDbContext db, IClock clock, IModuleSettings settings, ILndParameters parameters, IIscoreClient client)
{
    public const string ConsentCode = "ISCORE_INQUIRY";
    public const long MaxFileBytes = 20 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase) { "application/pdf", "image/png", "image/jpeg", "image/tiff" };

    public async Task<LndIscoreDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await LoanAsync(loanId, ct);
        var today = LndLoanService.CairoToday(clock);
        var days = await ValidDaysAsync(today, ct);
        var rows = await db.Set<LndIscoreInquiry>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).OrderByDescending(x => x.InquiryId)
            .Select(x => new { x.InquiryId, x.SourceCode, x.InquiryRef, x.InquiryDate, x.Score, x.RiskGrade, x.HasNegativeRecord, x.WrittenOffFinances,
                x.OtherLendersInstalmentsAmount, x.OtherLendersJson, x.Notes, x.FileName, x.MimeType, x.CreatedBy, x.CreatedAt })
            .ToListAsync(ct);
        var list = rows.Select(x => new LndIscoreInquiryDto(x.InquiryId, x.SourceCode, x.InquiryRef, x.InquiryDate, x.Score, x.RiskGrade, x.HasNegativeRecord,
            x.WrittenOffFinances, x.OtherLendersInstalmentsAmount, Lenders(x.OtherLendersJson), x.Notes, x.FileName, x.MimeType, x.CreatedBy, x.CreatedAt,
            IsValid(x.InquiryDate, today, days))).ToList();
        return new LndIscoreDto(await settings.TextAsync(ModuleSettingCatalog.Codes.LndIscoreMode, ct), days, await ConsentGivenAsync(loan.ClientId, ct),
            await settings.BoolAsync(ModuleSettingCatalog.Codes.LndIscoreBeforeCredit, ct), list.Any(x => x.IsValid), list);
    }

    /// <summary>Asks the iScore service (TEST or LIVE mode) and keeps the answer and its report.</summary>
    public async Task<LndIscoreInquiryDto> AskAsync(long loanId, CancellationToken ct)
    {
        var loan = await LoanAsync(loanId, ct);
        var mode = await settings.TextAsync(ModuleSettingCatalog.Codes.LndIscoreMode, ct);
        if (mode == "MANUAL") throw new BusinessRuleException("iScore is set to by hand: record the inquiry from the iScore portal and upload its report.");
        var client0 = await ClientAsync(loan.ClientId, ct);
        await NeedConsentAsync(loan.ClientId, ct);
        var answer = await client.InquireAsync(new IscoreInquiryRequest(client0.NationalId ?? "", client0.ClientName, loan.LoanNumber), mode == "LIVE", ct);
        byte[]? pdf = string.IsNullOrEmpty(answer.ReportPdfBase64) ? null : Convert.FromBase64String(answer.ReportPdfBase64);
        var row = new LndIscoreInquiry
        {
            ClientId = loan.ClientId, LoanId = loan.LoanId, NationalId = client0.NationalId ?? "", SourceCode = mode, InquiryRef = Cut(answer.InquiryRef, 60),
            InquiryDate = answer.InquiryDate, Score = answer.Score, RiskGrade = Cut(answer.RiskGrade, 20), HasNegativeRecord = answer.HasNegativeRecord,
            WrittenOffFinances = answer.WrittenOffFinances, OtherLendersInstalmentsAmount = answer.OtherLendersMonthlyInstalments,
            OtherLendersJson = JsonSerializer.Serialize(answer.OtherLenders, Json),
        };
        Attach(row, pdf is null ? null : $"iscore-{answer.InquiryRef}.pdf", pdf is null ? null : "application/pdf", pdf);
        return await SaveAsync(loan, row, ct);
    }

    /// <summary>An inquiry recorded by hand from the iScore portal, with its report.</summary>
    public async Task<LndIscoreInquiryDto> ManualAsync(long loanId, LndIscoreManualDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        var loan = await LoanAsync(loanId, ct);
        var client0 = await ClientAsync(loan.ClientId, ct);
        await NeedConsentAsync(loan.ClientId, ct);
        var errors = new Dictionary<string, string[]>();
        void Err(string f, string m) => errors[f] = [m];
        var today = LndLoanService.CairoToday(clock);
        if (dto.InquiryDate > today) Err("inquiryDate", "The inquiry date cannot be in the future.");
        if (dto.Score is < 0 or > 1000) Err("score", "Enter the score as it is on the report.");
        if (dto.OtherLendersInstalmentsAmount < 0) Err("otherLendersInstalmentsAmount", "The instalments cannot be negative.");
        if (dto.WrittenOffFinances < 0) Err("writtenOffFinances", "The number cannot be negative.");
        if (content is not { Length: > 0 }) Err("file", "Upload the iScore report.");
        else if (content.Length > MaxFileBytes) Err("file", "The file is larger than 20 MB.");
        else if (!Mimes.Contains((mimeType ?? "").Trim())) Err("file", "Upload the report as a PDF or an image.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        var row = new LndIscoreInquiry
        {
            ClientId = loan.ClientId, LoanId = loan.LoanId, NationalId = client0.NationalId ?? "", SourceCode = "MANUAL", InquiryRef = Cut(dto.InquiryRef, 60),
            InquiryDate = dto.InquiryDate, Score = dto.Score, RiskGrade = Cut(dto.RiskGrade, 20), HasNegativeRecord = dto.HasNegativeRecord,
            WrittenOffFinances = dto.WrittenOffFinances, OtherLendersInstalmentsAmount = dto.OtherLendersInstalmentsAmount,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : Cut(dto.Notes.Trim(), 500),
        };
        Attach(row, fileName, mimeType, content);
        return await SaveAsync(loan, row, ct);
    }

    public async Task<CrmCfDocumentFile> ReportAsync(long inquiryId, CancellationToken ct) =>
        await db.Set<LndIscoreInquiry>().AsNoTracking().Where(x => x.InquiryId == inquiryId && x.FileBlob != null)
            .Select(x => new CrmCfDocumentFile(x.FileName!, x.MimeType!, x.Sha256Hash!, x.FileBlob!)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("The iScore report was not found.");

    /// <summary>Why Credit of a consumer finance waits for iScore, or null (setting LND.ISCORE_BEFORE_CREDIT).</summary>
    public static async Task<string?> CreditProblemAsync(ICapitraDbContext db, IModuleSettings settings, ILndParameters parameters, IClock clock,
        long clientId, CancellationToken ct)
    {
        if (!await settings.BoolAsync(ModuleSettingCatalog.Codes.LndIscoreBeforeCredit, ct)) return null;
        var today = LndLoanService.CairoToday(clock);
        var days = (int)(await parameters.NumberAsync(P.IscoreValidDays, LndParameterCatalog.ConsumerFinance, today, ct) ?? 30);
        var from = today.AddDays(-days);
        return await db.Set<LndIscoreInquiry>().AnyAsync(x => x.ClientId == clientId && x.InquiryDate >= from, ct) ? null
            : $"There is no iScore inquiry on the customer in the last {days} days: ask iScore from the finance's iScore box.";
    }

    private async Task<LndIscoreInquiryDto> SaveAsync(LndLoan loan, LndIscoreInquiry row, CancellationToken ct)
    {
        db.Add(row);
        // the DBR uses the other lenders' instalments of the newest inquiry while the finance is before Credit (27 Dec 2026)
        var tracked = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == loan.LoanId, ct);
        if (tracked.StatusCode == LndLoanService.Statuses.InApproval) tracked.OtherLendersInstalmentsAmount = row.OtherLendersInstalmentsAmount;
        await db.SaveChangesAsync(ct);
        var today = LndLoanService.CairoToday(clock);
        return new LndIscoreInquiryDto(row.InquiryId, row.SourceCode, row.InquiryRef, row.InquiryDate, row.Score, row.RiskGrade, row.HasNegativeRecord,
            row.WrittenOffFinances, row.OtherLendersInstalmentsAmount, Lenders(row.OtherLendersJson), row.Notes, row.FileName, row.MimeType,
            row.CreatedBy, row.CreatedAt, IsValid(row.InquiryDate, today, await ValidDaysAsync(today, ct)));
    }

    private async Task<LndLoan> LoanAsync(long loanId, CancellationToken ct) =>
        await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");

    private async Task<CrmClient> ClientAsync(long clientId, CancellationToken ct)
    {
        var c = await db.Set<CrmClient>().AsNoTracking().FirstOrDefaultAsync(x => x.ClientId == clientId, ct)
            ?? throw new NotFoundException($"Customer {clientId} was not found.");
        if (string.IsNullOrWhiteSpace(c.NationalId)) throw new BusinessRuleException("The customer has no national ID: add it in Customer 360 first.");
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

    private async Task<int> ValidDaysAsync(DateOnly today, CancellationToken ct) =>
        (int)(await parameters.NumberAsync(P.IscoreValidDays, LndParameterCatalog.ConsumerFinance, today, ct) ?? 30);

    private static bool IsValid(DateOnly inquiry, DateOnly today, int days) => inquiry >= today.AddDays(-days);

    private static IReadOnlyList<IscoreOtherLender> Lenders(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<IscoreOtherLender>>(json, Json) ?? [];

    private static void Attach(LndIscoreInquiry row, string? fileName, string? mimeType, byte[]? content)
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
