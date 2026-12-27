using Capitra.Api.Security;
using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>iScore credit inquiry on a consumer finance (27 Dec 2026, RFP 7.A.1).</summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/iscore")]
public sealed class LndIscoreController(LndIscoreService service) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndIscoreDto> Get(long loanId, CancellationToken cancellationToken) => service.GetAsync(loanId, cancellationToken);

    /// <summary>Asks the iScore service (Test or Live mode) for the finance's customer.</summary>
    [HttpPost("ask")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    public Task<LndIscoreInquiryDto> Ask(long loanId, CancellationToken cancellationToken) => service.AskAsync(loanId, cancellationToken);

    /// <summary>Records an inquiry made on the iScore portal, with its report.</summary>
    [HttpPost("manual")]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    [RequestSizeLimit(LndIscoreService.MaxFileBytes + 1024 * 1024)]
    public async Task<LndIscoreInquiryDto> Manual(long loanId, [FromForm] DateOnly inquiryDate, [FromForm] string? inquiryRef, [FromForm] int? score,
        [FromForm] string? riskGrade, [FromForm] bool hasNegativeRecord, [FromForm] int writtenOffFinances, [FromForm] decimal otherLendersInstalmentsAmount,
        [FromForm] string? notes, IFormFile? file, CancellationToken cancellationToken)
    {
        byte[]? content = null;
        if (file is not null)
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }
        return await service.ManualAsync(loanId, new LndIscoreManualDto(inquiryDate, inquiryRef, score, riskGrade, hasNegativeRecord, writtenOffFinances,
            otherLendersInstalmentsAmount, notes), file?.FileName, file?.ContentType, content, cancellationToken);
    }

    [HttpGet("/api/lnd/iscore/{inquiryId:long}/report")]
    [HasPermission(Permissions.Lnd.LoanView)]
    public async Task<IActionResult> Report(long inquiryId, CancellationToken cancellationToken)
    {
        var f = await service.ReportAsync(inquiryId, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        Response.Headers["X-Content-SHA256"] = f.Sha256Hash;
        return File(f.Content, f.MimeType);
    }
}

/// <summary>
/// The iScore simulator, in CAPITRA's own format (27 Dec 2026): for testing in Swagger or Postman, on a development machine only. The answer
/// follows the national ID's last digit: 1 clean, 2 negative record, 3 high instalments elsewhere, 4 a write-off, 5 no record.
/// </summary>
[ApiController]
[Route("api/iscore-test")]
public sealed class IscoreTestController(IWebHostEnvironment env, IClock clock) : ControllerBase
{
    [HttpPost("inquiry")]
    [AllowAnonymous]
    public ActionResult<IscoreInquiryResponse> Inquiry(IscoreInquiryRequest request)
    {
        if (!env.IsDevelopment()) return NotFound();
        return IscoreClient.Simulate(request, LndLoanService.CairoToday(clock));
    }
}
