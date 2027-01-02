using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_FACILITY_FEE_ACCRUALS: a facility's limit fee for one day (agreed with Ahmed, 11 Dec 2026): the base of that day (the whole limit,
/// or the limit less the Active tranches) × the fee % ÷ the bank's day basis, posted by the night batch (Dr 510102 Facility Charges /
/// Cr the bank's accrued facility fees payable) under that day's CAP-TRS set. One row per facility and day.
/// </summary>
public class TrsFacilityFeeAccrual : AuditableEntity
{
    public long FeeAccrualId { get; set; }

    public long FacilityId { get; set; }

    public DateOnly AccrualDate { get; set; }

    /// <summary>One of: TOTAL_LIMIT, UNUSED.</summary>
    public string FeeBaseCode { get; set; } = "TOTAL_LIMIT";

    public decimal BaseAmount { get; set; }

    /// <summary>The fee in percent a year.</summary>
    public decimal FeePct { get; set; }

    /// <summary>One of: ACTUAL_365, ACTUAL_360, THIRTY_360.</summary>
    public string DayBasisCode { get; set; } = "ACTUAL_365";

    public decimal FeeAmount { get; set; }

    public string? GlTranSetId { get; set; }
}
