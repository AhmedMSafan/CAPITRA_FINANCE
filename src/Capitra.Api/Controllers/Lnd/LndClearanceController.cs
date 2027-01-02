using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>
/// A finance's final clearance (RFP 5.C.5; 22 Dec 2026): asked for here, approved or rejected in the Inbox; the letter prints once cleared.
/// Reading and printing need LND.LOAN.VIEW; asking LND.LOAN.EDIT.
/// </summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/clearance")]
public sealed class LndClearanceController(LndClearanceService clearance) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndClearanceDto> Get(long loanId, CancellationToken ct) => clearance.GetAsync(loanId, ct);

    [HttpPost]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<LndClearanceDto> Ask(long loanId, LndClearanceRequestDto dto, CancellationToken ct) => clearance.RequestAsync(loanId, dto, ct);

    [HttpPost("print")]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndClearancePrintDto> Print(long loanId, CancellationToken ct) => clearance.PrintAsync(loanId, ct);
}
