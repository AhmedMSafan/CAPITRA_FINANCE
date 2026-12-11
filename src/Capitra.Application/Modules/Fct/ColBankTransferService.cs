using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Trs;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>One of our current accounts a customer can pay into, with its own balance.</summary>
public sealed record ColDepositAccountDto(long AccountId, long BankId, string BankName, string Label, string CurrencyCode, decimal Balance,
    string AccountNo = "", string? AccountName = null, string? GlCode = null, string? Purpose = null);

/// <summary>What the New Bank Transfer page needs: the Collection Settings in force and the accounts.</summary>
public sealed record ColBankTransferOptionsDto(bool IsApprovalRequired, bool IsProofRequired, IReadOnlyList<ColDepositAccountDto> Accounts);

/// <summary>A proof of payment file.</summary>
public sealed record ColUploadFile(string FileName, string MimeType, byte[] Content);

public sealed record ColGlLineDto(int JournalNo, string Account, string? AccountName, decimal Dr, decimal Cr, string? Description);

/// <summary>A bank transfer as the approver sees it (bank-transfer-preview): its details, its proof and the GL it posts.</summary>
public sealed record ColBankTransferViewDto(
    long RepaymentTxnId, string RepaymentNumber, long ClientId, string? ClientName, string StatusCode, decimal Amount, string? CurrencyCode,
    long? DepositAccountId, string? AccountLabel, DateOnly TransactionDate, DateOnly ValueDate, string? BankStatementReference, string? ExternalReference,
    string? Notes, string SavedBy, DateTime SavedAt, string? ProofFileName, long? ProofSizeBytes, string? GlTranSetId, string? ApprovedBy,
    DateTime? ApprovedAt, string? RejectedBy, string? RejectReason, IReadOnlyList<ColGlLineDto> GlLines, string? GlProblem);

/// <summary>The approver's decision: ACCEPT (approve and post) or REJECT (with the reason).</summary>
public sealed record ColBankTransferDecisionDto(long InboxId, string Action, string? Comment);

/// <summary>
/// Collection > New Bank Transfer (agreed with Ahmed, 11 Dec 2026, bank-transfer-preview): the customer's money paid into one of our
/// current accounts, with its proof of payment. When Collection Settings ask for a second user, Save starts COL_BANK_TRANSFER_APPROVAL
/// and nothing is posted until another user approves; otherwise Save posts at once. Posting = the rule linked to the action
/// "Bank transfer receipt" (Dr the account's GL / Cr customer liability) under a CAP-COL set, and the account's own balance goes up,
/// both in one database transaction. A rejected transfer is CANCELLED and posts nothing.
/// </summary>
public sealed class ColBankTransferService(
    ICapitraDbContext db, ICurrentUser currentUser, IModuleSettings settings, ProductActionPosting posting,
    FctCollectionRepaymentService repayments, WfeRuntime runtime, WfeInbox inbox, ColBankTransferPosting poster)
{
    public const string WorkflowCode = "COL_BANK_TRANSFER_APPROVAL";
    public const string StepCode = "COL_BANK_TRANSFER_APPROVAL";
    public const string PendingApproval = "PENDING_APPROVAL";
    public const long MaxProofBytes = 10 * 1024 * 1024;
    private static readonly string[] ProofTypes = ["application/pdf", "image/jpeg", "image/png"];

    private string Me => string.IsNullOrWhiteSpace(currentUser.UserName) ? "SYSTEM" : currentUser.UserName!;

    public async Task<ColBankTransferOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var accounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                              join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                              where a.IsActive && b.IsActive && a.CurrencyCode == FctCollectionRepaymentService.CurrencyCode
                              orderby b.BankNameEn, a.AccountNo
                              select new { a.AccountId, a.BankId, b.BankNameEn, a.AccountNo, a.ErpAccountCode, a.CurrencyCode, a.CurrentBalance, a.PurposeEn }).ToListAsync(ct);
        var codes = accounts.Select(x => x.ErpAccountCode).OfType<string>().Distinct().ToList();
        var names = await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode))
            .GroupBy(x => x.AccountCode).Select(g => new { g.Key, Name = g.Min(x => x.AccountNameEn) }).ToDictionaryAsync(x => x.Key, x => x.Name, ct);
        return new ColBankTransferOptionsDto(
            await settings.BoolAsync(ModuleSettingCatalog.Codes.ColBankTransferApproval, ct),
            await settings.BoolAsync(ModuleSettingCatalog.Codes.ColProofOfPayment, ct),
            [.. accounts.Select(a => new ColDepositAccountDto(a.AccountId, a.BankId, a.BankNameEn,
                (a.ErpAccountCode is { } c && names.TryGetValue(c, out var n) ? n + " · " : "") + "No. " + a.AccountNo, a.CurrencyCode, a.CurrentBalance,
                a.AccountNo, a.ErpAccountCode is { } c2 ? names.GetValueOrDefault(c2) : null, a.ErpAccountCode, a.PurposeEn))]);
    }

    /// <summary>Save: the transfer, its source and its proof; then the approval run, or the posting when no second user is asked for.</summary>
    public async Task<FctRepaymentSavedDto> SaveAsync(FctBankTransferDto dto, ColUploadFile? proof, CancellationToken ct)
    {
        var approval = await settings.BoolAsync(ModuleSettingCatalog.Codes.ColBankTransferApproval, ct);
        var proofRequired = await settings.BoolAsync(ModuleSettingCatalog.Codes.ColProofOfPayment, ct);
        var errors = new Dictionary<string, string[]>();
        if (dto.ClientId is null) errors["clientId"] = ["Customer ID must have some value."];
        if (dto.ReceiptAmount is null) errors["receiptAmount"] = ["Receipt Amount must have some value."];
        if (dto.TransactionDate is null) errors["transactionDate"] = ["Transaction Date must have some value."];
        if (dto.ValueDate is null) errors["valueDate"] = ["Value Date must have some value."];
        if (dto.DepositAccountId is null) errors["depositAccountId"] = ["Choose the account the customer paid into."];
        if (proof is null && proofRequired) errors["proof"] = ["Attach the proof of payment (the deposit slip or the bank's advice)."];
        if (proof is not null && !ProofTypes.Contains(proof.MimeType.ToLowerInvariant()))
            errors["proof"] = ["The proof of payment must be a PDF, JPG or PNG file."];
        if (proof is not null && proof.Content.Length > MaxProofBytes) errors["proof"] = ["The proof of payment is larger than 10 MB."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        if (!await db.Set<CrmClient>().AnyAsync(x => x.ClientId == dto.ClientId, ct))
            throw BusinessValidationException.For("clientId", "Customer was not found.");
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == dto.DepositAccountId && x.IsActive, ct)
            ?? throw BusinessValidationException.For("depositAccountId", "Choose an active current account.");
        if (account.CurrencyCode != FctCollectionRepaymentService.CurrencyCode)
            throw BusinessValidationException.For("depositAccountId", $"The account is in {account.CurrencyCode}; the transfer is in {FctCollectionRepaymentService.CurrencyCode}.");
        if (string.IsNullOrWhiteSpace(account.ErpAccountCode))
            throw BusinessValidationException.For("depositAccountId", "The account has no GL account. Set it on the Banks page first.");

        await using var tx = await db.BeginTransactionAsync(ct);
        var txn = await repayments.SaveRepaymentAsync(dto.ClientId!.Value, "BANK_TRANSFER", dto.TransactionDate!.Value, dto.ValueDate!.Value,
            dto.ReceiptAmount!.Value, Trim(dto.BankStatementReference), Trim(dto.ExternalReference), Trim(dto.Notes), ct, approval);
        txn.DepositAccountId = account.AccountId;
        if (proof is not null)
            db.Set<ColRepaymentDocument>().Add(new ColRepaymentDocument
            {
                RepaymentTxnId = txn.RepaymentTxnId, FileName = Cut(Path.GetFileName(proof.FileName), 260), MimeType = proof.MimeType.ToLowerInvariant(),
                FileSizeBytes = proof.Content.Length, FileBlob = proof.Content,
            });
        await db.SaveChangesAsync(ct);

        string message;
        if (approval)
        {
            var variables = new Dictionary<string, string?>
            {
                ["entity_id"] = txn.RepaymentTxnId.ToString(CultureInfo.InvariantCulture),
                ["entity_ref"] = txn.RepaymentNumber,
                ["entity_type"] = "COL_BANK_TRANSFER",
                ["module_code"] = "COL",
            };
            var instance = await runtime.StartAsync(WorkflowCode, txn.RepaymentNumber, variables, Me, ct);
            txn.WorkflowInstanceId = instance.WorkflowInstanceId;
            message = $"Bank transfer {txn.RepaymentNumber} saved and sent for approval. Nothing is posted until another user approves it.";
        }
        else
        {
            var ts = await poster.PostAsync(txn, ct);
            message = $"Bank transfer {txn.RepaymentNumber} saved and posted ({ts}).";
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new FctRepaymentSavedDto(txn.RepaymentTxnId, txn.RepaymentNumber, message);
    }

    public async Task<ColBankTransferViewDto> GetAsync(long repaymentTxnId, CancellationToken ct)
    {
        var t = await db.Set<ColRepaymentTransaction>().AsNoTracking().SingleOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, ct)
            ?? throw new NotFoundException($"Bank transfer {repaymentTxnId} was not found.");
        if (t.RepaymentMethod != "BANK_TRANSFER") throw new BusinessRuleException($"{t.RepaymentNumber} is not a bank transfer.");
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == t.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var account = t.DepositAccountId is long aid
            ? await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                     join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                     where a.AccountId == aid
                     select new { a.AccountNo, a.ErpAccountCode, b.BankCode, b.BankNameEn }).FirstOrDefaultAsync(ct)
            : null;
        var proof = await db.Set<ColRepaymentDocument>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId)
            .Select(x => new { x.FileName, x.FileSizeBytes }).FirstOrDefaultAsync(ct);

        // the GL it posts (or posted): the rule's lines for this amount and account
        List<ColGlLineDto> lines = [];
        string? problem = null;
        if (account?.ErpAccountCode is { } gl)
        {
            try
            {
                var (def, plan) = await posting.PlanAsync(ProductActions.BankTransferReceipt, t.ValueDate, ct);
                var posted = ProductActionPosting.Lines(def, plan, [(gl.Trim(), code => code == "TRANSFER_AMOUNT" ? t.ReceiptAmount : null)]);
                var codes = posted.Select(x => x.Account).Distinct().ToList();
                var names = await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode))
                    .GroupBy(x => x.AccountCode).Select(g => new { g.Key, Name = g.Min(x => x.AccountNameEn) }).ToDictionaryAsync(x => x.Key, x => x.Name, ct);
                lines = [.. posted.Select(x => new ColGlLineDto(x.JournalNo, x.Account, names.GetValueOrDefault(x.Account), x.Dr, x.Cr, x.Description))];
            }
            catch (ApexProcessException ex)
            {
                problem = GlPostingApi.CleanMessage(ex.Message);
            }
        }
        else problem = "The account has no GL account. Set it on the Banks page.";

        return new ColBankTransferViewDto(t.RepaymentTxnId, t.RepaymentNumber, t.ClientId, client, t.StatusCode, t.ReceiptAmount, t.CurrencyCode,
            t.DepositAccountId, account is null ? null : $"{account.BankCode} · No. {account.AccountNo}", t.TransactionDate, t.ValueDate,
            t.BankStatementReference, t.ExternalReference, t.Notes, t.CreatedBy, t.CreatedAt, proof?.FileName, proof?.FileSizeBytes, t.GlTranSetId,
            t.ApprovedBy, t.ApprovedAt, t.StatusCode == "CANCELLED" ? t.ReversedBy : null, t.StatusCode == "CANCELLED" ? t.ReversalReason : null,
            lines, problem);
    }

    public async Task<ColUploadFile> ProofAsync(long repaymentTxnId, CancellationToken ct)
    {
        var d = await db.Set<ColRepaymentDocument>().AsNoTracking().FirstOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, ct)
            ?? throw new NotFoundException("This bank transfer has no proof of payment.");
        return new ColUploadFile(d.FileName, d.MimeType, d.FileBlob);
    }

    /// <summary>The approval step's Approve or Reject (the page of the step); a reject needs its reason. The task then closes.</summary>
    public async Task<ColBankTransferViewDto> DecideAsync(long repaymentTxnId, ColBankTransferDecisionDto dto, CancellationToken ct)
    {
        var action = (dto.Action ?? "").Trim().ToUpperInvariant();
        if (action is not ("ACCEPT" or "REJECT")) throw BusinessValidationException.For("action", "Choose approve or reject.");
        var comment = Trim(dto.Comment);
        if (action == "REJECT" && comment is null) throw BusinessValidationException.For("comment", "Enter why the transfer is rejected.");
        await using var tx = await db.BeginTransactionAsync(ct);
        var t = await db.Set<ColRepaymentTransaction>().SingleOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, ct)
            ?? throw new NotFoundException($"Bank transfer {repaymentTxnId} was not found.");
        var run = await db.Set<WfeInboxItem>().AsNoTracking().Where(x => x.InboxItemId == dto.InboxId).Select(x => (long?)x.WorkflowInstanceId).FirstOrDefaultAsync(ct);
        if (run is null || run != t.WorkflowInstanceId) throw new BusinessRuleException("This task is not the approval of this bank transfer.");
        if (action == "REJECT")
        {
            t.ReversalReason = Cut(comment!, 1000);
            await db.SaveChangesAsync(ct);
        }
        await inbox.CompleteAsync(dto.InboxId, new CompleteInboxItemRequest(action, comment), ct);
        await tx.CommitAsync(ct);
        return await GetAsync(repaymentTxnId, ct);
    }

    private static string? Trim(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];
}

/// <summary>
/// A bank transfer's posting and its approval step's effect (kept apart from <see cref="ColBankTransferService"/>, which starts the
/// workflow, so the step handler does not depend on the workflow engine).
/// </summary>
public sealed class ColBankTransferPosting(ICapitraDbContext db, IClock clock, ProductActionPosting posting)
{
    /// <summary>The step's business effect, inside the task's completion: Approve posts, Reject cancels. Never by the user who saved it.</summary>
    public async Task CompleteStepAsync(long workflowInstanceId, string action, string user, CancellationToken ct)
    {
        var t = await db.Set<ColRepaymentTransaction>().SingleOrDefaultAsync(x => x.WorkflowInstanceId == workflowInstanceId, ct)
            ?? throw new BusinessRuleException("The workflow's bank transfer was not found.");
        if (t.StatusCode != ColBankTransferService.PendingApproval) throw new BusinessRuleException($"Bank transfer {t.RepaymentNumber} is not waiting for approval.");
        if (string.Equals(t.CreatedBy, user, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You saved this bank transfer. Another user must approve or reject it.");
        var sources = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == t.RepaymentTxnId).ToListAsync(ct);
        if (string.Equals(action, "ACCEPT", StringComparison.OrdinalIgnoreCase))
        {
            t.StatusCode = "DRAFT";
            t.ApprovedBy = user;
            t.ApprovedAt = clock.UtcNow;
            foreach (var s in sources.Where(x => x.StatusCode == "PENDING")) s.StatusCode = "ACTIVE";
            await PostAsync(t, ct);
        }
        else
        {
            t.StatusCode = "CANCELLED";
            t.ReversedBy = user;
            t.ReversedAt = clock.UtcNow;
            t.ReversalReason ??= "Rejected.";
            foreach (var s in sources) s.StatusCode = "CANCELLED";
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The GL (the rule of "Bank transfer receipt", CAP-COL) and the account's own balance, together. The caller saves.</summary>
    public async Task<string> PostAsync(ColRepaymentTransaction t, CancellationToken ct)
    {
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == t.DepositAccountId, ct);
        var gl = account.ErpAccountCode?.Trim() ?? throw new BusinessRuleException("The account has no GL account. Set it on the Banks page first.");
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == t.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var date = GlTime.Today(clock);
        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.BankTransferReceipt,
                new ProductActionDocument("COL_BANK_TRANSFER", t.RepaymentTxnId.ToString(CultureInfo.InvariantCulture), t.RepaymentNumber, date,
                    t.CurrencyCode ?? FctCollectionRepaymentService.CurrencyCode, $"Bank transfer {t.RepaymentNumber} from {client}"),
                [(gl, code => code == "TRANSFER_AMOUNT" ? t.ReceiptAmount : null)], ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was saved: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        t.GlTranSetId = ts;
        t.IsGlPosted = true;
        await TrsAccountBook.MoveAsync(db, account.AccountId, date, t.ReceiptAmount, TrsAccountBook.BankTransferIn, t.RepaymentNumber,
            $"Bank transfer {t.RepaymentNumber} - {client}", ts, ct);
        return ts;
    }
}

/// <summary>COL_BANK_TRANSFER_APPROVAL's step: Approve posts the transfer, Reject cancels it (<see cref="ColBankTransferService"/>).</summary>
public sealed class ColBankTransferCompletionHandler(ColBankTransferPosting transfers) : IWfeTaskCompletionHandler
{
    public bool CanHandle(WfeTaskContext context) =>
        string.Equals(context.WorkflowCode, ColBankTransferService.WorkflowCode, StringComparison.OrdinalIgnoreCase)
        && string.Equals(context.StepCode, ColBankTransferService.StepCode, StringComparison.OrdinalIgnoreCase)
        && context.Action.ToUpperInvariant() is "ACCEPT" or "REJECT";

    public Task HandleAsync(WfeTaskContext context, CancellationToken cancellationToken) =>
        transfers.CompleteStepAsync(context.WorkflowInstanceId, context.Action, context.User, cancellationToken);
}
