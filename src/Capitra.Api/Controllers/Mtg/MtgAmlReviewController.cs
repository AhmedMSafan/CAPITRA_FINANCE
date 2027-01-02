using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>The AML review of a purchased portfolio (1 Jan 2027), in place of FINOVA's page 209.</summary>
[ApiController]
[Route("api/mtg/portfolios/{portfolioId:long}/aml")]
public sealed class MtgAmlReviewController(MtgAmlReviewService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgAmlScreenDto> Get(long portfolioId, CancellationToken cancellationToken) => service.GetAsync(portfolioId, cancellationToken);

    /// <summary>Records a screening of the developer or an investor.</summary>
    [HttpPost("checks")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task AddCheck(long portfolioId, MtgAmlCheckRequest request, CancellationToken cancellationToken) => service.AddCheckAsync(portfolioId, request, cancellationToken);

    /// <summary>Includes or excludes contracts from the deal.</summary>
    [HttpPut("decisions")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task SetDecision(long portfolioId, MtgAmlDecisionRequest request, CancellationToken cancellationToken) => service.SetDecisionAsync(portfolioId, request, cancellationToken);

    /// <summary>Accepts or rejects the review and completes the AML Review task.</summary>
    [HttpPost("complete")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long?> Complete(long portfolioId, MtgAmlCompleteRequest request, CancellationToken cancellationToken) => service.CompleteAsync(portfolioId, request, cancellationToken);
}
