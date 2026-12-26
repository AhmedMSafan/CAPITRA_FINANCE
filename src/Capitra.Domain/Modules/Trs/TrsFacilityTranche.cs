using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_FACILITY_TRANCHES: the part of a facility the bank has released (or will release) to us. A facility of 100M may come as a first
/// tranche of 60M now and a second of 40M on request. Only an ACTIVE tranche can be drawn.
/// </summary>
public class TrsFacilityTranche : AuditableEntity
{
    public long TrancheId { get; set; }

    public long FacilityId { get; set; }

    public string TrancheName { get; set; } = string.Empty;

    public decimal TrancheAmount { get; set; }

    /// <summary>One of: DRAFT (not released yet), ACTIVE, CLOSED.</summary>
    public string StatusCode { get; set; } = "DRAFT";

    public DateOnly? ReleasedDate { get; set; }

    public DateOnly? MaturityDate { get; set; }

    public string? Notes { get; set; }

    /// <summary>TRS_BANK_ACCOUNTS: our current account the tranche is paid into (agreed with Ahmed, 10 Dec 2026).</summary>
    public long? AccountId { get; set; }

    /// <summary>The GL transaction set posted when the tranche was activated (CAP-TRS-...): Dr the current account / Cr the bank's principal.</summary>
    public string? GlTranSetId { get; set; }

    /// <summary>The tranche's own principal still owed to the bank (Ahmed, 11 Dec 2026): set when it is activated, cut by repayments.</summary>
    public decimal OutstandingAmount { get; set; }

    /// <summary>
    /// An activation or reversal waiting for another user (Ahmed, 19 Dec 2026, module settings TRS.TRANCHE_ACTIVATE_SECOND_USER and
    /// TRS.TRANCHE_REVERSE_SECOND_USER): ACTIVATE or REVERSE; the GL posts on approval.
    /// </summary>
    public string? PendingActionCode { get; set; }

    /// <summary>The day the tranche was received, for an activation waiting for approval.</summary>
    public DateOnly? PendingDate { get; set; }

    public string? PendingBy { get; set; }

    public DateTime? PendingAt { get; set; }

    /// <summary>The tranche's own interest due (Ahmed, 11 Dec 2026): raised by the night batch's accrual, cut by interest paid.</summary>
    public decimal InterestDueAmount { get; set; }
}
