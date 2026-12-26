using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>Provisions (22 Dec 2026): the runs and the written-off finances need LND.LOAN.VIEW; running now LND.LOAN.EDIT.</summary>
[ApiController]
[Route("api/lnd/provisions")]
public sealed class LndProvisionController(LndProvisionService provisions) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndProvisionPageDto> Get([FromQuery] long? runId, CancellationToken ct) => provisions.PageAsync(runId, ct);

    [HttpGet("loan/{loanId:long}")]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndLoanProvisionDto> Loan(long loanId, CancellationToken ct) => provisions.LoanAsync(loanId, ct);

    [HttpPost("run")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<LndProvisionRunDto> Run(CancellationToken ct) => provisions.RunNowAsync(ct);
}
