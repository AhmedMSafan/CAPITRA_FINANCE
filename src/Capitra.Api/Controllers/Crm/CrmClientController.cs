using Capitra.Api.Security;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Crm;

/// <summary>The CRM clients (FINOVA_FINANCEING api/clients). Reading needs CRM.VIEW; create and update need CRM.EDIT.</summary>
[ApiController]
[Route("api/crm/clients")]
public sealed class CrmClientController(CrmClientService clients, CrmClientIdImageService idImages, IHttpClientFactory http) : ControllerBase
{
    /// <summary>
    /// Reads a photo of a national ID card side with the ID card reader on our own server (tools/id-ocr) and returns its fields,
    /// each with a confidence; the user checks them before saving. Nothing is saved here.
    /// </summary>
    [HttpPost("id-read")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmClientIdImageService.MaxFileBytes + 1024 * 1024)]
    public async Task<IActionResult> ReadIdCard(IFormFile file, [FromForm] string? side, CancellationToken cancellationToken)
    {
        var s = (side ?? "").Trim().ToUpperInvariant();
        if (s is not ("FRONT" or "BACK")) throw BusinessValidationException.For("side", "Choose the front or the back of the ID.");
        if (file.Length == 0 || file.Length > CrmClientIdImageService.MaxFileBytes) throw BusinessValidationException.For("file", "The photo is empty or larger than 10 MB.");

        using var form = new MultipartFormDataContent();
        using var photo = new StreamContent(file.OpenReadStream());
        photo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(string.IsNullOrEmpty(file.ContentType) ? "image/jpeg" : file.ContentType);
        form.Add(photo, "file", "card.jpg");
        using var sideText = new StringContent(s);
        form.Add(sideText, "side");
        try
        {
            using var response = await http.CreateClient("id-ocr").PostAsync(new Uri("read", UriKind.Relative), form, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw BusinessValidationException.For("file", (int)response.StatusCode == 400 ? "The photo could not be read. Load a JPG or PNG photo of the card." : "The ID card reader could not read the photo.");
            return Content(body, "application/json");
        }
        catch (HttpRequestException)
        {
            throw BusinessValidationException.For("file", "The ID card reader is not running. Ask IT to start it (tools/id-ocr), or enter the details by hand.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw BusinessValidationException.For("file", "Reading the card took too long. Try a smaller, sharper photo, or enter the details by hand.");
        }
    }

    /// <summary>The photos of an individual customer's national ID card (front, back).</summary>
    [HttpGet("{clientId:long}/id-images")]
    [HasPermission(Permissions.Crm.View)]
    public Task<IReadOnlyList<CrmClientIdImageDto>> IdImages(long clientId, CancellationToken cancellationToken) => idImages.ListAsync(clientId, cancellationToken);

    [HttpPost("{clientId:long}/id-images")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmClientIdImageService.MaxFileBytes + 1024 * 1024)]
    public async Task<CrmClientIdImageDto> SaveIdImage(long clientId, IFormFile file, [FromForm] string? side, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        return await idImages.SaveAsync(clientId, side, file.FileName, file.ContentType, buffer.ToArray(), cancellationToken);
    }

    [HttpGet("{clientId:long}/id-images/{side}")]
    [HasPermission(Permissions.Crm.View)]
    public async Task<IActionResult> IdImage(long clientId, string side, CancellationToken cancellationToken)
    {
        var f = await idImages.FileAsync(clientId, side, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        return File(f.Content, f.MimeType);
    }

    [HttpGet]
    [HasPermission(Permissions.Crm.View)]
    public Task<IReadOnlyList<CrmClientListDto>> List(CancellationToken cancellationToken) => clients.ListAsync(cancellationToken);

    [HttpGet("options")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmClientOptionsDto> Options(CancellationToken cancellationToken) => clients.OptionsAsync(cancellationToken);

    /// <summary>The customers the signed-in user opened last in Customer 360.</summary>
    [HttpGet("recent")]
    [HasPermission(Permissions.Crm.View)]
    public Task<IReadOnlyList<CrmRecentClientDto>> Recent(CancellationToken cancellationToken) => clients.RecentAsync(cancellationToken);

    /// <summary>Customer 360 calls this when it opens a customer, for "Recently opened".</summary>
    [HttpPost("{clientId:long}/opened")]
    [HasPermission(Permissions.Crm.View)]
    public Task Opened(long clientId, CancellationToken cancellationToken) => clients.OpenedAsync(clientId, cancellationToken);

    [HttpGet("{clientId:long}")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmClientFormDto> Get(long clientId, CancellationToken cancellationToken) => clients.GetAsync(clientId, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Crm.Edit)]
    public Task<CrmClientFormDto> Create(CrmClientFormDto dto, CancellationToken cancellationToken) => clients.CreateAsync(dto, cancellationToken);

    [HttpPut("{clientId:long}")]
    [HasPermission(Permissions.Crm.Edit)]
    public Task<CrmClientFormDto> Update(long clientId, CrmClientFormDto dto, CancellationToken cancellationToken) =>
        clients.UpdateAsync(clientId, dto, cancellationToken);
}
