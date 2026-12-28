using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Lnd;

/// <summary>
/// A consumer finance cancelled after delivery (Ahmed, 28 Dec 2026; RFP 4.F.8 cooling-off and 4.G.7 merchant return after payout): the customer
/// gave the goods back to the supplier. Asked on the finance page, approved in the Inbox. On approval the booking is reversed, the supplier's
/// commission clawed back, interest accrued and the provision reversed, the customer's insurance and down payment given back (fees kept), and
/// the finance is CANCELLED. When the supplier was paid, it owes back the net it was paid (SupplierRefundAmount), paid in Pay Customer Dues.
/// ReasonCode COOLING_OFF, FAULTY or NOT_DELIVERED; StatusCode PENDING, APPROVED or REJECTED.
/// </summary>
public class LndCfCancellation : AuditableEntity
{
    public long CancellationId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    /// <summary>The supplier (a CRM customer) that owes the refund, when it was paid.</summary>
    public long? SupplierClientId { get; set; }

    public string ReasonCode { get; set; } = string.Empty;

    public DateOnly ReturnDate { get; set; }

    public string? Notes { get; set; }

    public string StatusCode { get; set; } = "PENDING";

    public string RequestedBy { get; set; } = string.Empty;

    public DateTime RequestedAt { get; set; }

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? DecisionNotes { get; set; }

    public DateOnly? CancelledDate { get; set; }

    public decimal CommissionAmount { get; set; }

    public decimal SupplierRefundAmount { get; set; }

    public decimal SupplierRefundPaidAmount { get; set; }

    public DateTime? SupplierRefundPaidAt { get; set; }

    /// <summary>The GL transaction sets of the approval, comma separated.</summary>
    public string? GlTranSetIds { get; set; }

    // what the approval did, shown on the finance (28 Dec 2026): each step's GL and amounts
    public string? BookingGlTranSetId { get; set; }

    public string? CommissionGlTranSetId { get; set; }

    public string? AccrualGlTranSetId { get; set; }

    public string? ProvisionGlTranSetId { get; set; }

    public decimal InterestReversedAmount { get; set; }

    public decimal LateFeeReversedAmount { get; set; }

    public decimal ProvisionReleasedAmount { get; set; }

    public decimal InsuranceBackAmount { get; set; }

    public decimal DownPaymentBackAmount { get; set; }

    public decimal FeesKeptAmount { get; set; }

    // the customer paid back at approval (Ahmed, 29 Dec 2026): our account it is paid from, the customer's account, what was paid and its GL
    public long? RefundFromAccountId { get; set; }

    public long? RefundToBankAccountId { get; set; }

    public string? RefundToBankName { get; set; }

    public string? RefundToAccountNo { get; set; }

    public string? RefundToText { get; set; }

    public decimal RefundedAmount { get; set; }

    public string? RefundGlTranSetId { get; set; }

    public string? FileName { get; set; }

    public string? MimeType { get; set; }

    public long? FileSizeBytes { get; set; }

    public string? Sha256Hash { get; set; }

    public byte[]? FileBlob { get; set; }
}

/// <summary>A part of a supplier's refund paid from one of its payment sources (Pay Customer Dues).</summary>
public class LndCfCancellationPayment : AuditableEntity
{
    public long CancellationPaymentId { get; set; }

    public long CancellationId { get; set; }

    public long ClientId { get; set; }

    public long RepaymentSourceId { get; set; }

    public long RepaymentTxnId { get; set; }

    public DateOnly PaymentDate { get; set; }

    public decimal PaymentAmount { get; set; }

    public string? GlTranSetId { get; set; }
}
