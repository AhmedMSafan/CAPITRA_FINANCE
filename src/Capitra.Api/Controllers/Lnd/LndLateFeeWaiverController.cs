using Capitra.Api.Security;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>
/// Waive late fees (22 Dec 2026), from Pay Customer Dues: asked for here, approved or rejected in the Inbox; a done waiver is reversed by a
/// Collections supervisor. Reading needs COLLECTION.VIEW; asking COLLECTION.EDIT.
/// </summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/late-fee-waivers")]
public sealed class LndLateFeeWaiverController(LndLateFeeWaiverService waivers) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Collection.View)]
    public Task<LndLateFeeWaiverViewDto> Get(long loanId, CancellationToken ct) => waivers.ViewAsync(loanId, ct);

    [HttpPost]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> Ask(long loanId, LndLateFeeWaiverRequestDto dto, CancellationToken ct) => new(await waivers.RequestAsync(loanId, dto, ct));

    [HttpPost("{waiverId:long}/reverse")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> Reverse(long loanId, long waiverId, LndLateFeeWaiverReverseDto dto, CancellationToken ct) =>
        new(await waivers.RequestReverseAsync(loanId, waiverId, dto, ct));
}
