using Capitra.Api.Security;
using Capitra.Application.Modules.Gl.Balances;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Gl;

/// <summary>GL › Accounts Balance: the balance of every GL account of a ledger period.</summary>
[ApiController]
[Route("api/gl/account-balances")]
public sealed class GlAccountBalancesController(GlAccountBalancesService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Gl.JournalView)]
    public Task<GlAccountBalancesDto> Get([FromQuery] long? ledgerPeriodId, CancellationToken cancellationToken) =>
        service.GetAsync(ledgerPeriodId, cancellationToken);
}
