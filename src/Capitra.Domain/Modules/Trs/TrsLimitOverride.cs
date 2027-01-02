using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// A payment from a bank limit that goes above a business-line rule set to Needs approval (Ahmed, 19 Dec 2026): it waits in the Inbox (approval
/// type "Going above a rule"), where the approver attaches the document that allows it. One per payment: a consumer finance (LoanId) or a
/// factoring disbursement (DisbursementId). StatusCode PENDING, APPROVED, REJECTED or WITHDRAWN (the source was changed).
/// </summary>
public class TrsLimitOverride : AuditableEntity
{
    public long OverrideId { get; set; }

    public long FacilityId { get; set; }

    public string BusinessLineCode { get; set; } = string.Empty;

    public long? LoanId { get; set; }

    public long? DisbursementId { get; set; }

    /// <summary>A purchased portfolio paying its developer (Mortgage, 31 Dec 2026).</summary>
    public long? PortfolioId { get; set; }

    /// <summary>The payment from the limit.</summary>
    public decimal Amount { get; set; }

    /// <summary>The business line's share of the limit, and what it had used before this payment.</summary>
    public decimal ShareAmount { get; set; }

    public decimal UsedBefore { get; set; }

    public string? Reference { get; set; }

    public string StatusCode { get; set; } = "PENDING";

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }
}
