using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Col;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// The customer's account with us (agreed with Ahmed, 11 Dec 2026): money in when a bank transfer is posted or cheques are collected,
/// money out when a claim is paid from those payment sources. Called in the same database transaction as the GL posting (the GL keeps
/// the consolidated 230104 Customer Unallocated Receipts); the balance moves and the movement is recorded. The caller saves.
/// </summary>
public static class ColCustomerAccountBook
{
    public const string BankTransfer = "COL_BANK_TRANSFER";
    public const string BankTransferReversed = "COL_BANK_TRANSFER_REVERSE";
    public const string ChequesCollected = "COL_CHEQUES";
    public const string FactoringClaimPayment = "FCT_CLAIM_PAYMENT";
    public const string CfClaimPayment = "CF_CLAIM_PAYMENT";
    public const string FinancePayment = "LND_INSTALMENT_PAYMENT";
    public const string ReturnedChequeChargePayment = "CHQ_RETURN_CHARGE_PAYMENT";
    public const string LegalFeePayment = "COL_LEGAL_FEE_PAYMENT";
    /// <summary>A Pay Customer Dues payment reversed (15 Dec 2026): the money is the customer's again.</summary>
    public const string PaymentReversed = "COL_PAYMENT_REVERSE";

    /// <summary>The GL account where the customers' money received sits until it is used (230104 Customer Unallocated Receipts).</summary>
    public const string ReceiptsGlAccount = "230104";

    public static async Task MoveAsync(ICapitraDbContext db, long clientId, DateOnly date, decimal amount, string sourceCode, long? repaymentTxnId,
        string? sourceRef, string? description, string? glTranSetId, CancellationToken ct)
    {
        if (amount == 0) return;
        var account = db.Set<ColCustomerAccount>().Local.FirstOrDefault(x => x.ClientId == clientId)
            ?? await db.Set<ColCustomerAccount>().SingleOrDefaultAsync(x => x.ClientId == clientId, ct);
        if (account is null)
        {
            account = new ColCustomerAccount { ClientId = clientId, CurrencyCode = FctCollectionRepaymentService.CurrencyCode };
            db.Set<ColCustomerAccount>().Add(account);
            await db.SaveChangesAsync(ct);
        }
        account.BalanceAmount += amount;
        account.LastMovementDate = date;
        db.Set<ColCustomerAccountMovement>().Add(new ColCustomerAccountMovement
        {
            CustomerAccountId = account.CustomerAccountId, MovementDate = date, Amount = amount, BalanceAfterAmount = account.BalanceAmount, SourceCode = sourceCode,
            RepaymentTxnId = repaymentTxnId, SourceRef = Cut(sourceRef, 100), Description = Cut(description, 240), GlTranSetId = glTranSetId,
        });
    }

    private static string? Cut(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
