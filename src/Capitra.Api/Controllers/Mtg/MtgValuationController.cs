using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>The Portfolio valuation step of a purchased portfolio (2 Jan 2027), in place of FINOVA's page 401.</summary>
[ApiController]
[Route("api/mtg/portfolios/{portfolioId:long}/valuations")]
public sealed class MtgValuationController(MtgValuationService service) : ControllerBase
{
    private const long MaxReportBytes = 20 * 1024 * 1024;

    [HttpGet]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgValuationScreenDto> Get(long portfolioId, CancellationToken cancellationToken) => service.GetAsync(portfolioId, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long> Add(long portfolioId, MtgValuationRequest request, CancellationToken cancellationToken) => service.SaveAsync(portfolioId, null, request, cancellationToken);

    [HttpPut("{valuationId:long}")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long> Update(long portfolioId, long valuationId, MtgValuationRequest request, CancellationToken cancellationToken) =>
        service.SaveAsync(portfolioId, valuationId, request, cancellationToken);

    [HttpDelete("{valuationId:long}")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Delete(long portfolioId, long valuationId, CancellationToken cancellationToken) => service.DeleteAsync(portfolioId, valuationId, cancellationToken);

    /// <summary>Uploads the valuation's report (PDF, JPG or PNG).</summary>
    [HttpPost("{valuationId:long}/report")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    [RequestSizeLimit(MaxReportBytes + 1024 * 1024)]
    public async Task Upload(long portfolioId, long valuationId, IFormFile file, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        await service.UploadReportAsync(portfolioId, valuationId, file.FileName, file.ContentType, buffer.ToArray(), cancellationToken);
    }

    [HttpGet("{valuationId:long}/report")]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public async Task<IActionResult> Report(long portfolioId, long valuationId, CancellationToken cancellationToken)
    {
        var f = await service.ReportAsync(portfolioId, valuationId, cancellationToken);
        return File(f.Content, f.MimeType, f.FileName);
    }

    /// <summary>Completes the Portfolio Valuation task.</summary>
    [HttpPost("complete")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long?> Complete(long portfolioId, MtgValuationCompleteRequest request, CancellationToken cancellationToken) =>
        service.CompleteAsync(portfolioId, request.Comment, cancellationToken);
}

/// <summary>The comment of completing the valuation step.</summary>
public sealed record MtgValuationCompleteRequest(string? Comment);
