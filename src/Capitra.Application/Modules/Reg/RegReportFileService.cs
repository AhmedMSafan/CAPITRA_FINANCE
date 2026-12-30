using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Reg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Reg;

/// <summary>A report file made, for the list on its screen.</summary>
public sealed record RegReportFileDto(long ReportFileId, DateOnly PeriodStartDate, DateOnly PeriodEndDate, string FileName, string MadeBy, DateTime MadeAt);

/// <summary>A report's screen: its period (MONTH or QUARTER), the periods that can be made (the running one first) and the files already made.</summary>
public sealed record RegReportScreenDto(string ReportCode, string PeriodCode, DateOnly Today, IReadOnlyList<DateOnly> Periods, IReadOnlyList<RegReportFileDto> Files);

/// <summary>
/// Regulatory Reports › the FRA reports (Ahmed, 30 Dec 2026; RFP 6.E.3). Each report is an Excel file made for a period and kept.
/// FRA monthly operational activity: Activity (contracts, financed values, active finances and clients, a column per business line: Consumer
/// finance now, Factoring empty for now), Governorates (from the customer's governorate) and Payments (received in the month, by how they came in).
/// Credit limits granted are not in it: consumer finance gives no customer limits; they come with the Factoring column. Solvency indicators come
/// from the financial statements, outside the system.
/// </summary>
public sealed class RegReportFileService(ICapitraDbContext db, IWorkbookWriter writer, BusinessDay businessDay, ICurrentUser currentUser, IClock clock, Capitra.Application.Modules.Fin.FinCompanyService company, LndProvisionService provisions)
{
    public const string MonthlyActivity = "FRA_MONTHLY_ACTIVITY";
    /// <summary>FRA quarterly portfolio aging and provisions (30 Dec 2026): from the last provision run of the quarter.</summary>
    public const string QuarterlyAging = "FRA_QUARTERLY_AGING";
    private static readonly string[] Codes = [MonthlyActivity, QuarterlyAging];

    private static bool Quarterly(string code) => code == QuarterlyAging;
    private static readonly string[] Booked = ["ACTIVE", "CLOSED", "CANCELLED", "WRITTEN_OFF"];

    public async Task<RegReportScreenDto> GetAsync(string reportCode, CancellationToken ct)
    {
        Known(reportCode);
        var today = await businessDay.TodayAsync(ct);
        var q = Quarterly(reportCode);
        var first = PeriodStart(today, q);
        var step = q ? 3 : 1;
        var periods = Enumerable.Range(1, q ? 4 : 12).Select(i => first.AddMonths(-i * step)).Prepend(first).ToList();
        var files = await db.Set<RegReportFile>().AsNoTracking().Where(x => x.ReportCode == reportCode).OrderByDescending(x => x.ReportFileId)
            .Select(x => new RegReportFileDto(x.ReportFileId, x.PeriodStartDate, x.PeriodEndDate, x.FileName, x.CreatedBy, x.CreatedAt)).ToListAsync(ct);
        return new(reportCode, q ? "QUARTER" : "MONTH", today, periods, files);
    }

    public async Task<long> MakeAsync(string reportCode, DateOnly period, CancellationToken ct)
    {
        Known(reportCode);
        var today = await businessDay.TodayAsync(ct);
        var q = Quarterly(reportCode);
        var start = PeriodStart(period, q);
        if (start > today) throw new BusinessRuleException("The period has not started yet.");
        var end = start.AddMonths(q ? 3 : 1).AddDays(-1);
        var asOf = end < today ? end : today;
        var (sheets, name) = q
            ? (await QuarterlyAgingAsync(start, asOf, ct), $"FRA-quarterly-aging-{start.Year}-Q{(start.Month + 2) / 3}.xlsx")
            : (await MonthlyActivityAsync(start, asOf, ct), $"FRA-monthly-activity-{start:yyyy-MM}.xlsx");
        var content = writer.Write(sheets, (await company.BrandAsync(ct))?.NameEn, MadeLine());
        var file = new RegReportFile { ReportCode = reportCode, PeriodStartDate = start, PeriodEndDate = end, FileName = name, FileBlob = content };
        db.Set<RegReportFile>().Add(file);
        await db.SaveChangesAsync(ct);
        return file.ReportFileId;
    }

    public async Task<RegIscoreDownload> FileAsync(long reportFileId, CancellationToken ct)
    {
        var f = await db.Set<RegReportFile>().AsNoTracking().SingleOrDefaultAsync(x => x.ReportFileId == reportFileId, ct)
            ?? throw new NotFoundException($"File {reportFileId} was not found.");
        return new(f.FileName, f.FileBlob);
    }

    /// <summary>The first day of the month, or of the quarter, holding the day.</summary>
    private static DateOnly PeriodStart(DateOnly day, bool quarterly) => new(day.Year, quarterly ? (day.Month - 1) / 3 * 3 + 1 : day.Month, 1);

    /// <summary>
    /// The quarter's portfolio aging and provisions, from the last provision run in the quarter (Consumer Finance › Provisions): by bucket, by stage,
    /// and each finance. No run in the quarter: the file is not made.
    /// </summary>
    private async Task<IReadOnlyList<WorkbookSheet>> QuarterlyAgingAsync(DateOnly start, DateOnly asOf, CancellationToken ct)
    {
        var runs = await db.Set<LndProvisionRun>().AsNoTracking().Where(x => x.RunDate >= start && x.RunDate <= asOf)
            .OrderByDescending(x => x.RunDate).ThenByDescending(x => x.ProvisionRunId).Select(x => x.ProvisionRunId).ToListAsync(ct);
        if (runs.Count == 0)
            throw new BusinessRuleException("No provision run in this quarter: run the provisions first (Consumer Finance › Provisions).");
        var page = await provisions.PageAsync(runs[0], ct);
        var run = page.Run!;
        var label = $"Q{(start.Month + 2) / 3} {start.Year}";
        var title = $"Consumer finance · {label} · provision run of {run.RunDate:dd MMM yyyy}";
        return
        [
            new WorkbookSheet("Aging by bucket", $"Portfolio aging and provisions by bucket · {title}",
                ["Bucket", "Days late", "Provision rate %", "Finances", "Amount due", "Provision"],
                [.. page.Buckets.Select(b => (IReadOnlyList<object?>)[$"Bucket {b.BucketNo}", b.DaysLabel, b.RatePct, b.Count, b.BaseAmount, b.ProvisionAmount]),
                 ["Total", null, null, page.Buckets.Sum(b => b.Count), page.Buckets.Sum(b => b.BaseAmount), page.Buckets.Sum(b => b.ProvisionAmount)]]),
            new WorkbookSheet("Stages", $"Default classification by stage · {title}", ["Stage", "Days late", "Finances", "Amount due", "Provision"],
                [.. page.Stages.Select(x => (IReadOnlyList<object?>)[$"Stage {x.StageNo}", x.DaysLabel, x.Count, x.BaseAmount, x.ProvisionAmount])]),
            new WorkbookSheet("Finances", $"Each finance · {title}",
                ["Finance number", "Customer name", "Days late", "Stage", "Bucket", "Provision rate %", "Amount due", "Provision"],
                [.. page.Rows.Select(r => (IReadOnlyList<object?>)[r.LoanNumber, r.ClientName, r.DaysLate, r.StageNo, r.BucketNo, r.RatePct, r.BaseAmount, r.RequiredAmount])])
        ];
    }

    private static void Known(string code)
    {
        if (!Codes.Contains(code)) throw new NotFoundException($"Report {code} was not found.");
    }

    private async Task<IReadOnlyList<WorkbookSheet>> MonthlyActivityAsync(DateOnly start, DateOnly asOf, CancellationToken ct)
    {
        var endAt = asOf.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var loans = await (from l in db.Set<LndLoan>().AsNoTracking()
                           join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                           where l.LicenceCode == "CF" && Booked.Contains(l.StatusCode) && l.DisbursementDate <= asOf
                           select new { l.LoanId, l.ClientId, l.StatusCode, l.DisbursementDate, l.PrincipalAmount, c.Governorate }).ToListAsync(ct);
        var ids = loans.Select(x => x.LoanId).ToList();
        // when a finance stopped being active (closed, cancelled or written off)
        var ended = await db.Set<LndLoanStatusHist>().AsNoTracking()
            .Where(h => ids.Contains(h.LoanId) && (h.ToStatusCode == "CLOSED" || h.ToStatusCode == "CANCELLED" || h.ToStatusCode == "WRITTEN_OFF"))
            .GroupBy(h => h.LoanId).Select(g => new { LoanId = g.Key, At = g.Max(h => h.CreatedAt) }).ToDictionaryAsync(x => x.LoanId, x => x.At, ct);
        var principalDue = await db.Set<LndInstallment>().AsNoTracking().Where(x => ids.Contains(x.LoanId))
            .GroupBy(x => x.LoanId).Select(g => new { LoanId = g.Key, Due = g.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount) })
            .ToDictionaryAsync(x => x.LoanId, x => x.Due, ct);

        // active at the month's end: still active, or ended after it
        bool ActiveAtEnd(long loanId, string status) => status == "ACTIVE" || (ended.TryGetValue(loanId, out var at) && at >= endAt);
        var rows = loans.Select(x => new
        {
            x.ClientId, Governorate = string.IsNullOrWhiteSpace(x.Governorate) ? "Not recorded" : x.Governorate!,
            IsNew = x.DisbursementDate >= start, x.PrincipalAmount, IsActive = ActiveAtEnd(x.LoanId, x.StatusCode),
            Due = x.StatusCode == "ACTIVE" ? principalDue.GetValueOrDefault(x.LoanId) : 0m
        }).ToList();

        var label = start.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var activity = new WorkbookSheet("Activity", $"FRA monthly operational activity · {label} · as at {asOf:dd MMM yyyy}",
            ["Measure", "Consumer finance", "Factoring"],
            [
                ["New contracts in the month", rows.Count(x => x.IsNew), null],
                ["Financed amount of new contracts", rows.Where(x => x.IsNew).Sum(x => x.PrincipalAmount), null],
                ["Active finances at the month's end", rows.Count(x => x.IsActive), null],
                ["Active clients at the month's end", rows.Where(x => x.IsActive).Select(x => x.ClientId).Distinct().Count(), null],
                ["Principal due at the month's end", rows.Where(x => x.IsActive).Sum(x => x.Due), null]
            ]);
        var governorates = new WorkbookSheet("Governorates", $"Consumer finance by governorate · {label}",
            ["Governorate", "New contracts", "Financed amount of new contracts", "Active finances", "Active clients", "Principal due"],
            [.. rows.GroupBy(x => x.Governorate).OrderBy(g => g.Key).Select(g => (IReadOnlyList<object?>)
            [
                g.Key, g.Count(x => x.IsNew), g.Where(x => x.IsNew).Sum(x => x.PrincipalAmount), g.Count(x => x.IsActive),
                g.Where(x => x.IsActive).Select(x => x.ClientId).Distinct().Count(), g.Where(x => x.IsActive).Sum(x => x.Due)
            ])]);

        // the payments received in the month, by how they came in (not the reversed, rejected or still waiting for approval)
        string[] notCounted = ["REVERSED", "REJECTED", "PENDING", "CANCELLED"];
        var payments = await db.Set<ColRepaymentTransaction>().AsNoTracking()
            .Where(x => x.TransactionDate >= start && x.TransactionDate <= asOf && !notCounted.Contains(x.StatusCode) && !x.RepaymentNumber.StartsWith("PENDING-"))
            .GroupBy(x => x.RepaymentMethod).Select(g => new { Method = g.Key, Count = g.Count(), Amount = g.Sum(x => x.ReceiptAmount) }).ToListAsync(ct);
        var paid = new WorkbookSheet("Payments", $"Payments received · {label}", ["Received by", "Number", "Amount"],
            [.. payments.OrderBy(x => x.Method).Select(x => (IReadOnlyList<object?>)[Method(x.Method), x.Count, x.Amount])]);
        return [activity, governorates, paid];
    }

    private static string Method(string code) => code switch
    {
        "BANK_TRANSFER" => "Bank transfer", "CHEQUE" => "Cheque", "CASH" => "Cash", "MIXED" => "More than one way", _ => code
    };

    /// <summary>The grey line under the title: who made the file and when (Cairo time).</summary>
    private string MadeLine()
    {
        var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var at = TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, cairo);
        return $"Made by {currentUser.UserName ?? "system"} on {at:dd MMM yyyy, HH:mm}";
    }
}
