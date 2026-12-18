using Capitra.Api.Security;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Collection;

/// <summary>
/// Collections Phase 3 (18 Dec 2026): assignment rules (Administration, ADM.SETTINGS; a change needs a second user), assigning automatically now
/// (COLLECTION.ASSIGN), field visits (planned by a supervisor, recorded by the collector), repossession of consumer finance goods and collector
/// performance.
/// </summary>
[ApiController]
[Route("api/collection/collections")]
public sealed class CollectionPhase3Controller(ColPhase3Service phase3) : ControllerBase
{
    [HttpGet("assignment-rules")]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<ColAssignRulesDto> Rules(CancellationToken cancellationToken) => phase3.RulesAsync(cancellationToken);

    [HttpPost("assignment-rules")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task<ColAssignRulesDto> SaveRule(ColAssignRuleSaveDto dto, CancellationToken cancellationToken) => phase3.SaveRuleAsync(dto, cancellationToken);

    [HttpPost("assignment-rules/{id:long}/decide")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task<ColAssignRulesDto> DecideRule(long id, ColDecisionDto dto, CancellationToken cancellationToken) => phase3.DecideRuleAsync(id, dto, cancellationToken);

    [HttpPost("auto-assign")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColMessageDto> AutoAssign(CancellationToken cancellationToken) => phase3.AutoAssignNowAsync(cancellationToken);

    [HttpGet("visits")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<ColVisitDto>> MyVisits(CancellationToken cancellationToken) => phase3.MyVisitsAsync(cancellationToken);

    [HttpGet("{loanId:long}/visits")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<ColVisitDto>> Visits(long loanId, CancellationToken cancellationToken) => phase3.VisitsOfAsync(loanId, cancellationToken);

    [HttpPost("{loanId:long}/visits")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColVisitDto> PlanVisit(long loanId, ColVisitPlanDto dto, CancellationToken cancellationToken) => phase3.PlanVisitAsync(loanId, dto, cancellationToken);

    [HttpPost("visits/{visitId:long}/result")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColVisitDto> RecordVisit(long visitId, ColVisitResultDto dto, CancellationToken cancellationToken) =>
        phase3.RecordVisitAsync(visitId, dto, cancellationToken);

    [HttpGet("{loanId:long}/repossession")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColRepossessionViewDto> Repossession(long loanId, CancellationToken cancellationToken) => phase3.RepossessionAsync(loanId, cancellationToken);

    [HttpPost("{loanId:long}/repossession")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColRepossessionViewDto> OpenRepossession(long loanId, ColRepossessionOpenDto dto, CancellationToken cancellationToken) =>
        phase3.OpenRepossessionAsync(loanId, dto, cancellationToken);

    [HttpPost("{loanId:long}/repossession/decide")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColRepossessionViewDto> DecideRepossession(long loanId, ColDecisionDto dto, CancellationToken cancellationToken) =>
        phase3.DecideRepossessionAsync(loanId, dto, cancellationToken);

    [HttpPost("{loanId:long}/repossession/taken")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColRepossessionViewDto> GoodsTaken(long loanId, ColRepossessionTakenDto dto, CancellationToken cancellationToken) =>
        phase3.GoodsTakenAsync(loanId, dto, cancellationToken);

    [HttpPost("{loanId:long}/repossession/sale")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColRepossessionViewDto> Sale(long loanId, ColRepossessionSaleDto dto, CancellationToken cancellationToken) =>
        phase3.SaleAsync(loanId, dto, cancellationToken);

    [HttpPost("{loanId:long}/repossession/sale/decide")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColRepossessionViewDto> DecideSale(long loanId, ColDecisionDto dto, CancellationToken cancellationToken) =>
        phase3.DecideSaleAsync(loanId, dto, cancellationToken);

    [HttpGet("performance")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColPerformanceDto> Performance([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        phase3.PerformanceAsync(from, to, cancellationToken);
}
