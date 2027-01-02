using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_BANK_ACCOUNT_MOVEMENTS (agreed with Ahmed, 11 Dec 2026): every posting that moves money in or out of one of our current accounts.
/// The GL keeps the consolidated balance (several accounts can share one GL account); the account keeps its own balance
/// (TRS_BANK_ACCOUNTS.CURRENT_BALANCE), updated with the GL posting in the same database transaction, and this is its history.
/// </summary>
public class TrsBankAccountMovement : AuditableEntity
{
    public long MovementId { get; set; }

    public long AccountId { get; set; }

    public DateOnly MovementDate { get; set; }

    /// <summary>+ money in, - money out.</summary>
    public decimal Amount { get; set; }

    /// <summary>The account's balance after this movement.</summary>
    public decimal BalanceAfterAmount { get; set; }

    /// <summary>What moved the money: TRS_TRANCHE (activated), TRS_TRANCHE_REVERSE, FCT_DISBURSE, RF_DRAWDOWN, RF_TRANSFER.</summary>
    public string SourceCode { get; set; } = string.Empty;

    /// <summary>The document behind it, e.g. FAC-001 / Tranche 1 or a disbursement number.</summary>
    public string? SourceRef { get; set; }

    public string? Description { get; set; }

    public string? GlTranSetId { get; set; }
}
