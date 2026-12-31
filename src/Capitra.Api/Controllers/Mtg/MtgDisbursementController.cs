using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>Purchased Portfolio › the Disbursement step in CAPITRA's own screen (31 Dec 2026): the calculation, the source of funds and Complete.</summary>
[ApiController]
[Route("api/mtg/portfolios/{portfolioId:long}/disbursement")]
public sealed class MtgDisbursementController(MtgPortfolioFundingService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgDisbursementScreenDto> Get(long portfolioId, [FromQuery] DateOnly? disbDate, [FromQuery] string? marginMode, CancellationToken cancellationToken) =>
        service.GetAsync(portfolioId, disbDate, marginMode, cancellationToken);

    [HttpPost("complete")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<MtgDisbursementResultDto> Complete(long portfolioId, MtgDisbursementCompleteDto dto, CancellationToken cancellationToken) =>
        service.CompleteAsync(portfolioId, dto, cancellationToken);
}
