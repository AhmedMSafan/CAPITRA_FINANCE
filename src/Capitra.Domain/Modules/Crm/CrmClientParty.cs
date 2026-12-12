using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Crm;

/// <summary>
/// CRM_CLIENT_PARTIES: an owner, manager or authorised signatory of a customer, with its screening (sanctions, blacklists, PEP).
/// Part of the customer's compliance in Customer 360, so every business line uses the same people (Ahmed, 26 Nov 2026; until then
/// they were kept per Consumer Finance supplier application).
/// </summary>
public class CrmClientParty : AuditableEntity
{
    public long PartyId { get; set; }

    public long ClientId { get; set; }

    /// <summary>OWNER, MANAGER or SIGNATORY.</summary>
    public string PartyTypeCode { get; set; } = "OWNER";

    public string FullName { get; set; } = string.Empty;

    public string? NationalIdNo { get; set; }

    public string? Nationality { get; set; }

    /// <summary>The share of an owner, in %.</summary>
    public decimal? OwnershipPct { get; set; }

    /// <summary>CLEAR or MATCH; null until the person is screened.</summary>
    public string? ScreeningResultCode { get; set; }

    public string? ScreenedBy { get; set; }

    public DateTime? ScreenedAt { get; set; }
}

/// <summary>
/// CRM_CLIENT_ID_IMAGES (9 Dec 2026): a photo of an individual customer's national ID card, front or back, one of each per customer;
/// the page reads the name and the ID number from it (OCR in the browser) for the user to confirm.
/// </summary>
public class CrmClientIdImage : AuditableEntity
{
    public long IdImageId { get; set; }

    public long ClientId { get; set; }

    /// <summary>FRONT or BACK.</summary>
    public string SideCode { get; set; } = "FRONT";

    public string FileName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public string Sha256Hash { get; set; } = string.Empty;

    public byte[] FileBlob { get; set; } = [];
}
