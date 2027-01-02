using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Mtg;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The portfolio's value and what is left after the exclusions.</summary>
public sealed record MtgPortfolioValueDto(decimal FaceValue, decimal Outstanding, decimal ProposedPurchase, decimal ExpectedReturn, decimal Arrears,
    int Accounts, int Investors, int Excluded, int SelectedAccounts, decimal SelectedFaceValue, decimal SelectedOutstanding, decimal SelectedPaid);

/// <summary>The portfolio's rates and fees.</summary>
public sealed record MtgPortfolioTermsDto(int? TermMonths, decimal? CoveragePct, decimal? MarginPct, decimal ReservedPct, decimal PvRate, decimal LateFeeRate,
    decimal? AdminExpensePct, decimal? LegalFeePerUnit, decimal? ValuationFeePerUnit);

/// <summary>The board's decision and the portfolio's dates.</summary>
public sealed record MtgPortfolioDecisionDto(string? BoardDecision, string? BoardDecisionNo, DateOnly? BoardDecisionDate, DateTime? SubmittedAt, DateTime? ApprovedAt,
    string? RejectionReason, string? Comments);

/// <summary>One step of the Purchased Portfolio workflow: DONE (who, when), OPEN (waiting now, done from the Inbox) or LATER (not reached).</summary>
public sealed record MtgPortfolioStepDto(string StepCode, string StepName, string? Role, string? Route, string Status, string? Outcome, string? DoneBy, DateTime? DoneAt,
    DateTime? Since);

/// <summary>An investor of the portfolio with the totals of its contracts.</summary>
public sealed record MtgPortfolioInvestorDto(string Code, string Name, string? NameAr, string? NationalId, int Contracts, decimal ContractValue, decimal Paid,
    decimal Outstanding, string Decision, string Aml);

/// <summary>A contract (account) of the portfolio.</summary>
public sealed record MtgPortfolioAccountDto(string InvestorCode, string Investor, string UnitCode, string? UnitType, string? ContractNo, DateOnly? ContractDate,
    decimal ContractValue, decimal Paid, decimal Outstanding, decimal? Installment, int RegularMonths, decimal Arrears, string? Status, string Decision);

/// <summary>A change of the portfolio's status.</summary>
public sealed record MtgPortfolioHistoryDto(string? From, string To, DateTime At, string By, string? Comments);

/// <summary>The Portfolio screen: the portfolio, its figures, where its workflow stands, its investors, contracts and history.</summary>
public sealed record MtgPortfolioSummaryDto(long PortfolioId, long DeveloperId, string PortfolioNo, string StatusCode, string StatusName, string Developer,
    string Project, string? ProjectAr, string ProjectCode, string CurrencyCode, DateOnly RequestDate, bool WorkflowStarted, MtgPortfolioValueDto Value,
    MtgPortfolioTermsDto Terms, MtgPortfolioDecisionDto Decision, IReadOnlyList<MtgPortfolioStepDto> Steps, IReadOnlyList<MtgPortfolioInvestorDto> Investors,
    IReadOnlyList<MtgPortfolioAccountDto> Accounts, IReadOnlyList<MtgPortfolioHistoryDto> History, MtgDeveloperLimitDto DeveloperLimit);

/// <summary>
/// The Portfolio screen (Ahmed, 1 Jan 2027), CAPITRA's own in place of FINOVA's Portfolio Workspace (page 203), read only. The steps come from the
/// workflow's diagram in order, as the consumer finance steps strip: completed steps open their screen view only.
/// </summary>
public sealed class MtgPortfolioViewService(ICapitraDbContext db, MtgDeveloperService developers)
{
    public const string Done = "DONE";
    public const string Open = "OPEN";
    public const string Later = "LATER";

    public async Task<MtgPortfolioSummaryDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().FirstOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        var developer = await db.Set<MtgDeveloper>().AsNoTracking().Where(d => d.DeveloperId == p.DeveloperId).Select(d => d.LegalNameEn ?? d.LegalNameAr).FirstOrDefaultAsync(ct);
        var project = await db.Set<MtgProject>().AsNoTracking().Where(j => j.ProjectId == p.ProjectId)
            .Select(j => new { j.ProjectNameEn, j.ProjectNameAr, j.ProjectCode }).FirstOrDefaultAsync(ct);
        var status = await db.Set<MtgLkpPortfolioStatus>().AsNoTracking().Where(s => s.StatusCode == p.PortfolioStatusCode).Select(s => s.StatusNameEn).FirstOrDefaultAsync(ct);

        var rows = await (from a in db.Set<MtgPurchasedPortfolioAccount>().AsNoTracking()
                          join i in db.Set<MtgInvestor>() on a.InvestorId equals i.InvestorId
                          join u in db.Set<MtgProjectUnit>() on a.UnitId equals u.UnitId
                          where a.PortfolioId == portfolioId
                          select new { a, i.InvestorId, i.InvestorCode, i.FullNameEn, i.FullNameAr, i.NationalId, u.UnitCode, u.UnitTypeCode }).ToListAsync(ct);
        var aml = await db.Set<MtgAmlResult>().AsNoTracking().Where(r => r.PortfolioId == portfolioId && r.SubjectType == "INVESTOR")
            .OrderByDescending(r => r.AmlId).Select(r => new { r.SubjectId, r.ResultCode }).ToListAsync(ct);
        static bool Out(MtgPurchasedPortfolioAccount a) => a.DealDecisionCode == "EXCLUDED";

        var kept = rows.Where(r => !Out(r.a)).ToList();
        var stored = p.SelectedAccountCount != 0 || p.SelectedFaceValue != 0;
        var value = new MtgPortfolioValueDto(
            p.FaceValue != 0 ? p.FaceValue : rows.Sum(r => r.a.ContractValue), p.OutstandingValue != 0 ? p.OutstandingValue : rows.Sum(r => r.a.OutstandingValue),
            p.ProposedPurchaseValue, p.ExpectedReturnAmount, rows.Sum(r => r.a.ArrearsAmount), rows.Count, rows.Select(r => r.InvestorId).Distinct().Count(),
            rows.Count(r => Out(r.a)),
            stored ? p.SelectedAccountCount : kept.Count, stored ? p.SelectedFaceValue : kept.Sum(r => r.a.ContractValue),
            stored ? p.SelectedOutstandingValue : kept.Sum(r => r.a.OutstandingValue), stored ? p.SelectedPaidValue : kept.Sum(r => r.a.PaidValue));

        var investors = rows.GroupBy(r => r.InvestorId).Select(g =>
        {
            var first = g.First();
            var excluded = g.Count(r => Out(r.a));
            return new MtgPortfolioInvestorDto(first.InvestorCode, first.FullNameEn ?? first.FullNameAr, first.FullNameEn is null ? null : first.FullNameAr, first.NationalId,
                g.Count(), g.Sum(r => r.a.ContractValue), g.Sum(r => r.a.PaidValue), g.Sum(r => r.a.OutstandingValue),
                excluded == 0 ? "SELECTED" : excluded == g.Count() ? "EXCLUDED" : "MIXED",
                aml.FirstOrDefault(x => x.SubjectId == g.Key)?.ResultCode ?? "NOT_SCREENED");
        }).OrderByDescending(x => x.Outstanding).ThenBy(x => x.Code, StringComparer.Ordinal).ToList();

        var accounts = rows.OrderBy(r => r.InvestorCode, StringComparer.Ordinal).ThenBy(r => r.UnitCode, StringComparer.Ordinal)
            .Select(r => new MtgPortfolioAccountDto(r.InvestorCode, r.FullNameEn ?? r.FullNameAr, r.UnitCode, r.UnitTypeCode, r.a.SellerContractNo, r.a.ContractDate,
                r.a.ContractValue, r.a.PaidValue, r.a.OutstandingValue, r.a.InstallmentAmount, r.a.RegularPaymentMonths, r.a.ArrearsAmount, r.a.AccountStatus,
                r.a.DealDecisionCode ?? "SELECTED")).ToList();

        var history = await db.Set<MtgPurchasedPortfolioStatusHist>().AsNoTracking().Where(h => h.PortfolioId == portfolioId).OrderByDescending(h => h.ChangeAt)
            .Select(h => new MtgPortfolioHistoryDto(h.FromStatus, h.ToStatus, h.ChangeAt, h.ChangedBy, h.Comments)).ToListAsync(ct);

        return new(p.PortfolioId, p.DeveloperId, p.PortfolioNo, p.PortfolioStatusCode, status ?? p.PortfolioStatusCode, developer ?? string.Empty,
            project?.ProjectNameEn ?? project?.ProjectNameAr ?? string.Empty, project?.ProjectNameEn is null ? null : project.ProjectNameAr, project?.ProjectCode ?? string.Empty,
            p.CurrencyCode, p.RequestDate, p.WorkflowInstanceId is not null, value,
            new(p.TermMonths, p.CoveragePct, p.MarginPercentage, p.ReservedAmountPercent, p.PvRate, p.LateFeeRate, p.AdminExpensePercent, p.LegalFeePerUnit, p.ValuationFeePerUnit),
            new(p.BoardDecision, p.BoardDecisionNo, p.BoardDecisionDate, p.SubmittedAt, p.ApprovedAt, p.RejectionReason, p.Comments),
            await StepsAsync(p.WorkflowInstanceId, ct), investors, accounts, history, await developers.LimitOfAsync(p.DeveloperId, ct));
    }

    /// <summary>The workflow's human steps in the diagram's order, each DONE, OPEN or LATER.</summary>
    private async Task<IReadOnlyList<MtgPortfolioStepDto>> StepsAsync(long? instanceId, CancellationToken ct)
    {
        var xml = instanceId is { } run ? await WfeVersions.XmlOfInstanceAsync(db, run, ct)
            : await db.Set<WfeWorkflowDefinition>().AsNoTracking().Where(d => d.WorkflowCode == "PURCHASED_PORTFOLIO_WF").Select(d => (string?)d.BpmnXml).FirstOrDefaultAsync(ct);
        if (xml is null) return [];
        var done = await db.Set<WfeStepInstance>().AsNoTracking().Where(s => instanceId != null && s.WorkflowInstanceId == instanceId && s.StepCode != null)
            .OrderBy(s => s.StepInstanceId).Select(s => new { s.StepCode, s.StepStatus, s.EnteredAt, s.CompletedAt, s.CompletedBy, s.Outcome }).ToListAsync(ct);
        var list = new List<MtgPortfolioStepDto>();
        foreach (var e in BpmnModel.Elements(xml).Where(e => e.IsHumanTask && !string.IsNullOrEmpty(e.StepCode)))
        {
            var last = done.LastOrDefault(s => string.Equals(s.StepCode, e.StepCode, StringComparison.OrdinalIgnoreCase));
            var state = last is null ? Later : last.StepStatus == WfeRuntime.Completed ? Done : Open;
            list.Add(new(e.StepCode!, e.Name ?? e.StepCode!, e.Assignee, e.Route, state, state == Done ? last!.Outcome : null, state == Done ? last!.CompletedBy : null,
                state == Done ? last!.CompletedAt : null, state == Open ? last!.EnteredAt : null));
        }

        return list;
    }
}
