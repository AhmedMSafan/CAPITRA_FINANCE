using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_CREDIT_FACILITIES: copy of FINOVA TRS_CREDIT_FACILITIES (APEX), all columns kept.
/// </summary>
public class TrsCreditFacility : AuditableEntity
{
    public long FacilityId { get; set; }

    public long CompanyId { get; set; }

    public string FacilityRef { get; set; } = string.Empty;

    public long BankId { get; set; }

    public string FacilityTypeCode { get; set; } = string.Empty;

    public string CurrencyCode { get; set; } = "EGP";

    public decimal ApprovedLimit { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal AvailableBalance { get; set; }

    /// <summary>One of: FIXED, FLOATING.</summary>
    public string InterestRateType { get; set; } = string.Empty;

    public string? BaseRateCode { get; set; }

    public decimal? MarginBps { get; set; }

    public decimal? AllInRatePct { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly MaturityDate { get; set; }

    public int? GracePeriodMonths { get; set; }

    public string? AmortizationType { get; set; }

    public string? SecurityDescriptionEn { get; set; }

    public string? SecurityDescriptionAr { get; set; }

    /// <summary>One of: TERM_SHEET, ACTIVE, EXPIRED, UNDER_RENEWAL, SUSPENDED, CLOSED.</summary>
    public string FacilityStatus { get; set; } = "ACTIVE";

    public string? FraRegistrationRef { get; set; }

    public long? TermSheetDocId { get; set; }

    public long? SignedContractDocId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsRevolving { get; set; } = true;

    public decimal NfaUtilizedAmount { get; set; }

    /// <summary>One of: ACTUAL_360, ACTUAL_365, THIRTY_360.</summary>
    public string InterestDayBasisCode { get; set; } = "ACTUAL_360";

    public string? RepaymentFrequencyCode { get; set; }

    /// <summary>One of: MANUAL_BANK_DATE, DUE_DATE, PREVIOUS_WORKING_DAY, NEXT_WORKING_DAY.</summary>
    public string BankCollectionPolicyCode { get; set; } = "MANUAL_BANK_DATE";

    /// <summary>One of: DAILY, MONTHLY, DAILY_MONTHLY_JE.</summary>
    public string AccrualFrequencyCode { get; set; } = "DAILY_MONTHLY_JE";

    /// <summary>One of: POST_IMMEDIATELY, STORE_ONLY, POST_ON_APPROVAL.</summary>
    public string AdjustmentPostingModeCode { get; set; } = "POST_IMMEDIATELY";

    public decimal ReservedBalance { get; set; }

    /// <summary>Yes: the facility uses its bank's default rate. No: its own rate below (agreed with Ahmed, 10 Dec 2026).</summary>
    public bool IsBankRateUsed { get; set; } = true;

    /// <summary>ADM_RATE_INDEXES: the facility's own base rate when it overrides the bank's and the rate is floating.</summary>
    public long? RateIndexId { get; set; }

    /// <summary>The facility's own margin in percent, added to the base rate; can be negative. A fixed rate is kept in AllInRatePct.</summary>
    public decimal? MarginPct { get; set; }

    /// <summary>The limit fee in percent a year, accrued every day by the night batch (agreed with Ahmed, 11 Dec 2026); none when null or 0.</summary>
    public decimal? LimitFeePct { get; set; }

    /// <summary>What the limit fee is worked on. One of: TOTAL_LIMIT (the approved limit), UNUSED (the limit less the Active tranches).</summary>
    public string? LimitFeeBaseCode { get; set; }

    /// <summary>The facility's own limit fee due (Ahmed, 11 Dec 2026): raised by the night batch's accrual, cut by fees paid.</summary>
    public decimal LimitFeeDueAmount { get; set; }

    /// <summary>
    /// The current account every payment from this limit goes out of (Ahmed, 19 Dec 2026): the bank's, in the limit's currency. Its tranches are
    /// received into it. It cannot change once the limit is used.
    /// </summary>
    public long? PaymentAccountId { get; set; }

    /// <summary>
    /// The limit's approval (Ahmed, 19 Dec 2026, module setting TRS.LIMIT_SECOND_USER): APPROVED, NEW (a new limit waiting for another user; it
    /// cannot pay or receive a tranche) or REJECTED (closed).
    /// </summary>
    public string ApprovalStatusCode { get; set; } = "APPROVED";

    /// <summary>A change to an approved limit waiting for another user (the edited values as JSON); the approved values stay in force until then.</summary>
    public string? PendingJson { get; set; }

    /// <summary>Who saved the new limit or the change waiting for approval.</summary>
    public string? PendingBy { get; set; }

    public DateTime? PendingAt { get; set; }
}
