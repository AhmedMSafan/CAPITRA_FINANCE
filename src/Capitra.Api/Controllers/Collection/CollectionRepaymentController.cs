using System.Text.Json;
using Capitra.Api.Security;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Collection;

/// <summary>New Bank Transfer's form: the fields as JSON and the proof of payment file.</summary>
public sealed class ColBankTransferUpload
{
    public string Payload { get; set; } = string.Empty;

    public IFormFile? Proof { get; set; }
}

/// <summary>Collection and Repayments (APEX App 136). Reading needs COLLECTION.VIEW; saving needs COLLECTION.EDIT.</summary>
[ApiController]
[Route("api/collection")]
public sealed class CollectionRepaymentController(FctCollectionRepaymentService service, ColBankTransferService transfers) : ControllerBase
{
    [HttpGet("repayments")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctRepaymentListDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpGet("repayments/{repaymentTxnId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<FctRepaymentFormDto> Get(long repaymentTxnId, CancellationToken cancellationToken) => service.GetAsync(repaymentTxnId, cancellationToken);

    [HttpGet("customers")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctOptionDto>> Customers(CancellationToken cancellationToken) => service.CustomersAsync(cancellationToken);

    // ---- New Bank Transfer (Ahmed, 11 Dec 2026): the account paid into, the proof of payment, and the approval when asked for

    [HttpGet("bank-transfers/options")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColBankTransferOptionsDto> BankTransferOptions(CancellationToken cancellationToken) => transfers.OptionsAsync(cancellationToken);

    /// <summary>Save Transfer: the form as JSON (payload) and the proof of payment file (proof).</summary>
    [HttpPost("bank-transfers")]
    [HasPermission(Permissions.Collection.Edit)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<FctRepaymentSavedDto> SaveBankTransfer([FromForm] ColBankTransferUpload form, CancellationToken cancellationToken)
    {
        var dto = JsonSerializer.Deserialize<FctBankTransferDto>(form.Payload, JsonSerializerOptions.Web)
            ?? throw new BusinessValidationException(new Dictionary<string, string[]> { ["payload"] = ["The form is empty."] });
        ColUploadFile? proof = null;
        if (form.Proof is { Length: > 0 } f)
        {
            if (f.Length > ColBankTransferService.MaxProofBytes)
                throw BusinessValidationException.For("proof", "The proof of payment is larger than 10 MB.");
            using var buffer = new MemoryStream();
            await f.CopyToAsync(buffer, cancellationToken);
            proof = new ColUploadFile(f.FileName, string.IsNullOrWhiteSpace(f.ContentType) ? "application/octet-stream" : f.ContentType, buffer.ToArray());
        }
        return await transfers.SaveAsync(dto, proof, cancellationToken);
    }

    [HttpGet("bank-transfers/{repaymentTxnId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColBankTransferViewDto> BankTransfer(long repaymentTxnId, CancellationToken cancellationToken) =>
        transfers.GetAsync(repaymentTxnId, cancellationToken);

    [HttpGet("bank-transfers/{repaymentTxnId:long}/proof")]
    [HasPermission(Permissions.Collection.View)]
    public async Task<IActionResult> Proof(long repaymentTxnId, CancellationToken cancellationToken)
    {
        var file = await transfers.ProofAsync(repaymentTxnId, cancellationToken);
        return File(file.Content, file.MimeType, file.FileName);
    }

    /// <summary>The approval step: Approve (ACCEPT) posts, Reject cancels with its reason; the step's task then closes.</summary>
    [HttpPost("bank-transfers/{repaymentTxnId:long}/decision")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColBankTransferViewDto> Decide(long repaymentTxnId, ColBankTransferDecisionDto dto, CancellationToken cancellationToken) =>
        transfers.DecideAsync(repaymentTxnId, dto, cancellationToken);

    /// <summary>Reverse a posted bank transfer nothing was paid from, with its reason (a second user approves when Collection Settings ask).</summary>
    [HttpPost("bank-transfers/{repaymentTxnId:long}/reverse")]
    [HasPermission(Permissions.Collection.Edit)]
    public Task<ColBankTransferViewDto> Reverse(long repaymentTxnId, ColBankTransferReverseDto dto, CancellationToken cancellationToken) =>
        transfers.ReverseAsync(repaymentTxnId, dto, cancellationToken);

    [HttpGet("rejection-reasons")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctOptionDto>> RejectionReasons(CancellationToken cancellationToken) => service.RejectionReasonsAsync(cancellationToken);

    [HttpGet("deposit-accounts")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctOptionDto>> DepositAccounts(CancellationToken cancellationToken) => service.DepositAccountsAsync(cancellationToken);

    [HttpGet("due-cheques")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctDueChequeDto>> DueCheques(
        [FromQuery] long? depositBankAccountId, [FromQuery] DateOnly? dueFrom, [FromQuery] DateOnly? dueTo, CancellationToken cancellationToken) =>
        service.DueChequesAsync(depositBankAccountId, dueFrom, dueTo, cancellationToken);

    [HttpPost("due-cheques/results")]
    [HasPermission(Permissions.Collection.Edit)]
    public Task<FctCollectionAppliedDto> ApplyResults(IReadOnlyList<FctChequeResultDto> rows, CancellationToken cancellationToken) =>
        service.ApplyChequeResultsAsync(rows, cancellationToken);

    [HttpGet("batches")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctCollectionBatchDto>> Batches(CancellationToken cancellationToken) => service.BatchesAsync(cancellationToken);

    [HttpGet("batches/{collectionBatchId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<FctCollectionBatchViewDto> Batch(long collectionBatchId, CancellationToken cancellationToken) =>
        service.BatchAsync(collectionBatchId, cancellationToken);
}
