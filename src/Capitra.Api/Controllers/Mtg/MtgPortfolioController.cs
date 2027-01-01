using Capitra.Api.Security;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>The Portfolio screen and Load portfolio data (1 Jan 2027), in place of FINOVA's pages 203 and 208.</summary>
[ApiController]
public sealed class MtgPortfolioController(MtgPortfolioViewService view, MtgPortfolioImportService import) : ControllerBase
{
    private const long MaxWorkbookBytes = 20 * 1024 * 1024;

    [HttpGet("api/mtg/portfolios/{portfolioId:long}/summary")]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgPortfolioSummaryDto> Summary(long portfolioId, CancellationToken cancellationToken) => view.GetAsync(portfolioId, cancellationToken);

    [HttpGet("api/mtg/portfolios/{portfolioId:long}/import")]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgImportScreenDto> Import(long portfolioId, CancellationToken cancellationToken) => import.GetAsync(portfolioId, cancellationToken);

    /// <summary>Validates the seller workbook; nothing is imported.</summary>
    [HttpPost("api/mtg/portfolios/{portfolioId:long}/import/validate")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    [RequestSizeLimit(MaxWorkbookBytes + 1024 * 1024)]
    public async Task<MtgImportValidationDto> Validate(long portfolioId, IFormFile file, CancellationToken cancellationToken)
    {
        Check(file);
        await using var content = await ReadAsync(file, cancellationToken);
        return await import.ValidateAsync(portfolioId, file.FileName, content, cancellationToken);
    }

    /// <summary>Validates the workbook again, imports it and completes the Loading Excel Data task.</summary>
    [HttpPost("api/mtg/portfolios/{portfolioId:long}/import")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    [RequestSizeLimit(MaxWorkbookBytes + 1024 * 1024)]
    public async Task<MtgImportResultDto> ImportWorkbook(long portfolioId, IFormFile file, CancellationToken cancellationToken)
    {
        Check(file);
        await using var content = await ReadAsync(file, cancellationToken);
        return await import.ImportAsync(portfolioId, content, cancellationToken);
    }

    // the workbook is read from memory, as it is a zip that is read back and forth
    private static async Task<MemoryStream> ReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        content.Position = 0;
        return content;
    }

    private static void Check(IFormFile file)
    {
        if (file.Length == 0 || file.Length > MaxWorkbookBytes) throw BusinessValidationException.For("file", "The workbook is empty or larger than 20 MB.");
    }
}
