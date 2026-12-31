using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>
/// Each current account's own balance (agreed with Ahmed, 11 Dec 2026): the GL keeps the consolidated balance of its GL account, which
/// several current accounts can share; the account keeps its own part in TRS_BANK_ACCOUNTS.CURRENT_BALANCE. Every posting that moves
/// money in or out of an account calls <see cref="MoveAsync"/> in the same database transaction as the GL posting, so the two never part:
/// the balance goes up or down and the movement is written to TRS_BANK_ACCOUNT_MOVEMENTS (its history). The caller saves.
/// </summary>
public static class TrsAccountBook
{
    public const string TrancheIn = "TRS_TRANCHE";
    public const string TrancheReversed = "TRS_TRANCHE_REVERSE";
    public const string FactoringPayment = "FCT_DISBURSE";
    public const string BankDrawdown = "BANK_DRAWDOWN";
    public const string SupplierTransfer = "RF_TRANSFER";
    public const string BankTransferIn = "COL_BANK_TRANSFER";
    public const string BankTransferReversed = "COL_BANK_TRANSFER_REVERSE";
    public const string ChequesCollected = "COL_CHEQUES";
    public const string CfSupplierPayment = "CF_SUPPLIER_PAYMENT";

    /// <summary>A purchased portfolio's developer paid (Mortgage, 31 Dec 2026).</summary>
    public const string MtgDeveloperPayment = "MTG_DEVELOPER_PAYMENT";
    public const string ReturnedChequeCharge = "CHQ_RETURN_CHARGE";

    /// <summary>Money in (+) or out (-) of one current account: its balance moves and the movement is recorded.</summary>
    public static async Task MoveAsync(ICapitraDbContext db, long accountId, DateOnly date, decimal amount, string sourceCode, string? sourceRef,
        string? description, string? glTranSetId, CancellationToken cancellationToken)
    {
        if (amount == 0) return;
        var account = await db.Set<TrsBankAccount>().SingleOrDefaultAsync(x => x.AccountId == accountId, cancellationToken)
            ?? throw new NotFoundException($"Current account {accountId} was not found.");
        account.CurrentBalance += amount;
        db.Set<TrsBankAccountMovement>().Add(new TrsBankAccountMovement
        {
            AccountId = accountId, MovementDate = date, Amount = amount, BalanceAfterAmount = account.CurrentBalance, SourceCode = sourceCode,
            SourceRef = Cut(sourceRef, 100), Description = Cut(description, 240), GlTranSetId = glTranSetId,
        });
    }

    private static string? Cut(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
