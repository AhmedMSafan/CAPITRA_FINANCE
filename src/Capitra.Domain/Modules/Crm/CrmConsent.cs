using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Crm;

/// <summary>
/// A kind of consent the customer gives (Ahmed, 26 Dec 2026; APH Consumer Finance RFP 4.B.2; Law 151/2020): iScore inquiry, data processing,
/// sharing with third parties, marketing. Changing its wording makes a new version; consents given on an old version are no longer current.
/// IsRequiredForFinance: Credit of a consumer finance waits for it (Consumer finance setting LND.CONSENTS_BEFORE_CREDIT).
/// </summary>
public class CrmConsentType : AuditableEntity
{
    public long ConsentTypeId { get; set; }

    public string ConsentCode { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public string NameAr { get; set; } = string.Empty;

    public string WordingEn { get; set; } = string.Empty;

    public string WordingAr { get; set; } = string.Empty;

    public int VersionNo { get; set; } = 1;

    public DateOnly EffectiveDate { get; set; }

    public bool IsRequiredForFinance { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

/// <summary>
/// One consent the customer gave or withdrew (never edited or deleted): the version and the Arabic wording as they stood, how it was given
/// (SIGNED_PAPER with the signed copy, or VERBAL with a note), and the date. The latest row of a type is where it stands.
/// </summary>
public class CrmClientConsent : AuditableEntity
{
    public long ClientConsentId { get; set; }

    public long ClientId { get; set; }

    public long ConsentTypeId { get; set; }

    public int VersionNo { get; set; }

    public string WordingAr { get; set; } = string.Empty;

    /// <summary>GIVEN or WITHDRAWN.</summary>
    public string ActionCode { get; set; } = string.Empty;

    public DateOnly ActionDate { get; set; }

    /// <summary>SIGNED_PAPER or VERBAL.</summary>
    public string MethodCode { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public string? FileName { get; set; }

    public string? MimeType { get; set; }

    public long? FileSizeBytes { get; set; }

    public string? Sha256Hash { get; set; }

    public byte[]? FileBlob { get; set; }
}
