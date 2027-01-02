using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>An inquiry of the portfolio and its result.</summary>
public sealed record MtgInquiryDto(long InquiryId, string InquiryTypeCode, string InquiryType, string SubjectType, long? SubjectId, string? SubjectName,
    DateOnly? InquiryDate, string? ReferenceNo, string? Result, string? Risk, string? Details);

/// <summary>A contract of the portfolio with the inquiries on its investor.</summary>
public sealed record MtgInquiryRowDto(long AccountId, long InvestorId, string InvestorCode, string Investor, string? InvestorAr, string? ContractNo, string? UnitCode,
    decimal ContractValue, decimal Paid, decimal Outstanding, string Decision, int Inquiries, string? LastRisk);

/// <summary>An inquiry type of the reference list.</summary>
public sealed record MtgInquiryTypeDto(string Code, string Name, string? NameAr);

/// <summary>The Portfolio inquiries screen: the portfolio, its Portfolio Inquiry task, the inquiries and the contracts.</summary>
public sealed record MtgInquiryScreenDto(long PortfolioId, long DeveloperId, long ProjectId, string PortfolioNo, string Developer, string Project, string StatusCode,
    string StatusName, long? TaskId, bool CanApprove, bool CanReject, IReadOnlyList<MtgInquiryTypeDto> Types, IReadOnlyList<MtgInquiryDto> Inquiries,
    IReadOnlyList<MtgInquiryRowDto> Rows);

/// <summary>An inquiry to add or change.</summary>
public sealed record MtgInquiryRequest(string InquiryTypeCode, string SubjectType, long? SubjectId, DateOnly? InquiryDate, string? ReferenceNo, string? Result,
    string? Risk, string? Details);

/// <summary>Approve (APPROVE) or reject (REJECT) the inquiry step, with an optional comment.</summary>
public sealed record MtgInquiryCompleteRequest(string Action, string? Comment);

/// <summary>
/// Portfolio inquiries (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 210, the third workflow step (the investigation officer):
/// every inquiry and its result is recorded, investors' contracts can be excluded (an exclusion is final), then the step is approved (the selected
/// balances are kept on the portfolio) or rejected. The rules are FINOVA's.
/// </summary>
public sealed class MtgInquiryService(ICapitraDbContext db, MtgWorkflowSteps steps, ICurrentUser user, IClock clock)
{
    public const string Investor = "INVESTOR";
    private static readonly string[] Subjects = ["PORTFOLIO", "DEVELOPER", "PROJECT", Investor, "SIGNATORY", "GUARANTEE"];
    private static readonly string[] Risks = ["LOW", "MEDIUM", "HIGH", "CRITICAL"];

    public async Task<MtgInquiryScreenDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new
            {
                x.PortfolioId, x.DeveloperId, x.ProjectId, x.PortfolioNo, x.PortfolioStatusCode, x.WorkflowTaskId, x.WorkflowInstanceId,
                Developer = db.Set<MtgDeveloper>().Where(d => d.DeveloperId == x.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefault(),
                Project = db.Set<MtgProject>().Where(j => j.ProjectId == x.ProjectId).Select(j => j.ProjectNameEn ?? j.ProjectNameAr).FirstOrDefault(),
                Status = db.Set<MtgLkpPortfolioStatus>().Where(s => s.StatusCode == x.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");

        var types = await db.Set<MtgLkpInquiryType>().AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.DisplaySeq ?? int.MaxValue).ThenBy(t => t.InquiryNameEn)
            .Select(t => new MtgInquiryTypeDto(t.InquiryTypeCode, t.InquiryNameEn, t.InquiryNameAr)).ToListAsync(ct);
        var allTypes = await db.Set<MtgLkpInquiryType>().AsNoTracking().ToDictionaryAsync(t => t.InquiryTypeCode, t => t.InquiryNameEn, ct);
        var inquiries = await db.Set<MtgInquiryResult>().AsNoTracking().Where(i => i.PortfolioId == portfolioId).OrderByDescending(i => i.InquiryId).ToListAsync(ct);
        var rows = await (from a in db.Set<MtgPurchasedPortfolioAccount>().AsNoTracking()
                          join i in db.Set<MtgInvestor>() on a.InvestorId equals i.InvestorId
                          join u in db.Set<MtgProjectUnit>() on a.UnitId equals u.UnitId into us
                          from u in us.DefaultIfEmpty()
                          where a.PortfolioId == portfolioId
                          orderby i.InvestorCode, a.PortfolioAccountId
                          select new { a, i.InvestorCode, i.FullNameEn, i.FullNameAr, UnitCode = u == null ? null : u.UnitCode }).ToListAsync(ct);
        var investors = rows.GroupBy(r => r.a.InvestorId).ToDictionary(g => g.Key, g => g.First().FullNameEn ?? g.First().FullNameAr);

        string? Subject(MtgInquiryResult i) => i.SubjectType.ToUpperInvariant() switch
        {
            Investor => i.SubjectId is { } id ? investors.GetValueOrDefault(id) : null,
            "DEVELOPER" => p.Developer,
            "PROJECT" => p.Project,
            "PORTFOLIO" => p.PortfolioNo,
            _ => null,
        };
        var onInvestor = inquiries.Where(i => i.SubjectType.Equals(Investor, StringComparison.OrdinalIgnoreCase) && i.SubjectId is not null).ToList();

        var task = await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct);
        IReadOnlyList<string> actions = task is null ? [] : await steps.MyActionsAsync(task.TaskId, ct);
        return new(p.PortfolioId, p.DeveloperId, p.ProjectId, p.PortfolioNo, p.Developer ?? string.Empty, p.Project ?? string.Empty, p.PortfolioStatusCode,
            p.Status ?? p.PortfolioStatusCode, task?.TaskId, actions.Contains("APPROVE") || actions.Contains("COMPLETE"), actions.Contains("REJECT"), types,
            [.. inquiries.Select(i => new MtgInquiryDto(i.InquiryId, i.InquiryTypeCode, allTypes.GetValueOrDefault(i.InquiryTypeCode) ?? i.InquiryTypeCode, i.SubjectType.ToUpperInvariant(),
                i.SubjectId, Subject(i), i.InquiryDate, i.ReferenceNo, i.ResultCode, i.RiskLevelCode, i.ResultDetails))],
            [.. rows.Select(r =>
            {
                var mine = onInvestor.Where(i => i.SubjectId == r.a.InvestorId).ToList();
                return new MtgInquiryRowDto(r.a.PortfolioAccountId, r.a.InvestorId, r.InvestorCode, r.FullNameEn ?? r.FullNameAr, r.FullNameEn is null ? null : r.FullNameAr,
                    r.a.SellerContractNo, r.UnitCode, r.a.ContractValue, r.a.PaidValue, r.a.OutstandingValue, r.a.DealDecisionCode ?? "SELECTED", mine.Count,
                    mine.MaxBy(i => i.InquiryId)?.RiskLevelCode);
            })]);
    }

    /// <summary>Adds an inquiry (inquiryId null) or changes one.</summary>
    public async Task SaveAsync(long portfolioId, long? inquiryId, MtgInquiryRequest r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var subject = r.SubjectType?.Trim().ToUpperInvariant();
        var risk = string.IsNullOrWhiteSpace(r.Risk) ? null : r.Risk.Trim().ToUpperInvariant();
        var errors = new Dictionary<string, string[]>();
        var type = string.IsNullOrWhiteSpace(r.InquiryTypeCode) ? null
            : await db.Set<MtgLkpInquiryType>().Where(t => t.InquiryTypeCode == r.InquiryTypeCode.Trim()).Select(t => t.InquiryTypeCode).FirstOrDefaultAsync(ct);
        if (type is null) errors["inquiryTypeCode"] = ["Choose the inquiry type."];
        if (subject is null || !Subjects.Contains(subject)) errors["subjectType"] = ["Choose the subject."];
        if (subject == Investor && (r.SubjectId is null
                || !await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId && a.InvestorId == r.SubjectId, ct)))
            errors["subjectId"] = ["Choose the investor for this inquiry."];
        // an excluded investor is not checked any more (Ahmed, 2 Jan 2027): a new inquiry needs one of its contracts still included
        else if (subject == Investor && inquiryId is null
                 && !await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId && a.InvestorId == r.SubjectId && a.DealDecisionCode != "EXCLUDED", ct))
            errors["subjectId"] = ["This investor is excluded from the deal."];
        if (risk is not null && !Risks.Contains(risk)) errors["risk"] = ["Choose the risk level."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        MtgInquiryResult row;
        if (inquiryId is null)
        {
            row = new MtgInquiryResult { PortfolioId = portfolioId };
            db.Set<MtgInquiryResult>().Add(row);
        }
        else
        {
            row = await db.Set<MtgInquiryResult>().FirstOrDefaultAsync(i => i.InquiryId == inquiryId && i.PortfolioId == portfolioId, ct)
                ?? throw new NotFoundException("The inquiry was not found.");
        }

        var portfolio = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new { x.DeveloperId, x.ProjectId }).FirstAsync(ct);
        row.SubjectType = subject!;
        // the subject's id: the investor chosen, else the portfolio's own developer, project or the portfolio
        row.SubjectId = subject switch
        {
            Investor => r.SubjectId,
            "DEVELOPER" => portfolio.DeveloperId,
            "PROJECT" => portfolio.ProjectId,
            "PORTFOLIO" => portfolioId,
            _ => r.SubjectId,
        };
        row.InquiryTypeCode = type!;
        row.InquiryDate = r.InquiryDate;
        row.ReferenceNo = Trim(r.ReferenceNo);
        row.ResultCode = Trim(r.Result);
        row.RiskLevelCode = risk;
        row.ResultDetails = Trim(r.Details);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long portfolioId, long inquiryId, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var row = await db.Set<MtgInquiryResult>().FirstOrDefaultAsync(i => i.InquiryId == inquiryId && i.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException("The inquiry was not found.");
        db.Set<MtgInquiryResult>().Remove(row);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Excludes a contract from the deal; as in FINOVA an exclusion is final.</summary>
    public async Task ExcludeAsync(long portfolioId, long accountId, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var account = await db.Set<MtgPurchasedPortfolioAccount>().FirstOrDefaultAsync(a => a.PortfolioAccountId == accountId && a.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException("The contract was not found in this portfolio.");
        account.DealDecisionCode = "EXCLUDED";
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Approves or rejects the inquiry step and completes its task. Returns the next open task.</summary>
    public async Task<long?> CompleteAsync(long portfolioId, MtgInquiryCompleteRequest r, CancellationToken ct)
    {
        if (r.Action is not ("APPROVE" or "REJECT")) throw new BusinessRuleException("The decision is Approve or Reject.");
        var comment = Trim(r.Comment);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var task = await OpenTaskAsync(portfolioId, ct);
        var actions = await steps.MyActionsAsync(task.TaskId, ct);
        if (r.Action == "REJECT" ? !actions.Contains("REJECT") : !actions.Contains("APPROVE") && !actions.Contains("COMPLETE"))
            throw new BusinessRuleException("The Portfolio Inquiry task is not in your inbox, or this decision is not allowed at this step.");
        await steps.StartAsync(task, ct);
        var p = await db.Set<MtgPurchasedPortfolio>().FirstAsync(x => x.PortfolioId == portfolioId, ct);
        var oldStatus = p.PortfolioStatusCode;
        if (r.Action == "REJECT")
        {
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "REJECT", comment, ct);
            p.PortfolioStatusCode = "INQUIRY_REJECTED";
        }
        else
        {
            var kept = await db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == portfolioId && a.DealDecisionCode == "SELECTED")
                .Select(a => new { a.ContractValue, a.OutstandingValue, a.PaidValue }).ToListAsync(ct);
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "APPROVE", comment, ct);
            p.SelectedAccountCount = kept.Count;
            p.SelectedFaceValue = kept.Sum(a => a.ContractValue);
            p.SelectedOutstandingValue = kept.Sum(a => a.OutstandingValue);
            p.SelectedPaidValue = kept.Sum(a => a.PaidValue);
            p.PortfolioStatusCode = "INQUIRY_ACCEPTED";
        }

        db.Set<MtgPurchasedPortfolioStatusHist>().Add(new MtgPurchasedPortfolioStatusHist
        {
            PortfolioId = portfolioId,
            FromStatus = oldStatus,
            ToStatus = p.PortfolioStatusCode,
            ChangeAt = clock.UtcNow,
            ChangedBy = user.UserName ?? string.Empty,
            Comments = comment ?? (r.Action == "REJECT" ? "Portfolio Inquiry rejected." : "Portfolio Inquiry workflow task completed."),
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return p.WorkflowTaskId;
    }

    // the portfolio's open Portfolio Inquiry task (its step code has INQUIR in it, as FINOVA looked it up)
    private async Task<MtgWorkflowSteps.StepTask?> TaskAsync(long portfolioId, long? preferred, long? instanceId, CancellationToken ct) =>
        instanceId is null ? null
        : await steps.OpenTaskAsync(portfolioId, "INQUIR", preferred, ct, like: true) ?? await steps.PageTaskAsync(portfolioId, 210, ct);

    // changes are made only while the portfolio's Portfolio Inquiry task is open
    private async Task<MtgWorkflowSteps.StepTask> OpenTaskAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new { x.WorkflowTaskId, x.WorkflowInstanceId }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        return await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct)
            ?? throw new BusinessRuleException("The Portfolio Inquiry step of this portfolio is not open.");
    }

    private static string? Trim(string? p) => string.IsNullOrWhiteSpace(p) ? null : p.Trim();
}
