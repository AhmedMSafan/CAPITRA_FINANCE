using Capitra.Api.Security;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Lnd;

/// <summary>Cancel a consumer finance after delivery, goods returned (28 Dec 2026, RFP 4.F.8 / 4.G.7). Asked with LND.LOAN.EDIT, approved in the Inbox.</summary>
[ApiController]
[Route("api/lnd/loans/{loanId:long}/cancellation")]
public sealed class LndCfCancellationController(LndCfCancellationService cancellations) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Lnd.LoanView)]
    public Task<LndCfCancelPageDto> Get(long loanId, CancellationToken cancellationToken) =>
        cancellations.GetAsync(loanId, Has(Permissions.Lnd.LoanEdit), cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Lnd.LoanEdit)]
    [RequestSizeLimit(LndCfCancellationService.MaxFileBytes + 1024 * 1024)]
    public async Task<LndCfCancelPageDto> Ask(long loanId, [FromForm] string? reasonCode, [FromForm] DateOnly returnDate, [FromForm] string? notes, IFormFile? file,
        [FromForm] long? payFromAccountId, [FromForm] long? customerBankAccountId, [FromForm] string? toBankName, [FromForm] string? toAccountNo,
        CancellationToken cancellationToken)
    {
        byte[]? content = null;
        if (file is not null)
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }
        await cancellations.RequestAsync(loanId, new LndCfCancelRequestDto(reasonCode, returnDate, notes, payFromAccountId, customerBankAccountId, toBankName, toAccountNo), file?.FileName, file?.ContentType, content, cancellationToken);
        return await cancellations.GetAsync(loanId, Has(Permissions.Lnd.LoanEdit), cancellationToken);
    }

    [HttpGet("{cancellationId:long}/file")]
    [HasPermission(Permissions.Lnd.LoanView)]
    public async Task<IActionResult> ReturnNote(long loanId, long cancellationId, CancellationToken cancellationToken)
    {
        _ = loanId;
        var f = await cancellations.FileAsync(cancellationId, cancellationToken);
        Response.Headers.ContentDisposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = f.FileName }.ToString();
        Response.Headers["X-Content-SHA256"] = f.Sha256Hash;
        return File(f.Content, f.MimeType);
    }

    private bool Has(string permission) => User.Claims.Any(c => c.Type == Permissions.ClaimType
        && (c.Value == Permissions.All || string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase)));
}
