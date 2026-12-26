using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_REPAYMENT_TRANSACTIONS: copy of FINOVA FNV_REPAYMENT_TRANSACTIONS (APEX), all columns kept. The Collection module is shared by
/// every business line (Ahmed, 11 Nov 2026): BUSINESS_LINE_CODE says whose receipt it is, and each business line keeps its own
/// allocations (factoring: FCT_REPAYMENT_ALLOCATIONS).
/// </summary>
public class ColRepaymentTransaction : AuditableEntity
{
    public long RepaymentTxnId { get; set; }

    /// <summary>The business line the receipt belongs to (ADM_LKP_BUSINESS_LINES): FACTORING today, then the lending lines.</summary>
    public string BusinessLineCode { get; set; } = BusinessLines.Factoring;

    public string RepaymentNumber { get; set; } = string.Empty;

    public long ClientId { get; set; }

    public long LegalEntityId { get; set; }

    public long? AgreementId { get; set; }

    /// <summary>One of: CHEQUE, BANK_TRANSFER, CREDIT_BALANCE.</summary>
    public string RepaymentMethod { get; set; } = string.Empty;

    public DateOnly TransactionDate { get; set; }

    public DateOnly ValueDate { get; set; }

    public long? CurrencyId { get; set; }

    public string? CurrencyCode { get; set; }

    public decimal ReceiptAmount { get; set; }

    public decimal AllocatedAmount { get; set; }

    /// <summary>
    /// The part of AllocatedAmount sent back to the customer by a refund (Ahmed, 26 Dec 2026): a refund is not a use, so screens show
    /// Used = AllocatedAmount − RefundedAmount and Refunded on its own. AllocatedAmount still counts it, so what is left to use is unchanged.
    /// </summary>
    public decimal RefundedAmount { get; set; }

    public long? SourceGlAccountId { get; set; }

    public string? BankStatementReference { get; set; }

    public string? ExternalReference { get; set; }

    /// <summary>One of: PENDING_APPROVAL, UNALLOCATED (posted, nothing allocated yet), PARTIALLY_ALLOCATED, ALLOCATED, CANCELLED.</summary>
    public string StatusCode { get; set; } = "UNALLOCATED";

    public long? AccountingEventId { get; set; }

    public bool IsGlPosted { get; set; }

    public string? GlJournalRef { get; set; }

    public string? ReversalReason { get; set; }

    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }

    public string? Notes { get; set; }

    /// <summary>The GL transaction set of the collection (DR the deposit bank account / CR customer liability), CAP-COL-...</summary>
    public string? GlTranSetId { get; set; }

    /// <summary>TRS_BANK_ACCOUNTS: our current account a bank transfer was paid into (Ahmed, 11 Dec 2026).</summary>
    public long? DepositAccountId { get; set; }

    public string? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }

    /// <summary>A posted bank transfer's reversal (Ahmed, 12 Dec 2026): who asked for it, when, and its GL transaction set.</summary>
    public string? ReversalRequestedBy { get; set; }

    public DateTime? ReversalRequestedAt { get; set; }

    public string? ReversalGlTranSetId { get; set; }
}
