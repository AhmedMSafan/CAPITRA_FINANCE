using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>The Legal review step of a purchased portfolio (2 Jan 2027), in place of FINOVA's page 211.</summary>
[ApiController]
[Route("api/mtg/portfolios/{portfolioId:long}/legal")]
public sealed class MtgLegalReviewController(MtgLegalReviewService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgLegalScreenDto> Get(long portfolioId, CancellationToken cancellationToken) => service.GetAsync(portfolioId, cancellationToken);

    /// <summary>Saves the six checks, the findings and the sign-off.</summary>
    [HttpPut]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Save(long portfolioId, MtgLegalReviewDto request, CancellationToken cancellationToken) => service.SaveAsync(portfolioId, request, cancellationToken);

    /// <summary>Includes or excludes a contract.</summary>
    [HttpPut("decision")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task SetDecision(long portfolioId, MtgLegalDecisionRequest request, CancellationToken cancellationToken) => service.SetDecisionAsync(portfolioId, request, cancellationToken);

    /// <summary>Accepts or rejects the review and completes the Legal Review task.</summary>
    [HttpPost("complete")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long?> Complete(long portfolioId, MtgLegalCompleteRequest request, CancellationToken cancellationToken) => service.CompleteAsync(portfolioId, request, cancellationToken);
}
