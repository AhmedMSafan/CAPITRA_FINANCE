using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Reg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Reg;

/// <summary>A report file made, for the list on its screen.</summary>
public sealed record RegReportFileDto(long ReportFileId, DateOnly PeriodStartDate, DateOnly PeriodEndDate, string FileName, string MadeBy, DateTime MadeAt);

/// <summary>A report's screen: the months that can be made (this month first) and the files already made.</summary>
public sealed record RegReportScreenDto(string ReportCode, DateOnly Today, IReadOnlyList<DateOnly> Months, IReadOnlyList<RegReportFileDto> Files);

/// <summary>
/// Regulatory Reports › the FRA reports (Ahmed, 30 Dec 2026; RFP 6.E.3). Each report is an Excel file made for a period and kept.
/// FRA monthly operational activity: Activity (contracts, financed values, active finances and clients, a column per business line: Consumer
/// finance now, Factoring empty for now), Governorates (from the customer's governorate) and Payments (received in the month, by how they came in).
/// Credit limits granted are not in it: consumer finance gives no customer limits; they come with the Factoring column. Solvency indicators come
/// from the financial statements, outside the system.
/// </summary>
public sealed class RegReportFileService(ICapitraDbContext db, IWorkbookWriter writer, BusinessDay businessDay)
{
    public const string MonthlyActivity = "FRA_MONTHLY_ACTIVITY";
    private static readonly string[] Codes = [MonthlyActivity];
    private static readonly string[] Booked = ["ACTIVE", "CLOSED", "CANCELLED", "WRITTEN_OFF"];

    public async Task<RegReportScreenDto> GetAsync(string reportCode, CancellationToken ct)
    {
        Known(reportCode);
        var today = await businessDay.TodayAsync(ct);
        var first = new DateOnly(today.Year, today.Month, 1);
        var months = Enumerable.Range(1, 12).Select(i => first.AddMonths(-i)).Prepend(first).ToList();
        var files = await db.Set<RegReportFile>().AsNoTracking().Where(x => x.ReportCode == reportCode).OrderByDescending(x => x.ReportFileId)
            .Select(x => new RegReportFileDto(x.ReportFileId, x.PeriodStartDate, x.PeriodEndDate, x.FileName, x.CreatedBy, x.CreatedAt)).ToListAsync(ct);
        return new(reportCode, today, months, files);
    }

    public async Task<long> MakeAsync(string reportCode, DateOnly month, CancellationToken ct)
    {
        Known(reportCode);
        var today = await businessDay.TodayAsync(ct);
        var start = new DateOnly(month.Year, month.Month, 1);
        if (start > today) throw new BusinessRuleException("The month has not started yet.");
        var end = start.AddMonths(1).AddDays(-1);
        var asOf = end < today ? end : today;
        var content = writer.Write(await MonthlyActivityAsync(start, asOf, ct));
        var file = new RegReportFile
        {
            ReportCode = reportCode, PeriodStartDate = start, PeriodEndDate = end, FileName = $"FRA-monthly-activity-{start:yyyy-MM}.xlsx", FileBlob = content
        };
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
        var activity = new WorkbookSheet("Activity", $"FRA monthly operational activity · {label} · as at {asOf:yyyy-MM-dd}",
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
}
