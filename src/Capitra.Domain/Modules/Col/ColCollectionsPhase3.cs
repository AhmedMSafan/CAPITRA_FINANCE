using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_ASSIGN_RULES (Collections Phase 3 A, agreed with Ahmed, 18 Dec 2026): how End of Day (and a supervisor's Assign automatically now) gives
/// an overdue finance not assigned by hand a collector. The first approved active rule by ORDER_NO the finance matches decides. A new rule is
/// not in force until a second user approves it (IS_APPROVED); a change of an approved rule waits in PENDING_JSON until approved.
/// </summary>
public class ColAssignRule : AuditableEntity
{
    public long RuleId { get; set; }

    public int OrderNo { get; set; }

    public string RuleName { get; set; } = string.Empty;

    public int? DaysFrom { get; set; }

    public int? DaysTo { get; set; }

    public decimal? AmountFrom { get; set; }

    public decimal? AmountTo { get; set; }

    /// <summary>ADM_PRODUCTS.PRODUCT_CODE; none: any product.</summary>
    public string? ProductCode { get; set; }

    /// <summary>Governorate codes of the national ID, comma separated; none: any.</summary>
    public string? Governorates { get; set; }

    /// <summary>The collectors' user names, comma separated.</summary>
    public string Collectors { get; set; } = string.Empty;

    /// <summary>FEWEST (the collector with the fewest finances) or ROTATE (in turn).</summary>
    public string PickCode { get; set; } = "FEWEST";

    public int? MaxPerCollector { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsApproved { get; set; }

    /// <summary>ROTATE: the collector picked last.</summary>
    public string? LastPicked { get; set; }

    /// <summary>A change waiting for approval: the rule's new values (JSON).</summary>
    public string? PendingJson { get; set; }

    public string? PendingBy { get; set; }

    public DateTime? PendingAt { get; set; }

    public string? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }
}

/// <summary>
/// COL_VISITS (Collections Phase 3 B, 18 Dec 2026): a field visit a supervisor plans for a collector; the collector records the result, which is
/// logged as a Visit contact (and a promise to pay when one is made). STATUS_CODE PLANNED, DONE or CANCELLED.
/// </summary>
public class ColVisit : AuditableEntity
{
    public long VisitId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public DateOnly VisitDate { get; set; }

    public string CollectorUserName { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string StatusCode { get; set; } = "PLANNED";

    public string? OutcomeCode { get; set; }

    public string? ResultNote { get; set; }

    public DateTime? DoneAt { get; set; }

    public string? DoneBy { get; set; }

    /// <summary>The Visit contact logged by the result; the contact (and its promise) count for the visit's collector in performance.</summary>
    public long? ContactId { get; set; }
}

/// <summary>
/// COL_REPOSSESSIONS (Collections Phase 3 C, 18 Dec 2026): taking back and selling the goods of a consumer finance. A supervisor opens it (PENDING),
/// a second user approves it (APPROVED, REPOSSESSED_ON: End of Day stops interest and late fees from then), the goods taken back are recorded
/// (TAKEN), and their sale, approved by a second user, settles the finance in full (SOLD): a shortfall to Finance Resale Losses, a surplus to the
/// customer's account or our income (SURPLUS_RULE, the product's default unless changed on the sale). REJECTED: not approved.
/// </summary>
public class ColRepossession : AuditableEntity
{
    public long RepossessionId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public string StatusCode { get; set; } = "PENDING";

    public string Reason { get; set; } = string.Empty;

    public DateOnly OpenedDate { get; set; }

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? DecisionComment { get; set; }

    public DateOnly? RepossessedOn { get; set; }

    public decimal? OwedAtRepossession { get; set; }

    public DateOnly? TakenDate { get; set; }

    public string? Storage { get; set; }

    public string? ConditionCode { get; set; }

    public decimal? EstimatedValue { get; set; }

    public DateOnly? SaleDate { get; set; }

    public string? Buyer { get; set; }

    public decimal? SalePrice { get; set; }

    /// <summary>TRS_BANK_ACCOUNTS: the account the buyer paid into.</summary>
    public long? AccountId { get; set; }

    /// <summary>CUSTOMER or INCOME.</summary>
    public string? SurplusRule { get; set; }

    /// <summary>PENDING (the sale waits for a second user) or POSTED.</summary>
    public string? SaleStatusCode { get; set; }

    public string? SaleBy { get; set; }

    public string? SaleApprovedBy { get; set; }

    public DateTime? SaleApprovedAt { get; set; }

    public decimal? ResaleLoss { get; set; }

    public decimal? Surplus { get; set; }

    public string? GlTranSetId { get; set; }

    /// <summary>A reversal after approval (Ahmed, 22 Dec 2026): PENDING while it waits for approval, REVERSED once done; null otherwise.</summary>
    public string? ReversalStatusCode { get; set; }

    /// <summary>What is reversed: REPOSSESSION (approved or goods taken back, not sold) or SALE (the sale and the finance's closing).</summary>
    public string? ReversalKindCode { get; set; }

    public string? ReversalReason { get; set; }

    public string? ReversalRequestedBy { get; set; }

    public DateTime? ReversalRequestedAt { get; set; }

    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }
}
