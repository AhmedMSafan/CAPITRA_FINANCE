using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_LIMIT_USAGES (agreed with Ahmed, 19 Dec 2026): what a payment took from a bank limit, per tranche and business line. A payment funded
/// from several tranches has one row per tranche. RESERVED holds the room while the payment waits, USED once it is paid, RELEASED when the
/// payment is cancelled or its source changed. The limit's, each tranche's and each business line's used amount is the sum of the RESERVED and
/// USED rows; a business line's share (its rule on the limit) is checked against it.
/// </summary>
public class TrsLimitUsage : AuditableEntity
{
    public long UsageId { get; set; }

    public long FacilityId { get; set; }

    public long TrancheId { get; set; }

    /// <summary>The business line the payment is for (ADM business line code).</summary>
    public string BusinessLineCode { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    /// <summary>One of: RESERVED, USED, RELEASED.</summary>
    public string StatusCode { get; set; } = "RESERVED";

    public DateOnly UsageDate { get; set; }

    /// <summary>The consumer finance paid (LND_LOANS), when it is one.</summary>
    public long? LoanId { get; set; }

    /// <summary>The factoring disbursement paid (FCT_DISBURSEMENTS), when it is one.</summary>
    public long? DisbursementId { get; set; }

    /// <summary>A purchased portfolio paying its developer (Mortgage, 31 Dec 2026).</summary>
    public long? PortfolioId { get; set; }

    /// <summary>The finance or disbursement number, for the list.</summary>
    public string? Reference { get; set; }

    public string? GlTranSetId { get; set; }
}
