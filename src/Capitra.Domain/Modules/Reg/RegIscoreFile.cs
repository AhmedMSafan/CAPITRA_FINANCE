using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Reg;

/// <summary>
/// Regulatory Reports › iScore monthly data file (Ahmed, 30 Dec 2026; RFP 6.E.2; FRA Board Decision 174/2026: the financing data goes to iScore
/// within five days after each month). One row per file made: the month, its due date, the file itself and how many finances each section holds.
/// Made again for the same month, the new file is a new row; the older ones stay as they were sent.
/// </summary>
public class RegIscoreFile : AuditableEntity
{
    public long IscoreFileId { get; set; }

    /// <summary>The first day of the month the file reports.</summary>
    public DateOnly PeriodMonth { get; set; }

    /// <summary>The day it must reach iScore: the 5th of the next month.</summary>
    public DateOnly DueDate { get; set; }

    public string FileName { get; set; } = string.Empty;

    public byte[] FileBlob { get; set; } = [];

    /// <summary>The finances in the Consumer finance section.</summary>
    public int ConsumerFinanceRows { get; set; }

    /// <summary>The rows in the Factoring section (empty for now).</summary>
    public int FactoringRows { get; set; }
}
