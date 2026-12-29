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
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Fct;

/// <summary>One of our current accounts a customer can pay into, with its own balance.</summary>
public sealed record ColDepositAccountDto(long AccountId, long BankId, string BankName, string Label, string CurrencyCode, decimal Balance,
    string AccountNo = "", string? AccountName = null, string? GlCode = null, string? Purpose = null);

/// <summary>What the New Bank Transfer page needs: the Collection Settings in force and the accounts.</summary>
public sealed record ColBankTransferOptionsDto(bool IsApprovalRequired, bool IsProofRequired, IReadOnlyList<ColDepositAccountDto> Accounts,
    DateOnly BusinessDate);

/// <summary>A proof of payment file.</summary>
public sealed record ColUploadFile(string FileName, string MimeType, byte[] Content);

public sealed record ColGlLineDto(int JournalNo, string Account, string? AccountName, decimal Dr, decimal Cr, string? Description);

/// <summary>A bank transfer as the approver sees it (bank-transfer-preview): its details, its proof and the GL it posts.</summary>
public sealed record ColBankTransferViewDto(
    long RepaymentTxnId, string RepaymentNumber, long ClientId, string? ClientName, string StatusCode, decimal Amount, string? CurrencyCode,
    long? DepositAccountId, string? AccountLabel, DateOnly TransactionDate, DateOnly ValueDate, string? BankStatementReference, string? ExternalReference,
    string? Notes, string SavedBy, DateTime SavedAt, string? ProofFileName, long? ProofSizeBytes, string? GlTranSetId, string? ApprovedBy,
    DateTime? ApprovedAt, string? RejectedBy, string? RejectReason, IReadOnlyList<ColGlLineDto> GlLines, string? GlProblem,
    string? BankName, string? AccountNo, string? AccountName, decimal UsedAmount, IReadOnlyList<ColCustomerPaymentDto> Payments,
    bool IsApprovalRequired, string? ReversalRequestedBy, DateTime? ReversalRequestedAt, string? ReversalReason, string? ReversedBy, DateTime? ReversedAt,
    string? ReversalGlTranSetId, IReadOnlyList<ColGlLineDto> ReversalGlLines, decimal? AccountBalance, decimal? CustomerBalance,
    string? WaitingWith = null, decimal RefundedAmount = 0);

/// <summary>Reverse a posted bank transfer: its reason, and the approver the maker picked when the approval type lets them.</summary>
public sealed record ColBankTransferReverseDto(string? Reason, string? PickedApprover = null);

/// <summary>
/// Collection > New Bank Transfer (agreed with Ahmed, 11 Dec 2026, bank-transfer-preview): the customer's money paid into one of our
/// current accounts, with its proof of payment. When Collection Settings ask for a second user, Save leaves it PENDING_APPROVAL and
/// nothing is posted until any other user approves it on the transfer's page (maker-checker, as Treasury); otherwise Save posts at once. Posting = the rule linked to the action
/// "Bank transfer receipt" (Dr the account's GL / Cr customer liability) under a CAP-COL set, and the account's own balance goes up,
/// both in one database transaction. A rejected transfer is CANCELLED and posts nothing.
/// </summary>
public sealed class ColBankTransferService(
    ICapitraDbContext db, ICurrentUser currentUser, IModuleSettings settings, ProductActionPosting posting,
    FctCollectionRepaymentService repayments, ColBankTransferPosting poster, IClock clock, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay,
    IServiceProvider services)
{
    /// <summary>The approval types (Collection Settings, Approvals; through the Inbox, Ahmed 20 Dec 2026).</summary>
    public const string TransferApproval = "COL_BANK_TRANSFER";
    public const string ReverseApproval = "COL_BANK_TRANSFER_REVERSE";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public const string PendingApproval = "PENDING_APPROVAL";
    public const string ReversalPending = "REVERSAL_PENDING";
    public const string Reversed = "REVERSED";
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
            await Approvals.IsNeededAsync(TransferApproval, ct),
            await settings.BoolAsync(ModuleSettingCatalog.Codes.ColProofOfPayment, ct),
            [.. accounts.Select(a => new ColDepositAccountDto(a.AccountId, a.BankId, a.BankNameEn,
                (a.ErpAccountCode is { } c && names.TryGetValue(c, out var n) ? n + " · " : "") + "No. " + a.AccountNo, a.CurrencyCode, a.CurrentBalance,
                a.AccountNo, a.ErpAccountCode is { } c2 ? names.GetValueOrDefault(c2) : null, a.ErpAccountCode, a.PurposeEn))],
            await businessDay.TodayAsync(ct));
    }

    /// <summary>Save: the transfer, its source and its proof; posted at once when no second user is asked for.</summary>
    public async Task<FctRepaymentSavedDto> SaveAsync(FctBankTransferDto dto, ColUploadFile? proof, CancellationToken ct)
    {
        var approval = await Approvals.IsNeededAsync(TransferApproval, ct);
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
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == txn.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(TransferApproval, txn.RepaymentTxnId, txn.RepaymentNumber, $"Bank transfer {txn.RepaymentNumber}",
                txn.ReceiptAmount, client, dto.PickedApprover), ct);
            message = $"Bank transfer {txn.RepaymentNumber} saved and sent to the Inbox for approval. It posts when it is approved.";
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

    /// <summary>The finance number in a give-back's description ("Finance LN-… rejected: …").</summary>
    private static string? LoanNumberOf(string? description)
    {
        var words = (description ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length >= 2 && words[0] == "Finance" ? words[1] : null;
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

        // the GL it posts (or posted): the rule's lines for this amount and account; and its reversal's, once asked for
        var (lines, problem) = await PlanAsync(ProductActions.BankTransferReceipt, account?.ErpAccountCode, t.ReceiptAmount, t.ValueDate, ct);
        var reversalLines = t.StatusCode is ReversalPending or Reversed
            ? (await PlanAsync(ProductActions.BankTransferReversal, account?.ErpAccountCode, t.ReceiptAmount, t.ValueDate, ct)).Lines
            : [];

        // what was paid from it, and the GL account's name as the account's name
        var used = await db.Set<ColRepaymentSource>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId && x.SourceType == "BANK_TRANSFER")
            .SumAsync(x => (decimal?)x.AllocatedAmount, ct) ?? 0;
        var fct = await (from p in db.Set<FctCustomerClaimPayment>().AsNoTracking()
                         join c in db.Set<FctCustomerClaim>() on p.ClaimId equals c.ClaimId
                         where p.RepaymentTxnId == repaymentTxnId
                         select new ColCustomerPaymentDto(p.PaymentDate, "Factoring claim " + c.ClaimNumber, null, p.PaymentAmount, p.GlTranSetId)).ToListAsync(ct);
        var cf = await (from p in db.Set<LndCfClaimPayment>().AsNoTracking()
                        join l in db.Set<LndLoan>() on p.LoanId equals l.LoanId
                        where p.RepaymentTxnId == repaymentTxnId
                        select new ColCustomerPaymentDto(p.PaymentDate, "Consumer finance " + l.LoanNumber + " · claim", null, p.PaymentAmount, p.GlTranSetId, "CLAIM",
                            p.ChargesAmount, p.InsuranceAmount, p.DownPaymentAmount)).ToListAsync(ct);
        var inst = await ColCustomerAccountService.InstalmentPaymentsAsync(db, null, repaymentTxnId, ct);
        // a refund is not a use (26 Dec 2026): its own lines, and Used without it
        var refunds = await db.Set<ColCustomerAccountMovement>().AsNoTracking()
            .Where(x => x.RepaymentTxnId == repaymentTxnId && x.SourceCode == ColCustomerAccountBook.CustomerRefund)
            .Select(x => new ColCustomerPaymentDto(x.MovementDate, "Refunded to the customer", null, -x.Amount, x.GlTranSetId, "REFUND")).ToListAsync(ct);
        // what came back to this transfer when a finance was rejected or cancelled (29 Dec 2026): insurance and down payment, its own lines,
        // with why (Cancellation or Rejection, from the finance's status) and the split this transfer paid
        var backs = await db.Set<ColCustomerAccountMovement>().AsNoTracking()
            .Where(x => x.RepaymentTxnId == repaymentTxnId && x.SourceCode == ColCustomerAccountBook.CfClaimGivenBack)
            .Select(x => new { x.MovementDate, x.Description, x.Amount, x.GlTranSetId }).ToListAsync(ct);
        var backNumbers = backs.Select(x => LoanNumberOf(x.Description)).Where(x => x is not null).Distinct().ToList();
        var backLoans = await db.Set<LndLoan>().AsNoTracking().Where(x => backNumbers.Contains(x.LoanNumber))
            .Select(x => new { x.LoanId, x.LoanNumber, x.StatusCode }).ToListAsync(ct);
        var backIds = backLoans.Select(x => x.LoanId).ToList();
        var backSplit = await db.Set<LndCfClaimPayment>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId && backIds.Contains(x.LoanId))
            .GroupBy(x => x.LoanId).Select(g => new { LoanId = g.Key, Ins = g.Sum(x => x.InsuranceAmount), Down = g.Sum(x => x.DownPaymentAmount) }).ToListAsync(ct);
        var returns = backs.Select(x =>
        {
            var loan = backLoans.FirstOrDefault(l => l.LoanNumber == LoanNumberOf(x.Description));
            var split = loan is null ? null : backSplit.FirstOrDefault(s => s.LoanId == loan.LoanId);
            var why = loan?.StatusCode == "CANCELLED" ? "Cancellation" : "Rejection";
            return new ColCustomerPaymentDto(x.MovementDate, loan is null ? "Insurance and down payment back" : $"Finance {loan.LoanNumber} · {why}", null, -x.Amount,
                x.GlTranSetId, "RETURN", null, split?.Ins, split?.Down);
        }).ToList();
        var refunded = await db.Set<ColRepaymentSource>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId && x.SourceType == "BANK_TRANSFER")
            .SumAsync(x => (decimal?)x.RefundedAmount, ct) ?? 0;
        var accountBalance = t.DepositAccountId is long dep
            ? await db.Set<TrsBankAccount>().AsNoTracking().Where(x => x.AccountId == dep).Select(x => (decimal?)x.CurrentBalance).FirstOrDefaultAsync(ct)
            : null;
        var customerBalance = await db.Set<ColCustomerAccount>().AsNoTracking().Where(x => x.ClientId == t.ClientId)
            .Select(x => (decimal?)x.BalanceAmount).FirstOrDefaultAsync(ct);
        var approval = await Approvals.IsNeededAsync(ReverseApproval, ct);
        var with = t.StatusCode == PendingApproval ? await Approvals.OpenOfAsync(TransferApproval, t.RepaymentTxnId, ct)
            : t.StatusCode == ReversalPending ? await Approvals.OpenOfAsync(ReverseApproval, t.RepaymentTxnId, ct) : null;
        var accountName = account?.ErpAccountCode is { } glCode
            ? await db.Set<GlAccount>().AsNoTracking().Where(x => x.AccountCode == glCode.Trim()).Select(x => x.AccountNameEn).FirstOrDefaultAsync(ct)
            : null;

        return new ColBankTransferViewDto(t.RepaymentTxnId, t.RepaymentNumber, t.ClientId, client, t.StatusCode, t.ReceiptAmount, t.CurrencyCode,
            t.DepositAccountId, account is null ? null : $"{account.BankCode} · No. {account.AccountNo}", t.TransactionDate, t.ValueDate,
            t.BankStatementReference, t.ExternalReference, t.Notes, t.CreatedBy, t.CreatedAt, proof?.FileName, proof?.FileSizeBytes, t.GlTranSetId,
            t.ApprovedBy, t.ApprovedAt, t.StatusCode == "CANCELLED" ? t.ReversedBy : null, t.StatusCode == "CANCELLED" ? t.ReversalReason : null,
            lines, problem, account?.BankNameEn, account?.AccountNo, accountName, used - refunded, [.. fct.Concat(cf).Concat(inst).Concat(returns).Concat(refunds).OrderBy(x => x.PaymentDate)],
            approval, t.ReversalRequestedBy, t.ReversalRequestedAt, t.ReversalRequestedBy is null ? null : t.ReversalReason,
            t.StatusCode == Reversed ? t.ReversedBy : null, t.StatusCode == Reversed ? t.ReversedAt : null, t.ReversalGlTranSetId, reversalLines,
            accountBalance, customerBalance, with?.With, refunded);
    }

    private async Task<(List<ColGlLineDto> Lines, string? Problem)> PlanAsync(string action, string? accountGl, decimal amount, DateOnly date, CancellationToken ct)
    {
        if (accountGl is null) return ([], "The account has no GL account. Set it on the Banks page.");
        try
        {
            var (def, plan) = await posting.PlanAsync(action, date, ct);
            var posted = ProductActionPosting.Lines(def, plan, [(accountGl.Trim(), code => code == "TRANSFER_AMOUNT" ? amount : null)]);
            var codes = posted.Select(x => x.Account).Distinct().ToList();
            var names = await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode))
                .GroupBy(x => x.AccountCode).Select(g => new { g.Key, Name = g.Min(x => x.AccountNameEn) }).ToDictionaryAsync(x => x.Key, x => x.Name, ct);
            return ([.. posted.Select(x => new ColGlLineDto(x.JournalNo, x.Account, names.GetValueOrDefault(x.Account), x.Dr, x.Cr, x.Description))], null);
        }
        catch (ApexProcessException ex)
        {
            return ([], GlPostingApi.CleanMessage(ex.Message));
        }
    }

    /// <summary>
    /// Reverse a posted bank transfer that nothing was paid from yet (Ahmed, 12 Dec 2026, reverse-preview), with its reason. When Collection
    /// Settings ask for a second user it waits (REVERSAL_PENDING) until another user approves; otherwise it is reversed at once.
    /// </summary>
    public async Task<ColBankTransferViewDto> ReverseAsync(long repaymentTxnId, ColBankTransferReverseDto dto, CancellationToken ct)
    {
        var reason = Trim(dto.Reason) ?? throw BusinessValidationException.For("reason", "Enter why the transfer is reversed.");
        var approval = await Approvals.IsNeededAsync(ReverseApproval, ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        var t = await db.Set<ColRepaymentTransaction>().SingleOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, ct)
            ?? throw new NotFoundException($"Bank transfer {repaymentTxnId} was not found.");
        if (t.RepaymentMethod != "BANK_TRANSFER") throw new BusinessRuleException($"{t.RepaymentNumber} is not a bank transfer.");
        if (t.StatusCode != "UNALLOCATED" || t.GlTranSetId is null)
            throw new BusinessRuleException($"Bank transfer {t.RepaymentNumber} cannot be reversed: only a posted transfer that nothing was paid from can.");
        var used = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == t.RepaymentTxnId).SumAsync(x => (decimal?)x.AllocatedAmount, ct) ?? 0;
        if (used != 0) throw new BusinessRuleException($"{used:#,0.00} of bank transfer {t.RepaymentNumber} was already paid out. Reverse those payments first.");
        t.ReversalRequestedBy = Me;
        t.ReversalRequestedAt = clock.UtcNow;
        t.ReversalReason = Cut(reason, 1000);
        if (approval)
        {
            t.StatusCode = ReversalPending;
            await db.SaveChangesAsync(ct);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == t.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(ReverseApproval, t.RepaymentTxnId, t.RepaymentNumber, $"Reverse bank transfer {t.RepaymentNumber}",
                t.ReceiptAmount, client, dto.PickedApprover), ct);
        }
        else await poster.ReverseAsync(t, Me, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(repaymentTxnId, ct);
    }

    public async Task<ColUploadFile> ProofAsync(long repaymentTxnId, CancellationToken ct)
    {
        var d = await db.Set<ColRepaymentDocument>().AsNoTracking().FirstOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, ct)
            ?? throw new NotFoundException("This bank transfer has no proof of payment.");
        return new ColUploadFile(d.FileName, d.MimeType, d.FileBlob);
    }

    private static string? Trim(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];
}

/// <summary>
/// A bank transfer's posting and the second user's decision.
/// </summary>
public sealed class ColBankTransferPosting(ICapitraDbContext db, IClock clock, ProductActionPosting posting, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay)
{
    /// <summary>Approve posts, Reject cancels. Never by the user who saved it. The caller's transaction holds it.</summary>
    public async Task DecideAsync(ColRepaymentTransaction t, string action, string user, string? reason, CancellationToken ct, bool checkMaker = true)
    {
        if (t.StatusCode != ColBankTransferService.PendingApproval) throw new BusinessRuleException($"Bank transfer {t.RepaymentNumber} is not waiting for approval.");
        if (checkMaker && string.Equals(t.CreatedBy, user, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You saved this bank transfer. Another user must approve or reject it.");
        var sources = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == t.RepaymentTxnId).ToListAsync(ct);
        if (string.Equals(action, "ACCEPT", StringComparison.OrdinalIgnoreCase))
        {
            t.StatusCode = "UNALLOCATED";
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
            t.ReversalReason = reason ?? "Rejected.";
            foreach (var s in sources) s.StatusCode = "CANCELLED";
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>A reversal's Approve reverses it; Reject leaves the transfer as it was. Never by the user who asked for it.</summary>
    public async Task DecideReversalAsync(ColRepaymentTransaction t, string action, string user, CancellationToken ct, bool checkMaker = true)
    {
        if (checkMaker && string.Equals(t.ReversalRequestedBy, user, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You asked for this reversal. Another user must approve or reject it.");
        if (string.Equals(action, "ACCEPT", StringComparison.OrdinalIgnoreCase)) await ReverseAsync(t, user, ct);
        else
        {
            t.StatusCode = "UNALLOCATED";
            t.ReversalRequestedBy = null;
            t.ReversalRequestedAt = null;
            t.ReversalReason = null;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The opposite GL (the rule of "Bank transfer reversal", CAP-COL), and the account's and the customer's own balances down. The caller saves.</summary>
    public async Task ReverseAsync(ColRepaymentTransaction t, string user, CancellationToken ct)
    {
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == t.DepositAccountId, ct);
        var gl = account.ErpAccountCode?.Trim() ?? throw new BusinessRuleException("The account has no GL account. Set it on the Banks page first.");
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == t.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var date = await businessDay.PostingDateAsync(ct);
        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.BankTransferReversal,
                new ProductActionDocument("COL_BANK_TRANSFER", t.RepaymentTxnId.ToString(CultureInfo.InvariantCulture), t.RepaymentNumber, date,
                    t.CurrencyCode ?? FctCollectionRepaymentService.CurrencyCode, $"Bank transfer {t.RepaymentNumber} reversed - {client}"),
                [(gl, code => code == "TRANSFER_AMOUNT" ? t.ReceiptAmount : null)], ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was saved: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        t.ReversalGlTranSetId = ts;
        t.StatusCode = ColBankTransferService.Reversed;
        t.ReversedBy = user;
        t.ReversedAt = clock.UtcNow;
        foreach (var s in await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == t.RepaymentTxnId).ToListAsync(ct)) s.StatusCode = "CANCELLED";
        await TrsAccountBook.MoveAsync(db, account.AccountId, date, -t.ReceiptAmount, TrsAccountBook.BankTransferReversed, t.RepaymentNumber,
            $"Bank transfer {t.RepaymentNumber} reversed - {client}", ts, ct);
        await ColCustomerAccountBook.MoveAsync(db, t.ClientId, date, -t.ReceiptAmount, ColCustomerAccountBook.BankTransferReversed, t.RepaymentTxnId,
            t.RepaymentNumber, "Bank transfer reversed", ts, ct);
    }

    /// <summary>The GL (the rule of "Bank transfer receipt", CAP-COL) and the account's own balance, together. The caller saves.</summary>
    public async Task<string> PostAsync(ColRepaymentTransaction t, CancellationToken ct)
    {
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == t.DepositAccountId, ct);
        var gl = account.ErpAccountCode?.Trim() ?? throw new BusinessRuleException("The account has no GL account. Set it on the Banks page first.");
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == t.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var date = await businessDay.PostingDateAsync(ct);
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
        // the customer's account with us goes up with it (Ahmed, 11 Dec 2026)
        await ColCustomerAccountBook.MoveAsync(db, t.ClientId, date, t.ReceiptAmount, ColCustomerAccountBook.BankTransfer, t.RepaymentTxnId, t.RepaymentNumber,
            "Bank transfer received", ts, ct);
        return ts;
    }
}
