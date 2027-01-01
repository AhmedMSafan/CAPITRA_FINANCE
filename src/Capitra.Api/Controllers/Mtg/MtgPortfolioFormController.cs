using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>New purchased portfolios and their drafts (1 Jan 2027), opened from the Developer Workspace.</summary>
[ApiController]
public sealed class MtgPortfolioFormController(MtgPortfolioFormService service) : ControllerBase
{
    [HttpGet("api/mtg/portfolios/defaults")]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgPortfolioFormDto> Defaults(CancellationToken cancellationToken) => service.DefaultsAsync(cancellationToken);

    [HttpGet("api/mtg/portfolios/{portfolioId:long}/form")]
    [HasPermission(Permissions.Mtg.PortfolioView)]
    public Task<MtgPortfolioEditDto> Get(long portfolioId, CancellationToken cancellationToken) => service.GetAsync(portfolioId, cancellationToken);

    [HttpPost("api/mtg/developers/{developerId:long}/portfolios")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long> Create(long developerId, MtgPortfolioFormDto dto, CancellationToken cancellationToken) => service.CreateAsync(developerId, dto, cancellationToken);

    [HttpPut("api/mtg/portfolios/{portfolioId:long}/form")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Update(long portfolioId, MtgPortfolioFormDto dto, CancellationToken cancellationToken) => service.UpdateAsync(portfolioId, dto, cancellationToken);

    /// <summary>Start workflow (FINOVA page 201): the first task, Loading Excel Data, waits in the Inbox.</summary>
    [HttpPost("api/mtg/portfolios/{portfolioId:long}/start-workflow")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task<long?> StartWorkflow(long portfolioId, CancellationToken cancellationToken) => service.StartWorkflowAsync(portfolioId, cancellationToken);

    [HttpDelete("api/mtg/portfolios/{portfolioId:long}/form")]
    [HasPermission(Permissions.Mtg.PortfolioEdit)]
    public Task Delete(long portfolioId, CancellationToken cancellationToken) => service.DeleteAsync(portfolioId, cancellationToken);
}
