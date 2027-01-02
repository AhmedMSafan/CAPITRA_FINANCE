using Capitra.Api.Security;
using Capitra.Application.Modules.Gl.Sources;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Gl;

/// <summary>GL > Journal sources: where each GL entry comes from and whether it posts at once or waits for approval.</summary>
[ApiController]
[Route("api/gl/journal-sources")]
public sealed class GlJournalSourcesController(GlJournalSourcesService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Gl.SetupView)]
    public Task<IReadOnlyList<GlJournalSourceDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Gl.SetupEdit)]
    public Task<long> Add(GlJournalSourceFormDto dto, CancellationToken cancellationToken) => service.SaveAsync(null, dto, cancellationToken);

    [HttpPut("{sourceId:long}")]
    [HasPermission(Permissions.Gl.SetupEdit)]
    public Task<long> Update(long sourceId, GlJournalSourceFormDto dto, CancellationToken cancellationToken) => service.SaveAsync(sourceId, dto, cancellationToken);
}
