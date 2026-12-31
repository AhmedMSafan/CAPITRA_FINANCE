using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>Purchased Portfolio › Real Estate Developers (31 Dec 2026): the list, a developer's page, its details and its limit.</summary>
[ApiController]
[Route("api/mtg/developers")]
public sealed class MtgDevelopersController(MtgDeveloperService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Mtg.MasterDataView)]
    public Task<IReadOnlyList<MtgDeveloperRowDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpGet("{developerId:long}")]
    [HasPermission(Permissions.Mtg.MasterDataView)]
    public Task<MtgDeveloperDto> Get(long developerId, CancellationToken cancellationToken) => service.GetAsync(developerId, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task<long> Create(MtgDeveloperSaveDto dto, CancellationToken cancellationToken) => service.SaveAsync(null, dto, cancellationToken);

    [HttpPut("{developerId:long}")]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task<long> Update(long developerId, MtgDeveloperSaveDto dto, CancellationToken cancellationToken) => service.SaveAsync(developerId, dto, cancellationToken);

    [HttpPost("{developerId:long}/limit")]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task RequestLimit(long developerId, MtgDeveloperLimitRequestDto dto, CancellationToken cancellationToken) =>
        service.RequestLimitAsync(developerId, dto, cancellationToken);
}
