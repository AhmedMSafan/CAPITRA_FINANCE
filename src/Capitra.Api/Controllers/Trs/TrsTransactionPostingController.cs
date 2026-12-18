using Capitra.Api.Security;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Trs;

/// <summary>Treasury › Transaction Posting (13 Dec 2026; was Transactions until 18 Dec 2026): built-in transaction types with fixed GL entries, saved by one user and approved by another.</summary>
[ApiController]
[Route("api/trs/transaction-posting")]
public sealed class TrsTransactionPostingController(TrsTransactionPostingService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsPostingRowDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpGet("options")]
    [HasPermission(Permissions.Trs.View)]
    public Task<TrsPostingOptionsDto> Options(CancellationToken cancellationToken) => service.OptionsAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TrsPostingRowDto> Create(TrsPostingSaveDto dto, CancellationToken cancellationToken) => service.CreateAsync(dto, cancellationToken);

    [HttpPost("{id:long}/approve")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TrsPostingRowDto> Approve(long id, CancellationToken cancellationToken) => service.ApproveAsync(id, cancellationToken);

    [HttpPost("{id:long}/reject")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TrsPostingRowDto> Reject(long id, TrsPostingRejectDto dto, CancellationToken cancellationToken) => service.RejectAsync(id, dto, cancellationToken);
}
