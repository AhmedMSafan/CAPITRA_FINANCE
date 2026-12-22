using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>
/// A finance's hardship case (22 Dec 2026): asked for and changed here, approved or rejected in the Inbox. Reading needs LND.LOAN.VIEW; asking
/// LND.LOAN.EDIT.
/// </summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/hardship")]
public sealed class LndHardshipController(LndHardshipService hardship) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndHardshipDto> Get(long loanId, CancellationToken ct) => hardship.GetAsync(loanId, ct);

    [HttpPost]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<LndHardshipDto> Open(long loanId, LndHardshipOpenDto dto, CancellationToken ct) => hardship.OpenAsync(loanId, dto, ct);

    [HttpPost("change")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<LndHardshipDto> Change(long loanId, LndHardshipChangeDto dto, CancellationToken ct) => hardship.ChangeAsync(loanId, dto, ct);
}
