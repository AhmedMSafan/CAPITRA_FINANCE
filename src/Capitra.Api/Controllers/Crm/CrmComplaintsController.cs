using Capitra.Api.Security;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Crm;

/// <summary>Customer complaints (28 Dec 2026, RFP 4.I.2): the Complaints screen, Customer 360's Complaints tab, and what is done on a complaint.</summary>
[ApiController]
[Route("api/crm")]
public sealed class CrmComplaintsController(CrmComplaintService service) : ControllerBase
{
    [HttpGet("complaints")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmComplaintListDto> List([FromQuery] bool all, CancellationToken cancellationToken) => service.ListAsync(all, cancellationToken);

    [HttpGet("complaints/{complaintId:long}")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmComplaintDto> Get(long complaintId, CancellationToken cancellationToken) => service.GetAsync(complaintId, cancellationToken);

    [HttpGet("clients/{clientId:long}/complaints")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmClientComplaintsDto> Client(long clientId, CancellationToken cancellationToken) => service.ClientAsync(clientId, cancellationToken);

    [HttpPost("clients/{clientId:long}/complaints")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmComplaintService.MaxFileBytes + 1024 * 1024)]
    public async Task<long> Create(long clientId, [FromForm] string? channelCode, [FromForm] string? categoryCode, [FromForm] DateOnly receivedDate,
        [FromForm] long? loanId, [FromForm] string? description, [FromForm] bool documentsComplete, [FromForm] string? fraReference, IFormFile? file,
        CancellationToken cancellationToken)
    {
        var content = await ReadAsync(file, cancellationToken);
        return await service.CreateAsync(clientId, new CrmComplaintNewDto(channelCode, categoryCode, receivedDate, loanId, description, documentsComplete, fraReference),
            file?.FileName, file?.ContentType, content, cancellationToken);
    }

    [HttpPost("complaints/{complaintId:long}/actions")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmComplaintService.MaxFileBytes + 1024 * 1024)]
    public async Task Act(long complaintId, [FromForm] string? action, [FromForm] string? notes, [FromForm] DateOnly? documentsCompleteDate,
        [FromForm] string? fraReference, [FromForm] string? resultCode, [FromForm] string? replyText, [FromForm] string? replyChannelCode,
        [FromForm] DateOnly? replyDate, IFormFile? file, CancellationToken cancellationToken)
    {
        var content = await ReadAsync(file, cancellationToken);
        await service.ActAsync(complaintId, new CrmComplaintActionDto(action, notes, documentsCompleteDate, fraReference, resultCode, replyText, replyChannelCode, replyDate),
            file?.FileName, file?.ContentType, content, cancellationToken);
    }

    [HttpGet("complaint-events/{complaintEventId:long}/file")]
    [HasPermission(Permissions.Crm.View)]
    public async Task<IActionResult> Document(long complaintEventId, CancellationToken cancellationToken)
    {
        var f = await service.FileAsync(complaintEventId, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        Response.Headers["X-Content-SHA256"] = f.Sha256Hash;
        return File(f.Content, f.MimeType);
    }

    private static async Task<byte[]?> ReadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return null;
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
