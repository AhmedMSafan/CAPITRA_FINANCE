using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Lnd;

/// <summary>
/// LND_COMMERCIAL_PAPERS (Decree 869/2021 Cl 4.5; Ahmed, 21 Dec 2026): a cheque or promissory note the customer gave against a consumer
/// finance, held until its instalment is paid (or the finance is cleared) and then handed back.
/// </summary>
public class LndCommercialPaper : AuditableEntity
{
    public long PaperId { get; set; }

    public long LoanId { get; set; }

    /// <summary>CHEQUE or PROMISSORY_NOTE.</summary>
    public string PaperTypeCode { get; set; } = "CHEQUE";

    /// <summary>The instalment the paper covers; null for one paper for the whole amount.</summary>
    public int? InstallmentNo { get; set; }

    public string PaperNo { get; set; } = string.Empty;

    /// <summary>The cheque's bank (none for a promissory note).</summary>
    public string? BankName { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal PaperAmount { get; set; }

    /// <summary>HELD or RETURNED.</summary>
    public string StatusCode { get; set; } = "HELD";

    public DateOnly ReceivedDate { get; set; }

    public DateOnly? ReturnedDate { get; set; }

    public string? ReturnedBy { get; set; }
}
