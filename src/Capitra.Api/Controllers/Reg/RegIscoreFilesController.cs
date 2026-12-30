using Capitra.Api.Security;
using Capitra.Application.Modules.Reg;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Reg;

/// <summary>Regulatory Reports › iScore monthly data file (30 Dec 2026, RFP 6.E.2).</summary>
[ApiController]
[Route("api/reg/iscore-files")]
public sealed class RegIscoreFilesController(RegIscoreFileService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Reg.View)]
    public Task<RegIscoreScreenDto> Get(CancellationToken cancellationToken) => service.GetAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Reg.Make)]
    public Task<long> Make([FromQuery] DateOnly month, CancellationToken cancellationToken) => service.MakeAsync(month, cancellationToken);

    [HttpGet("{iscoreFileId:long}/file")]
    [HasPermission(Permissions.Reg.View)]
    public async Task<IActionResult> Download(long iscoreFileId, CancellationToken cancellationToken)
    {
        var f = await service.FileAsync(iscoreFileId, cancellationToken);
        return File(f.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", f.FileName);
    }
}
