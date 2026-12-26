using Capitra.Api.Security;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Crm;

/// <summary>Customer consents (26 Dec 2026): the consent types (Administration) and each customer's consents (Customer 360).</summary>
[ApiController]
[Route("api/crm")]
public sealed class CrmConsentsController(CrmConsentService service) : ControllerBase
{
    [HttpGet("consent-types")]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<IReadOnlyList<CrmConsentTypeDto>> Types(CancellationToken cancellationToken) => service.TypesAsync(cancellationToken);

    [HttpPost("consent-types")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task AddType(CrmConsentTypeFormDto dto, CancellationToken cancellationToken) => service.SaveTypeAsync(null, dto, cancellationToken);

    [HttpPut("consent-types/{consentTypeId:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task SaveType(long consentTypeId, CrmConsentTypeFormDto dto, CancellationToken cancellationToken) =>
        service.SaveTypeAsync(consentTypeId, dto, cancellationToken);

    [HttpGet("clients/{clientId:long}/consents")]
    [HasPermission(Permissions.Crm.View)]
    public Task<IReadOnlyList<CrmClientConsentDto>> Client(long clientId, CancellationToken cancellationToken) => service.ClientAsync(clientId, cancellationToken);

    /// <summary>A consent given or withdrawn, with the signed copy when it was signed on paper.</summary>
    [HttpPost("clients/{clientId:long}/consents")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmConsentService.MaxFileBytes + 1024 * 1024)]
    public async Task Record(long clientId, [FromForm] long consentTypeId, [FromForm] string? actionCode, [FromForm] DateOnly actionDate,
        [FromForm] string? methodCode, [FromForm] string? notes, IFormFile? file, CancellationToken cancellationToken)
    {
        byte[]? content = null;
        if (file is not null)
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }
        await service.RecordAsync(clientId, new CrmConsentRecordDto(consentTypeId, actionCode, actionDate, methodCode, notes), file?.FileName, file?.ContentType,
            content, cancellationToken);
    }

    [HttpGet("consents/{clientConsentId:long}/file")]
    [HasPermission(Permissions.Crm.View)]
    public async Task<IActionResult> SignedCopy(long clientConsentId, CancellationToken cancellationToken)
    {
        var f = await service.FileAsync(clientConsentId, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        Response.Headers["X-Content-SHA256"] = f.Sha256Hash;
        return File(f.Content, f.MimeType);
    }
}
