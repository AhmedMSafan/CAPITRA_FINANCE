using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_PAYMENT_REVERSALS (Ahmed, 15 Dec 2026, Preview 7): a request to reverse a payment made in Collection › Pay Customer Dues, of a
/// finance (KIND_CODE FIN), of a consumer finance claim (CF) or of a returned cheque charge (CHQ, 15 Dec 2026: LOAN_ID empty, CHARGE_ID set), identified by its GL transaction set. One user asks with a reason, another
/// approves (the reversal is done then) or rejects; the one who asked can withdraw it while it waits.
/// </summary>
public class ColPaymentReversal : AuditableEntity
{
    public long ReversalId { get; set; }

    public string KindCode { get; set; } = string.Empty;

    public long? LoanId { get; set; }

    public long? ChargeId { get; set; }

    public long ClientId { get; set; }

    public string PaymentGlTranSetId { get; set; } = string.Empty;

    public DateOnly PaymentDate { get; set; }

    public decimal Amount { get; set; }

    public string Reason { get; set; } = string.Empty;

    /// <summary>PENDING, APPROVED (reversed), REJECTED or WITHDRAWN.</summary>
    public string StatusCode { get; set; } = "PENDING";

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? DecisionNotes { get; set; }

    /// <summary>What the reversal did (GL journals reversed, sources released), once approved.</summary>
    public string? ResultNote { get; set; }
}
