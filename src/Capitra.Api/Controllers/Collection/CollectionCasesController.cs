using Capitra.Api.Security;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Collection;

/// <summary>
/// Collections (Phase 1, 16 Dec 2026): the worklist of overdue finances, the customer collection page, contacts and promises to pay, assigning
/// collectors and the dashboard. Reading needs COLLECTION.VIEW, logging a contact COLLECTION.WORK, assigning COLLECTION.ASSIGN.
/// </summary>
[ApiController]
[Route("api/collection/collections")]
public sealed class CollectionCasesController(ColCollectionsService collections) : ControllerBase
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
}
