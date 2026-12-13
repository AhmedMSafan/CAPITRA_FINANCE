using Capitra.Api.Security;
using Capitra.Application.Modules.Txn;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Txn;

/// <summary>Transactions (13 Dec 2026): built-in transaction types with fixed GL entries, saved by one user and approved by another.</summary>
[ApiController]
[Route("api/transactions")]
public sealed class TxnTransactionsController(TxnTransactionService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TxnRowDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpGet("options")]
    [HasPermission(Permissions.Trs.View)]
    public Task<TxnOptionsDto> Options(CancellationToken cancellationToken) => service.OptionsAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TxnRowDto> Create(TxnSaveDto dto, CancellationToken cancellationToken) => service.CreateAsync(dto, cancellationToken);

    [HttpPost("{id:long}/approve")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TxnRowDto> Approve(long id, CancellationToken cancellationToken) => service.ApproveAsync(id, cancellationToken);

    [HttpPost("{id:long}/reject")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<TxnRowDto> Reject(long id, TxnRejectDto dto, CancellationToken cancellationToken) => service.RejectAsync(id, dto, cancellationToken);
}
