using Capitra.Api.Security;
using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Crm;

/// <summary>The iScore box of a consumer finance (27 Dec 2026, RFP 7.A.1): the customer's inquiries, asked or recorded for this finance.</summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/iscore")]
public sealed class LndIscoreController(LndIscoreService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<CrmIscoreDto> Get(long loanId, CancellationToken cancellationToken) => service.GetAsync(loanId, cancellationToken);

    [HttpPost("ask")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<CrmIscoreInquiryDto> Ask(long loanId, CancellationToken cancellationToken) => service.AskAsync(loanId, cancellationToken);

    [HttpPost("manual")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    [RequestSizeLimit(CrmIscoreService.MaxFileBytes + 1024 * 1024)]
    public async Task<CrmIscoreInquiryDto> Manual(long loanId, [FromForm] CrmIscoreManualForm form, IFormFile? file, CancellationToken cancellationToken)
    {
        var content = await IscoreUpload.ReadAsync(file, cancellationToken);
        return await service.ManualAsync(loanId, form.ToDto(), file?.FileName, file?.ContentType, content, cancellationToken);
    }
}

/// <summary>The customer's iScore inquiries (27 Dec 2026), for every module: Customer 360's iScore tab.</summary>
[ApiController]
[Route("api/crm")]
public sealed class CrmIscoreController(CrmIscoreService service) : ControllerBase
{
    [HttpGet("clients/{clientId:long}/iscore")]
    [HasPermission(Permissions.Crm.View)]
    public Task<CrmIscoreDto> Get(long clientId, CancellationToken cancellationToken) => service.GetAsync(clientId, false, cancellationToken);

    [HttpPost("clients/{clientId:long}/iscore/ask")]
    [HasPermission(Permissions.Crm.Edit)]
    public async Task<CrmIscoreInquiryDto> Ask(long clientId, CancellationToken cancellationToken) =>
        await service.SaveAsync(await service.AskAsync(clientId, new CrmIscoreFor(null, null, null), cancellationToken), cancellationToken);

    [HttpPost("clients/{clientId:long}/iscore/manual")]
    [HasPermission(Permissions.Crm.Edit)]
    [RequestSizeLimit(CrmIscoreService.MaxFileBytes + 1024 * 1024)]
    public async Task<CrmIscoreInquiryDto> Manual(long clientId, [FromForm] CrmIscoreManualForm form, IFormFile? file, CancellationToken cancellationToken)
    {
        var content = await IscoreUpload.ReadAsync(file, cancellationToken);
        return await service.SaveAsync(await service.ManualAsync(clientId, new CrmIscoreFor(null, null, null), form.ToDto(), file?.FileName, file?.ContentType,
            content, cancellationToken), cancellationToken);
    }

    [HttpGet("iscore/{inquiryId:long}/report")]
    [HasPermission(Permissions.Crm.View)]
    public async Task<IActionResult> Report(long inquiryId, CancellationToken cancellationToken)
    {
        var f = await service.ReportAsync(inquiryId, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        Response.Headers["X-Content-SHA256"] = f.Sha256Hash;
        return File(f.Content, f.MimeType);
    }
}

/// <summary>An inquiry recorded by hand, as the form sends it.</summary>
public sealed class CrmIscoreManualForm
{
    public DateOnly InquiryDate { get; set; }
    public string? InquiryRef { get; set; }
    public int? Score { get; set; }
    public string? RiskGrade { get; set; }
    public bool HasNegativeRecord { get; set; }
    public int WrittenOffFinances { get; set; }
    public decimal OtherLendersInstalmentsAmount { get; set; }
    public string? Notes { get; set; }

    public CrmIscoreManualDto ToDto() =>
        new(InquiryDate, InquiryRef, Score, RiskGrade, HasNegativeRecord, WrittenOffFinances, OtherLendersInstalmentsAmount, Notes);
}

internal static class IscoreUpload
{
    public static async Task<byte[]?> ReadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return null;
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}

/// <summary>
/// The iScore simulator, in CAPITRA's own format (27 Dec 2026): for testing in Swagger or Postman, on a development machine only, signed in.
/// The answer follows the national ID's last digit: 1 clean, 2 negative record, 3 high instalments elsewhere, 4 a write-off, 5 no record.
/// </summary>
[ApiController]
[Route("api/iscore-test")]
public sealed class IscoreTestController(IWebHostEnvironment env, IClock clock) : ControllerBase
{
    [HttpPost("inquiry")]
    [HasPermission(Permissions.Lnd.LoanView)]
    public ActionResult<IscoreInquiryResponse> Inquiry(IscoreInquiryRequest request)
    {
        if (!env.IsDevelopment()) return NotFound();
        return IscoreClient.Simulate(request, LndLoanService.CairoToday(clock));
    }
}
