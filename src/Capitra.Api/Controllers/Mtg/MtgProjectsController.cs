using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>A developer's projects (1 Jan 2027), opened from the Developer Workspace.</summary>
[ApiController]
public sealed class MtgProjectsController(MtgProjectService service) : ControllerBase
{
    [HttpGet("api/mtg/projects/{projectId:long}")]
    [HasPermission(Permissions.Mtg.MasterDataView)]
    public Task<MtgProjectFormDto> Get(long projectId, CancellationToken cancellationToken) => service.GetAsync(projectId, cancellationToken);

    [HttpPost("api/mtg/developers/{developerId:long}/projects")]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task<long> Create(long developerId, MtgProjectFormDto dto, CancellationToken cancellationToken) => service.CreateAsync(developerId, dto, cancellationToken);

    [HttpPut("api/mtg/projects/{projectId:long}")]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task Update(long projectId, MtgProjectFormDto dto, CancellationToken cancellationToken) => service.UpdateAsync(projectId, dto, cancellationToken);

    [HttpDelete("api/mtg/projects/{projectId:long}")]
    [HasPermission(Permissions.Mtg.MasterDataEdit)]
    public Task<bool> Delete(long projectId, CancellationToken cancellationToken) => service.DeleteAsync(projectId, cancellationToken);
}
