using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Wfe;

/// <summary>
/// WFE_APPROVAL_TYPES (agreed with Ahmed, 19 Dec 2026, Previews 42b, 42c and 42e): an action that needs a second user, and who approves it.
/// Every such action goes through the generic Approval workflow to the Inbox. Set on the Approvals tab of the module's settings card; a change
/// waits for another user (PENDING_JSON).
/// </summary>
public class WfeApprovalType : AuditableEntity
{
    public long ApprovalTypeId { get; set; }

    /// <summary>The module whose settings card shows it (TRS, COL, ...).</summary>
    public string ModuleCode { get; set; } = string.Empty;

    /// <summary>The approval's code, e.g. TRS_TRANCHE_ACTIVATE; the module's handler carries it out.</summary>
    public string TypeCode { get; set; } = string.Empty;

    public string TypeName { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Needs approval: No carries the action out at once (not allowed when IsAlways).</summary>
    public bool IsRequired { get; set; } = true;

    /// <summary>Always needs approval; only its role can change (e.g. Transaction Posting).</summary>
    public bool IsAlways { get; set; }

    /// <summary>The role whose members approve (SEC_ROLES.ROLE_NAME).</summary>
    public string ApproverRole { get; set; } = string.Empty;

    /// <summary>Yes: the maker picks a user of the role when asking; the role stays the fallback.</summary>
    public bool IsMakerPicks { get; set; }

    /// <summary>The approver attaches a document (e.g. going above a bank rule).</summary>
    public bool IsDocumentNeeded { get; set; }

    public int SortOrder { get; set; }

    /// <summary>A change waiting for another user: {"isRequired":..,"approverRole":..,"isMakerPicks":..,"reason":..}.</summary>
    public string? PendingJson { get; set; }

    public string? PendingBy { get; set; }

    public DateTime? PendingAt { get; set; }
}
