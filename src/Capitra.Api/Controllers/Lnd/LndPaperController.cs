using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>A consumer finance's commercial papers (21 Dec 2026). Reading needs LND.LOAN.VIEW; recording and handing back LND.LOAN.EDIT.</summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/papers")]
public sealed class LndPaperController(LndCommercialPaperService papers) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndPapersDto> Get(long loanId, CancellationToken ct) => papers.GetAsync(loanId, ct);

    [HttpPut]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public async Task<LndPapersDto> Save(long loanId, LndPapersSaveDto dto, CancellationToken ct)
    {
        await papers.SaveAsync(loanId, dto, ct);
        return await papers.GetAsync(loanId, ct);
    }

    [HttpPost("return")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public async Task<LndPapersDto> Return(long loanId, LndPapersReturnDto dto, CancellationToken ct)
    {
        await papers.ReturnAsync(loanId, dto, ct);
        return await papers.GetAsync(loanId, ct);
    }
}
