using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Lnd;

/// <summary>
/// LND_HARDSHIP_CASES (Ahmed, 22 Dec 2026): a customer in hardship on an active finance, from a date to a date, approved in the Inbox. While it is
/// open, its Stop late fees switch keeps End of Day from charging new late fees, and Collections pauses the reminders and the next legal steps.
/// It ends on its own after its end date, or early by an approved change; nothing is charged back for the days it stopped.
/// </summary>
public class LndHardshipCase : AuditableEntity
{
    public long HardshipCaseId { get; set; }

    public long LoanId { get; set; }

    /// <summary>JOB_LOSS, ILLNESS, DEATH_IN_FAMILY, DISASTER or OTHER.</summary>
    public string ReasonCode { get; set; } = string.Empty;

    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string? Notes { get; set; }

    /// <summary>The supporting document, kept with the finance's documents.</summary>
    public long? DocumentId { get; set; }

    public bool IsLateFeeStopped { get; set; }

    /// <summary>PENDING (waits for approval), OPEN, ENDED or REJECTED.</summary>
    public string StatusCode { get; set; } = string.Empty;

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? RejectReason { get; set; }

    public DateOnly? EndedDate { get; set; }

    public string? EndedBy { get; set; }

    public string? EndReason { get; set; }

    /// <summary>A change waiting for approval: STOP_ON, STOP_OFF or END.</summary>
    public string? ChangeCode { get; set; }

    public string? ChangeReason { get; set; }

    public string? ChangeRequestedBy { get; set; }

    public DateTime? ChangeRequestedAt { get; set; }
}

/// <summary>
/// LND_LATE_FEE_WAIVERS (Ahmed, 22 Dec 2026): late fees already charged on a finance's bills, waived from Pay Customer Dues once approved in the
/// Inbox. The approval posts the waiver (the part in suspense out of suspense); a reversal, approved too, puts the fees and the GL back.
/// </summary>
public class LndLateFeeWaiver : AuditableEntity
{
    public long LateFeeWaiverId { get; set; }

    public long LoanId { get; set; }

    public string ReasonCode { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public long? DocumentId { get; set; }

    public decimal WaiverAmount { get; set; }

    /// <summary>The part that was in suspense when it was waived.</summary>
    public decimal SuspenseAmount { get; set; }

    /// <summary>The amount per bill, as JSON: [{"id":instalment id,"no":instalment no,"amount":..}].</summary>
    public string LinesJson { get; set; } = "[]";

    /// <summary>PENDING, APPROVED, REJECTED, REVERSE_PENDING or REVERSED.</summary>
    public string StatusCode { get; set; } = string.Empty;

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? RejectReason { get; set; }

    public DateOnly? WaivedDate { get; set; }

    public string? GlTranSetId { get; set; }

    public string? ReversalReason { get; set; }

    public string? ReversalRequestedBy { get; set; }

    public DateTime? ReversalRequestedAt { get; set; }

    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }
}
