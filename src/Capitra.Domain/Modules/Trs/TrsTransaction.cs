using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_TRANSACTIONS (agreed with Ahmed, 13 Dec 2026; moved into Treasury › Transaction Posting 18 Dec 2026): a built-in transaction (like T24's Funds Transfer), each type with a fixed GL entry.
/// The first type is CAPITAL_INCREASE: Dr the current account's GL / Cr 310101 Share Capital, and the account's own balance goes up.
/// One user saves it (PENDING_APPROVAL); another user approves it (POSTED, GL and balance) or rejects it (REJECTED, with a reason).
/// </summary>
public class TrsTransaction : AuditableEntity
{
    public long TransactionId { get; set; }

    /// <summary>TRS-{year}-{number}.</summary>
    public string TransactionNo { get; set; } = string.Empty;

    /// <summary>CAPITAL_INCREASE, INSURER_PAYMENT or LAWYER_PAYMENT.</summary>
    public string TypeCode { get; set; } = string.Empty;

    /// <summary>Our current account (TRS_BANK_ACCOUNTS) the money goes into or comes out of.</summary>
    public long AccountId { get; set; }

    public string CurrencyCode { get; set; } = "EGP";

    public decimal Amount { get; set; }

    public DateOnly ValueDate { get; set; }

    public string Reference { get; set; } = string.Empty;

    public string? Note { get; set; }

    /// <summary>PENDING_APPROVAL, POSTED or REJECTED.</summary>
    public string StatusCode { get; set; } = "PENDING_APPROVAL";

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? RejectReason { get; set; }

    public string? GlTranSetId { get; set; }

    /// <summary>LAWYER_PAYMENT: the lawyer paid (COL_LKP_LAWYERS); the fees of their cases are paid oldest first on approval.</summary>
    public string? LawyerCode { get; set; }

    /// <summary>A reversal after approval (Ahmed, 22 Dec 2026): PENDING while it waits for approval, REVERSED once done; null otherwise.</summary>
    public string? ReversalStatusCode { get; set; }

    public string? ReversalReason { get; set; }

    public string? ReversalRequestedBy { get; set; }

    public DateTime? ReversalRequestedAt { get; set; }

    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }
}
