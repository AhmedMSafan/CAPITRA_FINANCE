using Capitra.Api.Security;
using Capitra.Application.Modules.Reg;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Reg;

/// <summary>Regulatory Reports › the FRA reports (30 Dec 2026, RFP 6.E.3).</summary>
[ApiController]
[Route("api/reg/reports")]
public sealed class RegReportFilesController(RegReportFileService service) : ControllerBase
{
    [HttpGet("{reportCode}")]
    [HasPermission(Permissions.Reg.View)]
    public Task<RegReportScreenDto> Get(string reportCode, CancellationToken cancellationToken) => service.GetAsync(reportCode, cancellationToken);

    [HttpPost("{reportCode}")]
    [HasPermission(Permissions.Reg.Make)]
    public Task<long> Make(string reportCode, [FromQuery] DateOnly period, CancellationToken cancellationToken) => service.MakeAsync(reportCode, period, cancellationToken);

    [HttpGet("files/{reportFileId:long}")]
    [HasPermission(Permissions.Reg.View)]
    public async Task<IActionResult> Download(long reportFileId, CancellationToken cancellationToken)
    {
        var f = await service.FileAsync(reportFileId, cancellationToken);
        return File(f.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", f.FileName);
    }
}
