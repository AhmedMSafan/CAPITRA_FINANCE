using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_CUSTOMER_ACCOUNTS (agreed with Ahmed, 11 Dec 2026): the customer's account with us. A bank transfer posted or cheques collected
/// raise it; a claim paid from those payment sources lowers it. The GL keeps the consolidated balance (230104 Customer Unallocated
/// Receipts); each customer keeps their own part here, updated with the GL posting in the same database transaction.
/// </summary>
public class ColCustomerAccount : AuditableEntity
{
    public long CustomerAccountId { get; set; }

    public long ClientId { get; set; }

    public string CurrencyCode { get; set; } = "EGP";

    public decimal BalanceAmount { get; set; }

    public DateOnly? LastMovementDate { get; set; }
}

/// <summary>COL_CUSTOMER_ACCOUNT_MOVEMENTS: the customer account's history, each movement with the balance after it.</summary>
public class ColCustomerAccountMovement : AuditableEntity
{
    public long MovementId { get; set; }

    public long CustomerAccountId { get; set; }

    public DateOnly MovementDate { get; set; }

    /// <summary>+ money in, - money out.</summary>
    public decimal Amount { get; set; }

    public decimal BalanceAfterAmount { get; set; }

    /// <summary>COL_BANK_TRANSFER, COL_CHEQUES, FCT_CLAIM_PAYMENT, CF_CLAIM_PAYMENT.</summary>
    public string SourceCode { get; set; } = string.Empty;

    /// <summary>The repayment number of the payment source.</summary>
    public string? SourceRef { get; set; }

    public string? Description { get; set; }

    public long? RepaymentTxnId { get; set; }

    public string? GlTranSetId { get; set; }
}
