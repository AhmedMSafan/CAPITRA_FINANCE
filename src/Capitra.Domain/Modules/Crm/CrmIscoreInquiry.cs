using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Crm;

/// <summary>
/// An iScore credit inquiry on a customer (Ahmed, 27 Dec 2026; RFP 7.A.1; FRA), kept with the customer so any module can use it: asked by the
/// iScore service (TEST: CAPITRA's own simulator; LIVE: iScore) or recorded by hand from the iScore portal (MANUAL), with the report as evidence.
/// ModuleCode and ReferenceId/ReferenceText say what it was asked for (LND and the finance, or none from Customer 360). Never edited.
/// A module's rule says whether it waits for one not older than the CRM setting CRM.ISCORE_VALID_DAYS (Consumer finance: LND.ISCORE_BEFORE_CREDIT).
/// </summary>
public class CrmIscoreInquiry : AuditableEntity
{
    public long InquiryId { get; set; }

    public long ClientId { get; set; }

    /// <summary>The module it was asked for (LND for a consumer finance), or null from Customer 360.</summary>
    public string? ModuleCode { get; set; }

    /// <summary>The record it was asked for in that module (the finance's id), and its number as shown.</summary>
    public long? ReferenceId { get; set; }

    public string? ReferenceText { get; set; }

    public string NationalId { get; set; } = string.Empty;

    /// <summary>TEST, LIVE or MANUAL.</summary>
    public string SourceCode { get; set; } = string.Empty;

    public string? InquiryRef { get; set; }

    public DateOnly InquiryDate { get; set; }

    public int? Score { get; set; }

    public string? RiskGrade { get; set; }

    public bool IsNegativeRecord { get; set; }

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
