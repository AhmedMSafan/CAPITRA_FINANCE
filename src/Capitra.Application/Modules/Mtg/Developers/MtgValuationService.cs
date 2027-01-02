using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>A valuation of the portfolio's project or one of its units.</summary>
public sealed record MtgValuationDto(long ValuationId, string TypeCode, string TypeName, long? UnitId, string? UnitCode, string? ValuerName, string? ValuerRegistrationNo,
    DateOnly? ValuationDate, decimal? MarketValue, decimal? RecommendedValue, decimal? CompletionPct, string? FacilitiesStatus, long? ReportDocumentId,
    string? ReportName, string? ApprovedBy, DateOnly? ApprovedDate);

/// <summary>A choice of a list: a code or id and its name.</summary>
public sealed record MtgChoiceDto(string Value, string Name);

/// <summary>The Portfolio valuation screen: the portfolio, its Valuation task, the lists of the window and the valuations.</summary>
public sealed record MtgValuationScreenDto(long PortfolioId, long DeveloperId, string PortfolioNo, string Developer, string Project, string StatusCode, string StatusName,
    string CurrencyCode, decimal FaceValue, decimal Outstanding, long? TaskId, bool CanComplete, IReadOnlyList<MtgChoiceDto> Types, IReadOnlyList<MtgChoiceDto> Units,
    IReadOnlyList<MtgValuationDto> Valuations);

/// <summary>A valuation to add or change.</summary>
public sealed record MtgValuationRequest(string? TypeCode, long? UnitId, string? ValuerName, string? ValuerRegistrationNo, DateOnly? ValuationDate, decimal? MarketValue,
    decimal? RecommendedValue, decimal? CompletionPct, string? FacilitiesStatus, string? ApprovedBy, DateOnly? ApprovedDate);

/// <summary>A valuation report to download.</summary>
public sealed record MtgReportFile(string FileName, string MimeType, byte[] Content);

/// <summary>
/// Portfolio valuation (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 401, the fifth workflow step: the independent
/// valuations of the project or its units are recorded, each with its report (uploaded here and kept as the portfolio's VALUATION_REPORT document,
/// 2 Jan 2027: FINOVA picked it from the portfolio's documents), then the step is completed (at least one valuation). The rules are FINOVA's.
/// </summary>
public sealed class MtgValuationService(ICapitraDbContext db, MtgWorkflowSteps steps, ICurrentUser user, IClock clock)
{
    public const string ReportType = "VALUATION_REPORT";
    private const long MaxReportBytes = 20 * 1024 * 1024;
    private static readonly string[] ReportMimes = ["application/pdf", "image/jpeg", "image/png"];

    public async Task<MtgValuationScreenDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new
            {
                x.PortfolioId, x.DeveloperId, x.ProjectId, x.PortfolioNo, x.PortfolioStatusCode, x.WorkflowTaskId, x.WorkflowInstanceId, x.CurrencyCode, x.FaceValue, x.OutstandingValue,
                Developer = db.Set<MtgDeveloper>().Where(d => d.DeveloperId == x.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefault(),
                Project = db.Set<MtgProject>().Where(j => j.ProjectId == x.ProjectId).Select(j => j.ProjectNameEn ?? j.ProjectNameAr).FirstOrDefault(),
                Status = db.Set<MtgLkpPortfolioStatus>().Where(s => s.StatusCode == x.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");

        var types = await db.Set<MtgLkpValuationType>().AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.DisplaySeq ?? int.MaxValue).ThenBy(t => t.ValuationTypeCode)
            .Select(t => new MtgChoiceDto(t.ValuationTypeCode, t.ValuationNameEn)).ToListAsync(ct);
        var allTypes = await db.Set<MtgLkpValuationType>().AsNoTracking().ToDictionaryAsync(t => t.ValuationTypeCode, t => t.ValuationNameEn, ct);
        var units = await db.Set<MtgProjectUnit>().AsNoTracking().Where(u => u.ProjectId == p.ProjectId && u.IsActive).OrderBy(u => u.UnitCode)
            .Select(u => new { u.UnitId, u.UnitCode, u.UnitTypeCode }).ToListAsync(ct);
        var valuations = await (from v in db.Set<MtgValuation>().AsNoTracking()
                                join u in db.Set<MtgProjectUnit>() on v.UnitId equals u.UnitId into us
                                from u in us.DefaultIfEmpty()
                                join d in db.Set<MtgPurchasedPortfolioDocument>() on v.ReportDocumentId equals d.DocumentId into ds
                                from d in ds.DefaultIfEmpty()
                                where v.PortfolioId == portfolioId
                                orderby v.ValuationDate descending, v.ValuationId descending
                                select new { v, UnitCode = u == null ? null : u.UnitCode, Report = d == null ? null : d.FileName ?? d.DocumentNo }).ToListAsync(ct);

        var task = await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct);
        IReadOnlyList<string> actions = task is null ? [] : await steps.MyActionsAsync(task.TaskId, ct);
        return new(p.PortfolioId, p.DeveloperId, p.PortfolioNo, p.Developer ?? string.Empty, p.Project ?? string.Empty, p.PortfolioStatusCode, p.Status ?? p.PortfolioStatusCode,
            p.CurrencyCode, p.FaceValue, p.OutstandingValue, task?.TaskId, actions.Contains("COMPLETE") || actions.Contains("APPROVE"), types,
            [.. units.Select(u => new MtgChoiceDto(u.UnitId.ToString(System.Globalization.CultureInfo.InvariantCulture), u.UnitCode + (u.UnitTypeCode is null ? string.Empty : " · " + u.UnitTypeCode)))],
            [.. valuations.Select(x => new MtgValuationDto(x.v.ValuationId, x.v.ValuationTypeCode, allTypes.GetValueOrDefault(x.v.ValuationTypeCode) ?? x.v.ValuationTypeCode, x.v.UnitId,
                x.UnitCode, x.v.ValuerName, x.v.ValuerRegistrationNo, x.v.ValuationDate, x.v.MarketValue, x.v.RecommendedValue, x.v.ProjectCompletionPct, x.v.FacilitiesStatus,
                x.v.ReportDocumentId, x.Report, x.v.ApprovedBy, x.v.ApprovedDate))]);
    }

    /// <summary>Adds a valuation (valuationId null) or changes one. Returns its id.</summary>
    public async Task<long> SaveAsync(long portfolioId, long? valuationId, MtgValuationRequest r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var errors = new Dictionary<string, string[]>();
        var valuer = Trim(r.ValuerName);
        if (string.IsNullOrWhiteSpace(r.TypeCode)) errors["typeCode"] = ["Choose the valuation type."];
        if (valuer is null) errors["valuerName"] = ["Enter the valuer's name."];
        if (r.ValuationDate is null) errors["valuationDate"] = ["Enter the valuation date."];
        if (r.MarketValue is null or <= 0) errors["marketValue"] = ["The market value must be greater than zero."];
        if (r.RecommendedValue is < 0) errors["recommendedValue"] = ["The recommended value cannot be negative."];
        if (r.CompletionPct is < 0 or > 100) errors["completionPct"] = ["The project completion is between 0 and 100%."];
        var type = string.IsNullOrWhiteSpace(r.TypeCode) ? null
            : await db.Set<MtgLkpValuationType>().Where(t => t.ValuationTypeCode == r.TypeCode.Trim()).Select(t => t.ValuationTypeCode).FirstOrDefaultAsync(ct);
        if (!string.IsNullOrWhiteSpace(r.TypeCode) && type is null) errors["typeCode"] = ["Choose the valuation type."];
        var projectId = await db.Set<MtgPurchasedPortfolio>().Where(x => x.PortfolioId == portfolioId).Select(x => x.ProjectId).FirstAsync(ct);
        if (r.UnitId is not null && !await db.Set<MtgProjectUnit>().AnyAsync(u => u.UnitId == r.UnitId && u.ProjectId == projectId, ct))
            errors["unitId"] = ["The unit does not belong to this portfolio's project."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        MtgValuation row;
        if (valuationId is null)
        {
            row = new MtgValuation { PortfolioId = portfolioId, ProjectId = projectId };
            db.Set<MtgValuation>().Add(row);
        }
        else
        {
            row = await db.Set<MtgValuation>().FirstOrDefaultAsync(v => v.ValuationId == valuationId && v.PortfolioId == portfolioId, ct)
                ?? throw new NotFoundException("The valuation was not found.");
        }

        row.UnitId = r.UnitId;
        row.ValuationTypeCode = type!;
        row.ValuerName = valuer;
        row.ValuerRegistrationNo = Trim(r.ValuerRegistrationNo);
        row.ValuationDate = r.ValuationDate;
        row.MarketValue = r.MarketValue;
        row.RecommendedValue = r.RecommendedValue;
        row.ProjectCompletionPct = r.CompletionPct;
        row.FacilitiesStatus = Trim(r.FacilitiesStatus);
        row.ApprovedBy = Trim(r.ApprovedBy);
        row.ApprovedDate = r.ApprovedDate;
        await db.SaveChangesAsync(ct);
        return row.ValuationId;
    }

    /// <summary>Keeps the valuation's report as the portfolio's VALUATION_REPORT document (a new upload replaces the old one).</summary>
    public async Task UploadReportAsync(long portfolioId, long valuationId, string fileName, string mimeType, byte[] content, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        if (content.Length == 0 || content.Length > MaxReportBytes) throw BusinessValidationException.For("file", "The report is empty or larger than 20 MB.");
        if (!ReportMimes.Contains(mimeType)) throw BusinessValidationException.For("file", "The report is a PDF, JPG or PNG file.");
        var row = await db.Set<MtgValuation>().FirstOrDefaultAsync(v => v.ValuationId == valuationId && v.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException("The valuation was not found.");
        var old = row.ReportDocumentId is { } oldId ? await db.Set<MtgPurchasedPortfolioDocument>().FirstOrDefaultAsync(d => d.DocumentId == oldId && d.PortfolioId == portfolioId, ct) : null;
        var doc = new MtgPurchasedPortfolioDocument
        {
            PortfolioId = portfolioId,
            EntityType = "VALUATION",
            EntityId = valuationId,
            DocumentTypeCode = ReportType,
            FileName = Path.GetFileName(fileName),
            MimeType = mimeType,
            FileBlob = content,
            IssueDate = row.ValuationDate,
            DocumentStatus = "RECEIVED",
        };
        db.Set<MtgPurchasedPortfolioDocument>().Add(doc);
        await db.SaveChangesAsync(ct);
        row.ReportDocumentId = doc.DocumentId;
        if (old is not null) db.Set<MtgPurchasedPortfolioDocument>().Remove(old);
        await db.SaveChangesAsync(ct);
    }

    public async Task<MtgReportFile> ReportAsync(long portfolioId, long valuationId, CancellationToken ct)
    {
        var d = await (from v in db.Set<MtgValuation>().AsNoTracking()
                       join x in db.Set<MtgPurchasedPortfolioDocument>() on v.ReportDocumentId equals x.DocumentId
                       where v.ValuationId == valuationId && v.PortfolioId == portfolioId
                       select new { x.FileName, x.MimeType, x.FileBlob }).FirstOrDefaultAsync(ct);
        return d?.FileBlob is { } blob ? new(d.FileName ?? "valuation-report", d.MimeType ?? "application/octet-stream", blob)
            : throw new NotFoundException("This valuation has no report.");
    }

    public async Task DeleteAsync(long portfolioId, long valuationId, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var row = await db.Set<MtgValuation>().FirstOrDefaultAsync(v => v.ValuationId == valuationId && v.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException("The valuation was not found.");
        var doc = row.ReportDocumentId is { } id ? await db.Set<MtgPurchasedPortfolioDocument>().FirstOrDefaultAsync(d => d.DocumentId == id && d.PortfolioId == portfolioId, ct) : null;
        db.Set<MtgValuation>().Remove(row);
        await db.SaveChangesAsync(ct);
        if (doc is not null)
        {
            db.Set<MtgPurchasedPortfolioDocument>().Remove(doc);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Completes the valuation step (at least one valuation). Returns the next open task.</summary>
    public async Task<long?> CompleteAsync(long portfolioId, string? comment, CancellationToken ct)
    {
        comment = Trim(comment);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        if (!await db.Set<MtgValuation>().AnyAsync(v => v.PortfolioId == portfolioId, ct))
            throw new BusinessRuleException("Record at least one valuation before completing the valuation step.");
        var task = await OpenTaskAsync(portfolioId, ct);
        var actions = await steps.MyActionsAsync(task.TaskId, ct);
        if (!actions.Contains("COMPLETE") && !actions.Contains("APPROVE"))
            throw new BusinessRuleException("The Portfolio Valuation task is not in your inbox.");
        await steps.StartAsync(task, ct);
        var next = await steps.DecideAsync(task.TaskId, "COMPLETE", comment, ct);
        var p = await db.Set<MtgPurchasedPortfolio>().FirstAsync(x => x.PortfolioId == portfolioId, ct);
        var oldStatus = p.PortfolioStatusCode;
        var known = await db.Set<MtgLkpPortfolioStatus>().AnyAsync(s => s.StatusCode == "VALUATION_COMPLETED", ct);
        if (known) p.PortfolioStatusCode = "VALUATION_COMPLETED";
        p.WorkflowTaskId = next ?? p.WorkflowTaskId;
        if (known && oldStatus != "VALUATION_COMPLETED")
        {
            db.Set<MtgPurchasedPortfolioStatusHist>().Add(new MtgPurchasedPortfolioStatusHist
            {
                PortfolioId = portfolioId,
                FromStatus = oldStatus,
                ToStatus = "VALUATION_COMPLETED",
                ChangeAt = clock.UtcNow,
                ChangedBy = user.UserName ?? string.Empty,
                Comments = comment ?? "Valuation step completed.",
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return next;
    }

    // the portfolio's open Valuation task (its step code has VALUAT in it, else the task of page 401, as FINOVA looked it up)
    private async Task<MtgWorkflowSteps.StepTask?> TaskAsync(long portfolioId, long? preferred, long? instanceId, CancellationToken ct) =>
        instanceId is null ? null : await steps.OpenTaskAsync(portfolioId, "VALUAT", preferred, ct, like: true, page: 401);

    // changes are made only while the portfolio's Valuation task is open
    private async Task<MtgWorkflowSteps.StepTask> OpenTaskAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new { x.WorkflowTaskId, x.WorkflowInstanceId }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        return await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct)
            ?? throw new BusinessRuleException("The Portfolio Valuation step of this portfolio is not open.");
    }

    private static string? Trim(string? p) => string.IsNullOrWhiteSpace(p) ? null : p.Trim();
}
