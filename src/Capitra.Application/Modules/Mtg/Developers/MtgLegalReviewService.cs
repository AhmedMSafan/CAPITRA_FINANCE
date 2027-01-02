using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The portfolio's legal review: the six checks, the findings and the sign-off.</summary>
public sealed record MtgLegalReviewDto(bool Ownership, bool BuildingLicense, bool Registration, bool Mortgage, bool EncumbranceFree, bool TitleDeed,
    string? Findings, string? Recommendation, string? ReviewedBy, DateOnly? ReviewDate, string? ApprovedBy, DateOnly? ApprovedDate);

/// <summary>A contract of the portfolio and its deal decision.</summary>
public sealed record MtgLegalRowDto(long AccountId, string InvestorCode, string Investor, string? InvestorAr, string? ContractNo, string? UnitCode,
    decimal ContractValue, decimal Outstanding, string? Decision);

/// <summary>The Legal review screen: the portfolio, its Legal Review task, the review as saved and the contracts.</summary>
public sealed record MtgLegalScreenDto(long PortfolioId, long DeveloperId, string PortfolioNo, string Developer, string Project, string StatusCode, string StatusName,
    long? TaskId, bool CanAccept, bool CanReject, string? UserName, MtgLegalReviewDto? Review, IReadOnlyList<MtgLegalRowDto> Rows);

/// <summary>Include (SELECTED) or exclude (EXCLUDED) a contract.</summary>
public sealed record MtgLegalDecisionRequest(long AccountId, string Decision);

/// <summary>Accept (ACCEPT) or reject (REJECT) the legal review, with an optional comment.</summary>
public sealed record MtgLegalCompleteRequest(string Action, string? Comment);

/// <summary>
/// The Legal review (Ahmed, 2 Jan 2027), CAPITRA's own screen in place of FINOVA's page 211, the fourth workflow step: the six legal checks,
/// the findings and the sign-off are saved, each contract is included or excluded, then the review is accepted (every check Yes, both dates
/// filled, every contract decided; the selected balances are kept on the portfolio) or rejected. The rules are FINOVA's.
/// </summary>
public sealed class MtgLegalReviewService(ICapitraDbContext db, MtgWorkflowSteps steps, ICurrentUser user, IClock clock)
{
    public async Task<MtgLegalScreenDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new
            {
                x.PortfolioId, x.DeveloperId, x.PortfolioNo, x.PortfolioStatusCode, x.WorkflowTaskId, x.WorkflowInstanceId,
                Developer = db.Set<MtgDeveloper>().Where(d => d.DeveloperId == x.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefault(),
                Project = db.Set<MtgProject>().Where(j => j.ProjectId == x.ProjectId).Select(j => j.ProjectNameEn ?? j.ProjectNameAr).FirstOrDefault(),
                Status = db.Set<MtgLkpPortfolioStatus>().Where(s => s.StatusCode == x.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        var lr = await LatestAsync(portfolioId, ct);
        var rows = await (from a in db.Set<MtgPurchasedPortfolioAccount>().AsNoTracking()
                          join i in db.Set<MtgInvestor>() on a.InvestorId equals i.InvestorId
                          join u in db.Set<MtgProjectUnit>() on a.UnitId equals u.UnitId into us
                          from u in us.DefaultIfEmpty()
                          where a.PortfolioId == portfolioId
                          orderby i.InvestorCode, a.PortfolioAccountId
                          select new MtgLegalRowDto(a.PortfolioAccountId, i.InvestorCode, i.FullNameEn ?? i.FullNameAr, i.FullNameEn == null ? null : i.FullNameAr,
                              a.SellerContractNo, u == null ? null : u.UnitCode, a.ContractValue, a.OutstandingValue, a.DealDecisionCode)).ToListAsync(ct);
        var task = await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct);
        IReadOnlyList<string> actions = task is null ? [] : await steps.MyActionsAsync(task.TaskId, ct);
        return new(p.PortfolioId, p.DeveloperId, p.PortfolioNo, p.Developer ?? string.Empty, p.Project ?? string.Empty, p.PortfolioStatusCode, p.Status ?? p.PortfolioStatusCode,
            task?.TaskId, actions.Contains("APPROVE") || actions.Contains("COMPLETE"), actions.Contains("REJECT"), user.UserName?.ToLowerInvariant(),
            lr is null ? null : new(lr.IsOwnershipVerified, lr.IsBuildingLicenseVerified, lr.IsRegistrationPossible, lr.IsMortgagePossible, lr.IsEncumbranceFree,
                lr.IsTitleDeedVerified, lr.LegalFindings, lr.LegalRecommendation, lr.ReviewedBy, lr.ReviewDate, lr.ApprovedBy, lr.ApprovedDate),
            rows);
    }

    /// <summary>Saves the six checks, the findings and the sign-off.</summary>
    public async Task SaveAsync(long portfolioId, MtgLegalReviewDto r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        var lr = await db.Set<MtgLegalReview>().Where(x => x.PortfolioId == portfolioId).OrderByDescending(x => x.LegalReviewId).FirstOrDefaultAsync(ct);
        if (lr is null)
        {
            lr = new MtgLegalReview { PortfolioId = portfolioId };
            db.Set<MtgLegalReview>().Add(lr);
        }

        lr.IsOwnershipVerified = r.Ownership;
        lr.IsBuildingLicenseVerified = r.BuildingLicense;
        lr.IsRegistrationPossible = r.Registration;
        lr.IsMortgagePossible = r.Mortgage;
        lr.IsEncumbranceFree = r.EncumbranceFree;
        lr.IsTitleDeedVerified = r.TitleDeed;
        lr.LegalFindings = Trim(r.Findings);
        lr.LegalRecommendation = Trim(r.Recommendation);
        lr.ReviewedBy = Trim(r.ReviewedBy);
        lr.ReviewDate = r.ReviewDate;
        lr.ApprovedBy = Trim(r.ApprovedBy);
        lr.ApprovedDate = r.ApprovedDate;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Includes or excludes a contract.</summary>
    public async Task SetDecisionAsync(long portfolioId, MtgLegalDecisionRequest r, CancellationToken ct)
    {
        await OpenTaskAsync(portfolioId, ct);
        if (r.Decision is not ("SELECTED" or "EXCLUDED")) throw new BusinessRuleException("The decision is Include or Exclude.");
        var account = await db.Set<MtgPurchasedPortfolioAccount>().FirstOrDefaultAsync(a => a.PortfolioAccountId == r.AccountId && a.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException("The contract was not found in this portfolio.");
        account.DealDecisionCode = r.Decision;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Accepts or rejects the legal review and completes its task. Returns the next open task.</summary>
    public async Task<long?> CompleteAsync(long portfolioId, MtgLegalCompleteRequest r, CancellationToken ct)
    {
        if (r.Action is not ("ACCEPT" or "REJECT")) throw new BusinessRuleException("The decision is Accept or Reject.");
        var comment = Trim(r.Comment);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var task = await OpenTaskAsync(portfolioId, ct);
        var actions = await steps.MyActionsAsync(task.TaskId, ct);
        if (r.Action == "REJECT" ? !actions.Contains("REJECT") : !actions.Contains("APPROVE") && !actions.Contains("COMPLETE"))
            throw new BusinessRuleException("The Legal Review task is not in your inbox, or this decision is not allowed at this step.");
        await steps.StartAsync(task, ct);
        var p = await db.Set<MtgPurchasedPortfolio>().FirstAsync(x => x.PortfolioId == portfolioId, ct);
        var oldStatus = p.PortfolioStatusCode;
        if (r.Action == "REJECT")
        {
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "REJECT", comment, ct);
            p.PortfolioStatusCode = "LEGAL_REVIEW_REJECTED";
        }
        else
        {
            var lr = await LatestAsync(portfolioId, ct);
            if (lr is null || !(lr.IsOwnershipVerified && lr.IsBuildingLicenseVerified && lr.IsRegistrationPossible && lr.IsMortgagePossible && lr.IsEncumbranceFree && lr.IsTitleDeedVerified)
                || lr.ReviewDate is null || lr.ApprovedDate is null)
                throw new BusinessRuleException("The legal review can be accepted once all six legal checks are verified and both the review date and the approval date are saved.");
            var accounts = db.Set<MtgPurchasedPortfolioAccount>().Where(a => a.PortfolioId == portfolioId);
            if (await accounts.AnyAsync(a => a.DealDecisionCode == null || (a.DealDecisionCode != "SELECTED" && a.DealDecisionCode != "EXCLUDED"), ct))
                throw new BusinessRuleException("Include or exclude every contract first.");
            var kept = await accounts.Where(a => a.DealDecisionCode == "SELECTED").Select(a => new { a.ContractValue, a.OutstandingValue, a.PaidValue }).ToListAsync(ct);
            p.WorkflowTaskId = await steps.DecideAsync(task.TaskId, "APPROVE", comment, ct);
            p.SelectedAccountCount = kept.Count;
            p.SelectedFaceValue = kept.Sum(a => a.ContractValue);
            p.SelectedOutstandingValue = kept.Sum(a => a.OutstandingValue);
            p.SelectedPaidValue = kept.Sum(a => a.PaidValue);
            p.PortfolioStatusCode = "LEGAL_REVIEW_ACCEPTED";
        }

        db.Set<MtgPurchasedPortfolioStatusHist>().Add(new MtgPurchasedPortfolioStatusHist
        {
            PortfolioId = portfolioId,
            FromStatus = oldStatus,
            ToStatus = p.PortfolioStatusCode,
            ChangeAt = clock.UtcNow,
            ChangedBy = user.UserName ?? string.Empty,
            Comments = comment ?? (r.Action == "REJECT" ? "Legal Review rejected." : "Legal Review accepted."),
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return p.WorkflowTaskId;
    }

    private Task<MtgLegalReview?> LatestAsync(long portfolioId, CancellationToken ct) =>
        db.Set<MtgLegalReview>().AsNoTracking().Where(x => x.PortfolioId == portfolioId).OrderByDescending(x => x.LegalReviewId).FirstOrDefaultAsync(ct);

    // the portfolio's open Legal Review task (its step code has LEGAL in it, as FINOVA looked it up)
    private async Task<MtgWorkflowSteps.StepTask?> TaskAsync(long portfolioId, long? preferred, long? instanceId, CancellationToken ct) =>
        instanceId is null ? null
        : await steps.OpenTaskAsync(portfolioId, "LEGAL", preferred, ct, like: true) ?? await steps.PageTaskAsync(portfolioId, 211, ct);

    // changes are made only while the portfolio's Legal Review task is open
    private async Task<MtgWorkflowSteps.StepTask> OpenTaskAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId)
            .Select(x => new { x.WorkflowTaskId, x.WorkflowInstanceId }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        return await TaskAsync(portfolioId, p.WorkflowTaskId, p.WorkflowInstanceId, ct)
            ?? throw new BusinessRuleException("The Legal Review step of this portfolio is not open.");
    }

    private static string? Trim(string? p) => string.IsNullOrWhiteSpace(p) ? null : p.Trim();
}
