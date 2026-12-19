using Capitra.Api.Security;
using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Wfe;

/// <summary>
/// The generic approval (Ahmed, 19 Dec 2026): the approval screen opened from the Inbox, and the approval types on the Approvals tab of a
/// module's settings card.
/// </summary>
[ApiController]
[Route("api/wfe/approvals")]
public sealed class WfeApprovalsController(WfeApprovals approvals) : ControllerBase
{
    [HttpGet("{inboxId:long}")]
    public Task<WfeApprovalScreenDto> Screen(long inboxId, CancellationToken cancellationToken) => approvals.ScreenAsync(inboxId, cancellationToken);

    [HttpPost("{inboxId:long}/decide")]
    public async Task<IActionResult> Decide(long inboxId, WfeApprovalDecisionDto dto, CancellationToken cancellationToken) =>
        Ok(new { message = await approvals.DecideAsync(inboxId, dto, cancellationToken) });

    /// <summary>The users a maker may pick as the approver, when the type lets them (empty otherwise).</summary>
    [HttpGet("types/{typeCode}/pickable")]
    public Task<IReadOnlyList<DirectoryUser>> Pickable(string typeCode, CancellationToken cancellationToken) => approvals.PickableAsync(typeCode, cancellationToken);

    [HttpGet("types")]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<IReadOnlyList<WfeApprovalTypeDto>> Types([FromQuery] string module, CancellationToken cancellationToken) =>
        approvals.TypesAsync(module.Trim().ToUpperInvariant(), cancellationToken);

    [HttpGet("roles")]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<IReadOnlyList<string>> Roles(CancellationToken cancellationToken) => approvals.RolesAsync(cancellationToken);

    [HttpPost("types/{typeCode}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<IActionResult> Change(string typeCode, WfeApprovalTypeChangeDto dto, CancellationToken cancellationToken)
    {
        await approvals.ChangeTypeAsync(typeCode, dto, cancellationToken);
        return NoContent();
    }

    [HttpPost("types/{typeCode}/approve")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<IActionResult> ApproveType(string typeCode, CancellationToken cancellationToken)
    {
        await approvals.DecideTypeAsync(typeCode, true, cancellationToken);
        return NoContent();
    }

    [HttpPost("types/{typeCode}/reject")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<IActionResult> RejectType(string typeCode, CancellationToken cancellationToken)
    {
        await approvals.DecideTypeAsync(typeCode, false, cancellationToken);
        return NoContent();
    }
}
