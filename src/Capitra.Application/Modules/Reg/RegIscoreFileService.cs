using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Reg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Reg;

/// <summary>A file made, for the list on the iScore monthly data file screen.</summary>
public sealed record RegIscoreFileDto(long IscoreFileId, DateOnly PeriodMonth, DateOnly DueDate, string FileName, int ConsumerFinanceRows, int FactoringRows,
    string MadeBy, DateTime MadeAt);

/// <summary>The screen: the months that can be made (the last closed month first) and the files already made.</summary>
public sealed record RegIscoreScreenDto(DateOnly Today, IReadOnlyList<DateOnly> Months, IReadOnlyList<RegIscoreFileDto> Files);

/// <summary>The file to download.</summary>
public sealed record RegIscoreDownload(string FileName, byte[] Content);

/// <summary>
/// Regulatory Reports › iScore monthly data file (Ahmed, 30 Dec 2026; RFP 6.E.2; FRA Board Decision 174/2026). One Excel file for the company,
/// a section (sheet) per business line: Consumer finance (one row per finance that was active in the month) and Factoring (empty for now).
/// The columns are ours until iScore's member template is in hand; then the layout follows it. Figures are the schedule as at the month's end
/// (or today, for the month running), with the payments recorded when the file is made.
/// </summary>
public sealed class RegIscoreFileService(ICapitraDbContext db, IWorkbookWriter writer, BusinessDay businessDay, ICurrentUser currentUser, IClock clock, Capitra.Application.Modules.Fin.FinCompanyService company)
{
    public static readonly string[] CfHeaders =
    [
        "National ID", "Customer name", "Finance number", "Product", "Start date", "Maturity date", "Financed amount", "Instalment", "Principal due",
        "Overdue amount", "Days late", "Status", "Last payment date"
    ];

    public static readonly string[] FactoringHeaders = ["Commercial registration", "Client name", "Facility", "Limit", "Used", "Overdue amount", "Days late", "Status"];

    public async Task<RegIscoreScreenDto> GetAsync(CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        var first = new DateOnly(today.Year, today.Month, 1);
        var months = Enumerable.Range(1, 12).Select(i => first.AddMonths(-i)).Prepend(first).ToList();
        var files = await db.Set<RegIscoreFile>().AsNoTracking().OrderByDescending(x => x.IscoreFileId)
            .Select(x => new RegIscoreFileDto(x.IscoreFileId, x.PeriodMonth, x.DueDate, x.FileName, x.ConsumerFinanceRows, x.FactoringRows, x.CreatedBy, x.CreatedAt))
            .ToListAsync(ct);
        return new(today, months, files);
    }

    public async Task<long> MakeAsync(DateOnly month, CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        var start = new DateOnly(month.Year, month.Month, 1);
        if (start > today) throw new BusinessRuleException("The month has not started yet.");
        var end = start.AddMonths(1).AddDays(-1);
        var asOf = end < today ? end : today;

        var cf = await ConsumerFinanceAsync(start, asOf, ct);
        var label = start.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var content = writer.Write(
        [
            new WorkbookSheet("Consumer finance", $"iScore monthly data · Consumer finance · {label} · as at {asOf:dd MMM yyyy}", CfHeaders, cf),
            new WorkbookSheet("Factoring", $"iScore monthly data · Factoring · {label}", FactoringHeaders, [])
        ], (await company.BrandAsync(ct))?.NameEn, MadeLine());
        var file = new RegIscoreFile
        {
            PeriodMonth = start,
            DueDate = start.AddMonths(1).AddDays(4),
            FileName = $"iScore-{start:yyyy-MM}.xlsx",
            FileBlob = content,
            ConsumerFinanceRows = cf.Count,
            FactoringRows = 0
        };
        db.Set<RegIscoreFile>().Add(file);
        await db.SaveChangesAsync(ct);
        return file.IscoreFileId;
    }

    public async Task<RegIscoreDownload> FileAsync(long iscoreFileId, CancellationToken ct)
    {
        var f = await db.Set<RegIscoreFile>().AsNoTracking().SingleOrDefaultAsync(x => x.IscoreFileId == iscoreFileId, ct)
            ?? throw new NotFoundException($"File {iscoreFileId} was not found.");
        return new(f.FileName, f.FileBlob);
    }

    /// <summary>
    /// Every consumer finance active at some point in the month: started on or before its end, and still active, or closed, cancelled or written
    /// off on or after its first day.
    /// </summary>
    private async Task<List<IReadOnlyList<object?>>> ConsumerFinanceAsync(DateOnly start, DateOnly asOf, CancellationToken ct)
    {
        string[] booked = ["ACTIVE", "CLOSED", "CANCELLED", "WRITTEN_OFF"];
        var startAt = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var loans = await (from l in db.Set<LndLoan>().AsNoTracking()
                           join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                           join p in db.Set<AdmProduct>().AsNoTracking() on l.ProductId equals p.ProductId
                           where l.LicenceCode == "CF" && booked.Contains(l.StatusCode) && l.DisbursementDate <= asOf
                           orderby l.LoanNumber
                           select new { l, c.NationalId, c.ClientName, p.ProductNameEn }).ToListAsync(ct);
        var ids = loans.Select(x => x.l.LoanId).ToList();
        // when a finance stopped being active (closed, cancelled or written off)
        var ended = await db.Set<LndLoanStatusHist>().AsNoTracking()
            .Where(h => ids.Contains(h.LoanId) && (h.ToStatusCode == "CLOSED" || h.ToStatusCode == "CANCELLED" || h.ToStatusCode == "WRITTEN_OFF"))
            .GroupBy(h => h.LoanId).Select(g => new { LoanId = g.Key, At = g.Max(h => h.CreatedAt) }).ToDictionaryAsync(x => x.LoanId, x => x.At, ct);
        var schedules = (await db.Set<LndInstallment>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToListAsync(ct)).ToLookup(x => x.LoanId);

        var rows = new List<IReadOnlyList<object?>>();
        foreach (var x in loans)
        {
            if (x.l.StatusCode != "ACTIVE" && ended.TryGetValue(x.l.LoanId, out var at) && at < startAt) continue;
            var s = schedules[x.l.LoanId].OrderBy(i => i.InstallmentNo).ToList();
            var open = x.l.StatusCode == "ACTIVE";
            var first = s.FirstOrDefault();
            var instalment = first is null ? 0 : first.PrincipalDueAmount + first.InterestDueAmount + first.ChargesDueAmount + first.InsuranceDueAmount;
            rows.Add(
            [
                x.NationalId, x.ClientName, x.l.LoanNumber, x.ProductNameEn, x.l.DisbursementDate, x.l.MaturityDate, x.l.PrincipalAmount, instalment,
                open ? s.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount) : 0m,
                open ? LndPrepayment.Dues(s, asOf) : 0m,
                open ? LndEod.DaysLate(s, asOf) : 0,
                Status(x.l.StatusCode),
                s.Where(i => i.PaidDate != null).Select(i => i.PaidDate).Max()
            ]);
        }
        return rows;
    }

    private static string Status(string code) => code switch
    {
        "ACTIVE" => "Active", "CLOSED" => "Closed", "CANCELLED" => "Cancelled", "WRITTEN_OFF" => "Written off", _ => code
    };

    /// <summary>The grey line under the title: who made the file and when (Cairo time).</summary>
    private string MadeLine()
    {
        var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var at = TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, cairo);
        return $"Made by {currentUser.UserName ?? "system"} on {at:dd MMM yyyy, HH:mm}";
    }
}
