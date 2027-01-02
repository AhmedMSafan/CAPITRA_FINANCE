using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Fin;

/// <summary>
/// FIN_COMPANY_LOGOS (Ahmed, 21 Dec 2026): the company's logo, one per legal entity, shown next to CAPITRA in the top bar and on the sign-in
/// page. PNG, JPEG or WebP only.
/// </summary>
public class FinCompanyLogo : AuditableEntity
{
    public long LogoId { get; set; }

    public long LegalEntityId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public byte[] FileBlob { get; set; } = [];
}

/// <summary>
/// FIN_SHAREHOLDERS (Ahmed, 21 Dec 2026): the company's shareholders and beneficial owners, with the FRA notice or approval of their
/// stake (Law 18/2020 Art 9) and their sanctions screening.
/// </summary>
public class FinShareholder : AuditableEntity
{
    public long ShareholderId { get; set; }

    public long LegalEntityId { get; set; }

    public string ShareholderName { get; set; } = string.Empty;

    /// <summary>PERSON, COMPANY (a legal person) or FIN_INSTITUTION (a legal person that is a financial institution).</summary>
    public string HolderTypeCode { get; set; } = "PERSON";

    public decimal SharePct { get; set; }

    public string? BeneficialOwner { get; set; }

    /// <summary>NONE, NOTIFIED (the FRA was told) or APPROVED (the FRA approved the stake).</summary>
    public string FraStatusCode { get; set; } = "NONE";

    public string? FraReference { get; set; }

    public DateOnly? FraDate { get; set; }

    /// <summary>CLEAR or MATCH; null while not screened.</summary>
    public string? ScreeningResultCode { get; set; }

    public string? ScreenedBy { get; set; }

    public DateTime? ScreenedAt { get; set; }

    public int SortOrder { get; set; }
}

/// <summary>FIN_BOARD_MEMBERS (Ahmed, 21 Dec 2026): the board of directors, with gender for the Decree 53/2018 check and screening.</summary>
public class FinBoardMember : AuditableEntity
{
    public long BoardMemberId { get; set; }

    public long LegalEntityId { get; set; }

    public string MemberName { get; set; } = string.Empty;

    /// <summary>CHAIR, VICE_CHAIR, MANAGING_DIRECTOR or MEMBER.</summary>
    public string BoardRoleCode { get; set; } = "MEMBER";

    /// <summary>F or M.</summary>
    public string GenderCode { get; set; } = "M";

    public bool IsIndependent { get; set; }

    public bool IsExecutive { get; set; }

    /// <summary>The shareholder the member represents, if any.</summary>
    public string? Represents { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    /// <summary>CLEAR or MATCH; null while not screened.</summary>
    public string? ScreeningResultCode { get; set; }

    public string? ScreenedBy { get; set; }

    public DateTime? ScreenedAt { get; set; }

    public int SortOrder { get; set; }
}

/// <summary>FIN_COMPANY_HISTORY: who changed what in the company profile, and when.</summary>
public class FinCompanyHistory : AuditableEntity
{
    public long HistoryId { get; set; }

    public long LegalEntityId { get; set; }

    /// <summary>PROFILE, LICENCE, SHAREHOLDER, BOARD or LOGO.</summary>
    public string AreaCode { get; set; } = string.Empty;

    /// <summary>CHANGE, ADD or REMOVE.</summary>
    public string ActionCode { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;
}
