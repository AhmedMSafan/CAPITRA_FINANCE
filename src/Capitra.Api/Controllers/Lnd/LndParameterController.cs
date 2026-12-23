using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>
/// Retail Lending > Parameters. Reading needs LND.PARAMETERS.VIEW and asking for a value LND.PARAMETERS.EDIT. A value that needs a second user
/// is approved in the Inbox (approval type LND_PARAMETER_CHANGE, 21 Dec 2026).
/// </summary>
[ApiController]
[Route("api/lnd/parameters")]
public sealed class LndParameterController(LndParameterService parameters) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.ParametersView)]
    public Task<LndParametersPageDto> Get(CancellationToken cancellationToken) => Page(cancellationToken);

    /// <summary>Several values changed together, approved as one Inbox task (23 Dec 2026).</summary>
    [HttpPost("{scope}/group")]
    [HasPermission(Permissions.Lnd.ParametersEdit)]
    public async Task<LndParametersPageDto> RequestGroup(string scope, LndParameterGroupRequestDto dto, CancellationToken cancellationToken)
    {
        await parameters.RequestGroupAsync(scope, dto, cancellationToken);
        return await Page(cancellationToken);
    }

    [HttpPost("{code}/{scope}/request")]
    [HasPermission(Permissions.Lnd.ParametersEdit)]
    public async Task<LndParametersPageDto> RequestValue(string code, string scope, LndParameterRequestDto dto, CancellationToken cancellationToken)
    {
        await parameters.RequestAsync(code, scope, dto, cancellationToken);
        return await Page(cancellationToken);
    }

    /// <summary>The banned goods (for information, 21 Dec 2026): the Goods Categories page flags a category whose name holds one of them.</summary>
    [HttpGet("banned-goods")]
    [HasPermission(Permissions.Adm.LookupEdit)]
    public Task<IReadOnlyList<string>> BannedGoods([FromServices] LndLegalRules legal, CancellationToken cancellationToken) => legal.BannedGoodsAsync(cancellationToken);

    private Task<LndParametersPageDto> Page(CancellationToken cancellationToken) =>
        parameters.GetAsync(Has(Permissions.Lnd.ParametersEdit), Has(Permissions.Lnd.ParametersApprove), cancellationToken);

    private bool Has(string permission) => User.Claims.Any(c =>
        c.Type == Permissions.ClaimType && (c.Value == Permissions.All || string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase)));
}
