using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_BANKS: copy of FINOVA TRS_BANKS (APEX), all columns kept.
/// </summary>
public class TrsBank : AuditableEntity
{
    public long BankId { get; set; }

    public long CompanyId { get; set; } = 1;

    public string BankCode { get; set; } = string.Empty;

    public string BankNameEn { get; set; } = string.Empty;

    public string BankNameAr { get; set; } = string.Empty;

    public string? CbeCode { get; set; }

    public string? SwiftBic { get; set; }

    public string? FraRegistrationNo { get; set; }

    public string? RelationshipManagerName { get; set; }

    public string? RelationshipManagerEmail { get; set; }

    public string? RelationshipManagerPhone { get; set; }

    /// <summary>One of: CURRENT, EXPIRING, EXPIRED, PENDING.</summary>
    public string KycStatus { get; set; } = "CURRENT";

    public DateOnly? KycReviewDate { get; set; }

    public DateOnly? KycExpiryDate { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// One list of banks (Ahmed, 25 Dec 2026): true for a bank we work with (our accounts, facilities, rates, GL); false for any other bank in
    /// Egypt, kept for cheques and the customer's bank on a refund. Treasury screens show only the banks we work with.
    /// </summary>
    public bool IsWorkingWith { get; set; } = true;

    // ---- the bank's default rate (agreed with Ahmed, 10 Dec 2026): a new facility uses it unless the facility overrides it

    /// <summary>One of: FLOATING (base rate from Admin rate indexes + margin), FIXED.</summary>
    public string RateTypeCode { get; set; } = "FLOATING";

    /// <summary>ADM_RATE_INDEXES: the base rate of a floating rate; each day uses the value in force that day.</summary>
    public long? RateIndexId { get; set; }

    /// <summary>Added to the base rate, in percent; can be negative.</summary>
    public decimal? MarginPct { get; set; }

    /// <summary>The rate of a fixed rate, in percent a year.</summary>
    public decimal? FixedRatePct { get; set; }

    /// <summary>One of: ACTUAL_365, ACTUAL_360, THIRTY_360.</summary>
    public string InterestDayBasisCode { get; set; } = "ACTUAL_365";

    /// <summary>How often the bank takes its interest. One of: MONTHLY, QUARTERLY, SEMI_ANNUAL, AT_MATURITY.</summary>
    public string? InterestPaymentCode { get; set; }

    // ---- the bank's GL accounts (agreed with Ahmed, 10 Dec 2026); the display balances are read from them

    /// <summary>Liability: the tranches received from this bank and not repaid yet (e.g. 220111 Bank Loan - NBE - Principal).</summary>
    public string? PrincipalGlCode { get; set; }

    /// <summary>Liability: interest accrued every day and not paid yet (e.g. 210111 Accrued Interest Payable - NBE).</summary>
    public string? InterestPayableGlCode { get; set; }

    /// <summary>P&amp;L: the cost of this bank's money (e.g. 510111 Interest Expense - NBE).</summary>
    public string? InterestExpenseGlCode { get; set; }

    /// <summary>Liability: limit fees accrued every day and not paid yet (e.g. 210151 Accrued Facility Fees Payable - NBE; 11 Dec 2026).</summary>
    public string? FeesPayableGlCode { get; set; }
}
