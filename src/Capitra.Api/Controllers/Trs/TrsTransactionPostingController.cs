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

    /// <summary>History: every transaction matching the filters, newest first.</summary>
    [HttpGet("history")]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsPostingRowDto>> History([FromQuery] string? typeCode, [FromQuery] string? statusCode, [FromQuery] decimal? amountFrom,
        [FromQuery] decimal? amountTo, [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo, [FromQuery] string? q, CancellationToken cancellationToken) =>
        service.HistoryAsync(new TrsPostingFilterDto(typeCode, statusCode, amountFrom, amountTo, dateFrom, dateTo, q), cancellationToken);

    /// <summary>A lawyer's legal fees not yet paid to them, oldest first.</summary>
    [HttpGet("lawyers/{code}/fees")]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsLawyerFeeDto>> LawyerFees(string code, CancellationToken cancellationToken) => service.LawyerFeesAsync(code, cancellationToken);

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
