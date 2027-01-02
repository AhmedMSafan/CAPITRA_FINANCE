using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_PENDING_ACTIONS (Ahmed, 20 Dec 2026): a Collection action that waits for approval in the Inbox (paying dues, returned cheque results, a
/// legal fee). The request is kept as it was entered (PAYLOAD_JSON) and carried out on approval; the money it takes from payment sources is held
/// (HOLDS_JSON, and HELD_AMOUNT on each source) until then.
/// </summary>
public class ColPendingAction : AuditableEntity
{
    public long ActionId { get; set; }

    /// <summary>The approval type: COL_PAY_DUE, COL_CHEQUE_RESULTS or COL_LEGAL_FEE.</summary>
    public string TypeCode { get; set; } = string.Empty;

    /// <summary>What the request is: DUE, FINANCE, CHEQUES or LEGAL_FEE.</summary>
    public string KindCode { get; set; } = string.Empty;

    public long? ClientId { get; set; }

    public string Reference { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public decimal? Amount { get; set; }

    public string PayloadJson { get; set; } = string.Empty;

    public string? HoldsJson { get; set; }

    /// <summary>PENDING, APPROVED or REJECTED.</summary>
    public string StatusCode { get; set; } = "PENDING";

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? ResultText { get; set; }
}
