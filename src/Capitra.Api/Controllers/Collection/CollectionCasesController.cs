using Capitra.Api.Security;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Collection;

/// <summary>
/// Collections (Phase 1, 16 Dec 2026): the worklist of overdue finances, the customer collection page, contacts and promises to pay, assigning
/// collectors and the dashboard; Phase 2 (17 Dec 2026): settlements and legal cases. Reading needs COLLECTION.VIEW, logging a contact and
/// proposing a settlement COLLECTION.WORK, assigning and keeping legal cases COLLECTION.ASSIGN; a settlement is approved from the Inbox task.
/// </summary>
[ApiController]
[Route("api/collection/collections")]
public sealed class CollectionCasesController(ColCollectionsService collections, ColSettlementService settlements, ColLegalService legal, ColPendingActions pending,
    ColReversalService reversals)
    : ControllerBase
{
    [HttpGet("worklist")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColWorklistDto> Worklist(CancellationToken cancellationToken) => collections.WorklistAsync(cancellationToken);

    [HttpGet("dashboard")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColDashboardDto> Dashboard(CancellationToken cancellationToken) => collections.DashboardAsync(cancellationToken);

    [HttpGet("{loanId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColCaseDto> Get(long loanId, CancellationToken cancellationToken) => collections.GetAsync(loanId, cancellationToken);

    [HttpPost("contacts")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColCaseDto> SaveContact(ColContactSaveDto dto, CancellationToken cancellationToken) =>
        collections.SaveContactAsync(dto, cancellationToken);

    [HttpPost("contacts/email")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColCaseDto> SendEmail(ColEmailSendDto dto, CancellationToken cancellationToken) =>
        collections.SendEmailAsync(dto, cancellationToken);

    [HttpPost("assign")]
    [HasPermission(Permissions.Collection.Assign)]
    public async Task<ColMessageDto> Assign(ColAssignDto dto, CancellationToken cancellationToken)
    {
        var n = await collections.AssignAsync(dto, cancellationToken);
        return new ColMessageDto(string.IsNullOrWhiteSpace(dto.CollectorUserName) ? $"{n} finance(s) unassigned." : $"{n} finance(s) assigned.");
    }

    // ---------------------------------------------------------------- settlements (Phase 2)

    [HttpGet("settlements")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<ColSettlementRowDto>> SettlementList(CancellationToken cancellationToken) => settlements.ListAsync(cancellationToken);

    [HttpGet("{loanId:long}/settlements")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColSettlementsDto> Settlements(long loanId, CancellationToken cancellationToken) => settlements.GetAsync(loanId, cancellationToken);

    [HttpPost("{loanId:long}/settlements")]
    [HasPermission(Permissions.Collection.Work)]
    public Task<ColSettlementsDto> Propose(long loanId, ColSettlementProposeDto dto, CancellationToken cancellationToken) =>
        settlements.ProposeAsync(loanId, dto, cancellationToken);

    // ---------------------------------------------------------------- legal cases (Phase 2)

    [HttpGet("{loanId:long}/legal")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColLegalDto> Legal(long loanId, CancellationToken cancellationToken) => legal.GetAsync(loanId, cancellationToken);

    [HttpPost("{loanId:long}/legal")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColLegalDto> SendToLegal(long loanId, ColLegalSendDto dto, CancellationToken cancellationToken) => legal.SendAsync(loanId, dto, cancellationToken);

    [HttpPut("{loanId:long}/legal/{caseId:long}")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColLegalDto> UpdateLegal(long loanId, long caseId, ColLegalUpdateDto dto, CancellationToken cancellationToken) =>
        legal.UpdateAsync(loanId, caseId, dto, cancellationToken);

    [HttpPost("{loanId:long}/legal/{caseId:long}/hearings")]
    [HasPermission(Permissions.Collection.Assign)]
    public Task<ColLegalDto> AddHearing(long loanId, long caseId, ColLegalHearingAddDto dto, CancellationToken cancellationToken) =>
        legal.AddHearingAsync(loanId, caseId, dto, cancellationToken);

    [HttpPost("{loanId:long}/legal/{caseId:long}/fees")]
    [HasPermission(Permissions.Collection.Assign)]
    public async Task<ColLegalDto> AddFee(long loanId, long caseId, ColLegalFeeAddDto dto, CancellationToken cancellationToken)
    {
        // through the Inbox when Collection Settings ask for approval (20 Dec 2026)
        if (!await pending.IsNeededAsync(ColPendingActions.LegalFee, cancellationToken)) return await legal.AddFeeAsync(loanId, caseId, dto, cancellationToken);
        var notice = await pending.WaitLegalFeeAsync(loanId, caseId, dto, cancellationToken);
        return await legal.GetAsync(loanId, cancellationToken) with { Notice = notice };
    }

    /// <summary>Reverse a legal fee (22 Dec 2026): waits for approval in the Inbox when Collection settings ask for it.</summary>
    [HttpPost("{loanId:long}/legal/fees/{feeId:long}/reverse")]
    [HasPermission(Permissions.Collection.Assign)]
    public async Task<ColLegalDto> ReverseFee(long loanId, long feeId, ColReverseDto dto, CancellationToken cancellationToken)
    {
        var notice = await reversals.RequestFeeAsync(feeId, dto, cancellationToken);
        return await legal.GetAsync(loanId, cancellationToken) with { Notice = notice };
    }
}
