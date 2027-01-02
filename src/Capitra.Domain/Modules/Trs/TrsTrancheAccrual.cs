using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Trs;

/// <summary>
/// TRS_TRANCHE_ACCRUALS: a tranche's interest for one day (agreed with Ahmed, 11 Dec 2026): outstanding × the rate of that day ÷ the
/// bank's day basis, posted by the night batch (Dr interest expense / Cr accrued interest payable) under that day's CAP-TRS set.
/// One row per tranche and day, so no day is accrued twice.
/// </summary>
public class TrsTrancheAccrual : AuditableEntity
{
    public long AccrualId { get; set; }

    public long TrancheId { get; set; }

    public DateOnly AccrualDate { get; set; }

    public decimal OutstandingAmount { get; set; }

    /// <summary>The all-in rate of the day, in percent a year.</summary>
    public decimal RatePct { get; set; }

    /// <summary>One of: ACTUAL_365, ACTUAL_360, THIRTY_360.</summary>
    public string DayBasisCode { get; set; } = "ACTUAL_365";

    public decimal InterestAmount { get; set; }

    public string? GlTranSetId { get; set; }
}
