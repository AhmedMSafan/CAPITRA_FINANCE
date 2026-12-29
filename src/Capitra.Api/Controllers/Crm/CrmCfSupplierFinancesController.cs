using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Crm;

/// <summary>Customer 360 › Consumer Finance Supplier: the finances paid to the supplier and what it owes back (29 Dec 2026).</summary>
[ApiController]
[Route("api/crm/clients/{clientId:long}/cf-supplier-finances")]
public sealed class CrmCfSupplierFinancesController(LndCfSupplierFinances book) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Crm.CfSupplierView)]
    public Task<LndCfSupplierBookDto> Get(long clientId, CancellationToken cancellationToken) => book.GetAsync(clientId, cancellationToken);
}
