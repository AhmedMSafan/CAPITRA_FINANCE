using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>The Portfolio inquiries step of a purchased portfolio (2 Jan 2027), in place of FINOVA's page 210.</summary>
[ApiController]
[Route("api/mtg/portfolios/{portfolioId:long}/inquiries")]
public sealed class MtgInquiryController(MtgInquiryService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgInquiryScreenDto> Get(long portfolioId, CancellationToken cancellationToken) => service.GetAsync(portfolioId, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Add(long portfolioId, MtgInquiryRequest request, CancellationToken cancellationToken) => service.SaveAsync(portfolioId, null, request, cancellationToken);

    [HttpPut("{inquiryId:long}")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Update(long portfolioId, long inquiryId, MtgInquiryRequest request, CancellationToken cancellationToken) =>
        service.SaveAsync(portfolioId, inquiryId, request, cancellationToken);

    [HttpDelete("{inquiryId:long}")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Delete(long portfolioId, long inquiryId, CancellationToken cancellationToken) => service.DeleteAsync(portfolioId, inquiryId, cancellationToken);

    /// <summary>Excludes a contract from the deal (final).</summary>
    [HttpPost("exclude/{accountId:long}")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Exclude(long portfolioId, long accountId, CancellationToken cancellationToken) => service.ExcludeAsync(portfolioId, accountId, cancellationToken);

    /// <summary>Approves or rejects the step and completes the Portfolio Inquiry task.</summary>
    [HttpPost("complete")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long?> Complete(long portfolioId, MtgInquiryCompleteRequest request, CancellationToken cancellationToken) => service.CompleteAsync(portfolioId, request, cancellationToken);
}
