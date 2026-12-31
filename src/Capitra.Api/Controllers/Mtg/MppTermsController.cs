using Capitra.Api.Security;
using Capitra.Application.Modules.Mtg.Developers;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Mtg;

/// <summary>Administration › Mortgage › Portfolio Purchasing Terms (31 Dec 2026): the rates in force and new rates sent for approval.</summary>
[ApiController]
[Route("api/mtg/portfolio-purchasing-terms")]
public sealed class MppTermsController(MppTermsService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Adm.ProductView)]
    public Task<MppTermsDto> Get(CancellationToken cancellationToken) => service.GetAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Adm.ProductEdit)]
    public Task<MppTermsDto> Send(MppTermsRequestDto dto, CancellationToken cancellationToken) => service.RequestAsync(dto, cancellationToken);
}
