using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>A contract of the portfolio as the AML review shows it: its investor's latest result and the deal decision.</summary>
public sealed record MtgAmlRowDto(long AccountId, long InvestorId, string InvestorCode, string Investor, string? InvestorAr, string? ContractNo, string? UnitCode,
    decimal ContractValue, decimal Paid, decimal Outstanding, string? Decision, string Aml);

/// <summary>One screening of the developer or an investor.</summary>
public sealed record MtgAmlCheckDto(string SubjectType, long SubjectId, string SubjectName, string CheckType, string Result, string? Risk, decimal? MatchScore,
    DateOnly ScreeningDate, string? ReferenceNo, string? Details);

/// <summary>
/// The AML review screen: the portfolio, its AML Review task, the developer's compliance in CRM (its customer, the Customer 360 badge), the
/// contracts and the screenings.
/// </summary>
public sealed record MtgAmlScreenDto(long PortfolioId, long DeveloperId, string PortfolioNo, string Developer, string Project, string StatusCode, string StatusName,
    long? TaskId, bool CanAccept, bool CanReject, long? DeveloperClientId, Crm.CrmBadgeDto DeveloperCompliance, IReadOnlyList<MtgAmlRowDto> Rows,
    IReadOnlyList<MtgAmlCheckDto> Checks);

/// <summary>A screening of an investor to record.</summary>
public sealed record MtgAmlCheckRequest(long SubjectId, string CheckType, string Result, string Risk, decimal? MatchScore, DateOnly? ScreeningDate,
    string? ReferenceNo, string? Details);

/// <summary>Include (SELECTED) or exclude (EXCLUDED) contracts from the deal.</summary>
public sealed record MtgAmlDecisionRequest(IReadOnlyList<long> AccountIds, string Decision);

/// <summary>Accept (ACCEPT) or reject (REJECT) the AML review, with the comment.</summary>
public sealed record MtgAmlCompleteRequest(string Action, string? Comment);

/// <summary>
/// The AML review (Ahmed, 1 Jan 2027), CAPITRA's own screen in place of FINOVA's page 209, the second workflow step: every investor is screened
/// (the developer is a CRM customer, screened there: its compliance must be Clear or Due for review), each contract is included or excluded,
/// then the review is accepted (the selected balances are kept on the portfolio) or rejected. The other rules are FINOVA's.
/// </summary>
public sealed class MtgAmlReviewService(ICapitraDbContext db, MtgWorkflowSteps steps, ICurrentUser user, IClock clock, Crm.CrmCustomer360Service crm)
{
    /// <summary>The CRM compliance statuses that let the review be accepted (Ahmed, 1 Jan 2027).</summary>
    private static readonly string[] CompliantCodes = ["CLEAR", "DUE"];
    public const string Developer = "DEVELOPER";
    public const string Investor = "INVESTOR";
    public const string NotScreened = "NOT_SCREENED";
    private const string StepCode = "AML_REVIEW";
    private static readonly string[] Types = ["AML_SCREENING", "PEP_SCREENING", "SANCTIONS_SCREENING", "ADVERSE_MEDIA"];
    private static readonly string[] Results = ["CLEAR", "POTENTIAL_MATCH", "CONFIRMED_MATCH", "REVIEW_REQUIRED"];
    private static readonly string[] Risks = ["LOW", "MEDIUM", "HIGH", "CRITICAL"];

    public async Task<MtgAmlScreenDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new
            {
                x.PortfolioId, x.DeveloperId, x.PortfolioNo, x.PortfolioStatusCode, x.WorkflowTaskId, x.WorkflowInstanceId,
                Developer = db.Set<MtgDeveloper>().Where(d => d.DeveloperId == x.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefault(),
                Project = db.Set<MtgProject>().Where(j => j.ProjectId == x.ProjectId).Select(j => j.ProjectNameEn ?? j.ProjectNameAr).FirstOrDefault(),
                Status = db.Set<MtgLkpPortfolioStatus>().Where(s => s.StatusCode == x.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");

        var checks = await db.Set<MtgAmlResult>().AsNoTracking().Where(a => a.PortfolioId == portfolioId).OrderByDescending(a => a.AmlId).ToListAsync(ct);
        var rows = await (from a in db.Set<MtgPurchasedPortfolioAccount>().AsNoTracking()
                          join i in db.Set<MtgInvestor>() on a.InvestorId equals i.InvestorId
                          join u in db.Set<MtgProjectUnit>() on a.UnitId equals u.UnitId into us
                          from u in us.DefaultIfEmpty()
                          where a.PortfolioId == portfolioId
                          orderby i.InvestorCode, a.PortfolioAccountId
                          select new { a, i.InvestorCode, i.FullNameEn, i.FullNameAr, UnitCode = u == null ? null : u.UnitCode }).ToListAsync(ct);
        string Latest(string type, long id) => checks.FirstOrDefault(c => c.SubjectType == type && c.SubjectId == id)?.ResultCode ?? NotScreened;
        var names = rows.GroupBy(r => r.a.InvestorId).ToDictionary(g => g.Key, g => g.First().FullNameEn ?? g.First().FullNameAr);

        var (clientId, compliance) = await DeveloperComplianceAsync(p.DeveloperId, ct);
        var task = p.WorkflowInstanceId is null ? null : await steps.OpenTaskAsync(portfolioId, StepCode, p.WorkflowTaskId, ct, page: 209);
        IReadOnlyList<string> actions = task is null ? [] : await steps.MyActionsAsync(task.TaskId, ct);
        return new(p.PortfolioId, p.DeveloperId, p.PortfolioNo, p.Developer ?? string.Empty, p.Project ?? string.Empty, p.PortfolioStatusCode, p.Status ?? p.PortfolioStatusCode,
            task?.TaskId, actions.Contains("APPROVE") || actions.Contains("COMPLETE"), actions.Contains("REJECT"), clientId, compliance,
            [.. rows.Select(r => new MtgAmlRowDto(r.a.PortfolioAccountId, r.a.InvestorId, r.InvestorCode, r.FullNameEn ?? r.FullNameAr, r.FullNameEn is null ? null : r.FullNameAr,
                r.a.SellerContractNo, r.UnitCode, r.a.ContractValue, r.a.PaidValue, r.a.OutstandingValue, r.a.DealDecisionCode, Latest(Investor, r.a.InvestorId)))],
            [.. checks.Select(c => new MtgAmlCheckDto(c.SubjectType, c.SubjectId,
                c.SubjectType == Developer ? p.Developer ?? string.Empty : names.GetValueOrDefault(c.SubjectId) ?? string.Empty,
                c.AmlTypeCode, c.ResultCode, c.RiskLevelCode, c.MatchScorePct, c.ScreeningDate, c.ReferenceNo, c.ResultDetails))]);
    }

    /// <summary>Records a screening of one of the portfolio's investors.</summary>
    public async Task AddCheckAsync(long portfolioId, MtgAmlCheckRequest r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var errors = new Dictionary<string, string[]>();
        if (!Types.Contains(r.CheckType)) errors["checkType"] = ["Choose the check type."];
        if (!Results.Contains(r.Result)) errors["result"] = ["Choose the result."];
        if (!Risks.Contains(r.Risk)) errors["risk"] = ["Choose the risk level."];
        if (r.MatchScore is < 0 or > 100) errors["matchScore"] = ["The match score is between 0 and 100."];
        if (r.ScreeningDate is null) errors["screeningDate"] = ["Enter the screening date."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        if (!await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId && a.InvestorId == r.SubjectId, ct))
            throw new BusinessRuleException("This investor is not in the portfolio.");
        db.Set<MtgAmlResult>().Add(new MtgAmlResult
        {
            PortfolioId = portfolioId,
            SubjectType = Investor,
            SubjectId = r.SubjectId,
            AmlTypeCode = r.CheckType,
            ScreeningDate = r.ScreeningDate!.Value,
            ReferenceNo = string.IsNullOrWhiteSpace(r.ReferenceNo) ? null : r.ReferenceNo.Trim(),
            ResultCode = r.Result,
            RiskLevelCode = r.Risk,
            MatchScorePct = r.MatchScore,
            ResultDetails = string.IsNullOrWhiteSpace(r.Details) ? null : r.Details.Trim(),
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Includes or excludes contracts of the portfolio.</summary>
    public async Task SetDecisionAsync(long portfolioId, MtgAmlDecisionRequest r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        if (r.Decision is not ("SELECTED" or "EXCLUDED")) throw new BusinessRuleException("The decision is Include or Exclude.");
        var accounts = await db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == portfolioId && r.AccountIds.Contains(a.PortfolioAccountId)).ToListAsync(ct);
        if (accounts.Count != r.AccountIds.Distinct().Count()) throw new BusinessRuleException("A contract was not found in this portfolio.");
        foreach (var a in accounts) a.DealDecisionCode = r.Decision;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Accepts or rejects the AML review and completes its task. Returns the next open task.</summary>
    public async Task<long?> CompleteAsync(long portfolioId, MtgAmlCompleteRequest r, CancellationToken ct)
    {
        var comment = r.Comment?.Trim();
        if (string.IsNullOrEmpty(comment)) throw BusinessValidationException.For("comment", "Enter a comment to accept or reject the review.");
        if (r.Action is not ("ACCEPT" or "REJECT")) throw new BusinessRuleException("The decision is Accept or Reject.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var task = await OpenTaskAsync(portfolioId, ct);
        var actions = await steps.MyActionsAsync(task.TaskId, ct);
        if (r.Action == "REJECT" ? !actions.Contains("REJECT") : !actions.Contains("APPROVE") && !actions.Contains("COMPLETE"))
            throw new BusinessRuleException("The AML Review task is not in your inbox, or this decision is not allowed at this step.");
        await steps.StartAsync(task, ct);
        var p = await db.Set<MtgPurchasedPortfolio>().FirstAsync(x => x.PortfolioId == portfolioId, ct);
        var oldStatus = p.PortfolioStatusCode;
        if (r.Action == "REJECT")
        {
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "REJECT", comment, ct);
            p.PortfolioStatusCode = "AML_REJECTED";
            p.RejectionReason = comment;
        }
        else
        {
            var (_, compliance) = await DeveloperComplianceAsync(p.DeveloperId, ct);
            if (!CompliantCodes.Contains(compliance.Code))
                throw new BusinessRuleException($"The developer's compliance in CRM is {compliance.Label}: " + string.Join(" ", compliance.Reasons));
            var accounts = db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == portfolioId);
            if (await accounts.Select(a => a.InvestorId).Distinct()
                    .AnyAsync(i => !db.Set<MtgAmlResult>().Any(a => a.PortfolioId == portfolioId && a.SubjectType == Investor && a.SubjectId == i), ct))
                throw new BusinessRuleException("Screen every investor first.");
            if (await accounts.AnyAsync(a => a.DealDecisionCode == null || (a.DealDecisionCode != "SELECTED" && a.DealDecisionCode != "EXCLUDED"), ct))
                throw new BusinessRuleException("Include or exclude every contract first.");
            var kept = await accounts.Where(a => a.DealDecisionCode == "SELECTED")
                .Select(a => new { a.ContractValue, a.OutstandingValue, a.PaidValue }).ToListAsync(ct);
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "APPROVE", comment, ct);
            p.SelectedAccountCount = kept.Count;
            p.SelectedFaceValue = kept.Sum(a => a.ContractValue);
            p.SelectedOutstandingValue = kept.Sum(a => a.OutstandingValue);
            p.SelectedPaidValue = kept.Sum(a => a.PaidValue);
            p.PortfolioStatusCode = "AML_ACCEPTED";
            p.RejectionReason = null;
        }

        db.Set<MtgPurchasedPortfolioStatusHist>().Add(new MtgPurchasedPortfolioStatusHist
        {
            PortfolioId = portfolioId,
            FromStatus = oldStatus,
            ToStatus = p.PortfolioStatusCode,
            ChangeAt = clock.UtcNow,
            ChangedBy = user.UserName ?? string.Empty,
            Comments = comment,
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return p.WorkflowTaskId;
    }

    // the developer's compliance badge of its CRM customer (Customer 360)
    private async Task<(long? ClientId, Crm.CrmBadgeDto Badge)> DeveloperComplianceAsync(long developerId, CancellationToken ct)
    {
        var clientId = await db.Set<MtgDeveloper>().AsNoTracking().Where(d => d.DeveloperId == developerId).Select(d => d.ClientId).FirstOrDefaultAsync(ct);
        return clientId is { } id
            ? (id, await crm.ComplianceBadgeAsync(id, ct))
            : (null, new Crm.CrmBadgeDto("NOT_LINKED", "Not linked", ["The developer is not linked to a CRM customer."]));
    }

    // changes are made only while the portfolio's AML Review task is open
    private async Task<MtgWorkflowSteps.StepTask> OpenTaskAsync(long portfolioId, CancellationToken ct)
    {
        var preferred = await db.Set<MtgPurchasedPortfolio>().Where(x => x.PortfolioId == portfolioId).Select(x => x.WorkflowTaskId).FirstOrDefaultAsync(ct);
        return await steps.OpenTaskAsync(portfolioId, StepCode, preferred, ct, page: 209)
            ?? throw new BusinessRuleException("The AML Review step of this portfolio is not open.");
    }
}
