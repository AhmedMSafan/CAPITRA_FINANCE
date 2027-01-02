using Capitra.Api.Security;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Wfe;

/// <summary>The maker-checker conflicts report (22 Dec 2026), read only; needs ADM.SETTINGS.VIEW.</summary>
[ApiController]
[Route("api/wfe/conflicts")]
public sealed class WfeConflictsController(WfeConflictsService conflicts) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<WfeConflictsDto> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => conflicts.GetAsync(from, to, ct);
}
