using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Reg;

/// <summary>
/// Regulatory Reports › the FRA reports (Ahmed, 30 Dec 2026; RFP 6.E.3): one row per report file made, whatever the report, with the file itself.
/// The first report is the monthly operational activity; the quarterly portfolio aging, concentration and the complaints register come next.
/// Made again for the same period, the new file is a new row.
/// </summary>
public class RegReportFile : AuditableEntity
{
    public long ReportFileId { get; set; }

    /// <summary>Which report (FRA_MONTHLY_ACTIVITY).</summary>
    public string ReportCode { get; set; } = string.Empty;

    public DateOnly PeriodStartDate { get; set; }

    public DateOnly PeriodEndDate { get; set; }

    public string FileName { get; set; } = string.Empty;

    public byte[] FileBlob { get; set; } = [];
}
