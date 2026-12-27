using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Lnd;

/// <summary>
/// An iScore credit inquiry on a customer (Ahmed, 27 Dec 2026; RFP 7.A.1; FRA): asked from a consumer finance before Credit, by the iScore
/// service (TEST: CAPITRA's own simulator; LIVE: iScore) or recorded by hand from the iScore portal (MANUAL), with the report kept as evidence.
/// Never edited: a new inquiry is a new row. Credit waits for one not older than the CF line parameter LND.ISCORE_VALID_DAYS.
/// </summary>
public class LndIscoreInquiry : AuditableEntity
{
    public long InquiryId { get; set; }

    public long ClientId { get; set; }

    public long? LoanId { get; set; }

    public string NationalId { get; set; } = string.Empty;

    /// <summary>TEST, LIVE or MANUAL.</summary>
    public string SourceCode { get; set; } = string.Empty;

    public string? InquiryRef { get; set; }

    public DateOnly InquiryDate { get; set; }

    public int? Score { get; set; }

    public string? RiskGrade { get; set; }

    public bool HasNegativeRecord { get; set; }

    public int WrittenOffFinances { get; set; }

    /// <summary>The customer's monthly instalments to other lenders, from the report (it feeds the DBR check of the finance).</summary>
    public decimal OtherLendersInstalmentsAmount { get; set; }

    /// <summary>The other lenders' finances as the service returned them (JSON), for the screen.</summary>
    public string? OtherLendersJson { get; set; }

    public string? Notes { get; set; }

    public string? FileName { get; set; }

    public string? MimeType { get; set; }

    public long? FileSizeBytes { get; set; }

    public string? Sha256Hash { get; set; }

    public byte[]? FileBlob { get; set; }
}
