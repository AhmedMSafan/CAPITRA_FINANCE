using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Mtg;

/// <summary>
/// MTG_DEVELOPERS: copy of FINOVA FNV_REALESTATE_DEVELOPER (APEX), all columns kept.
/// </summary>
public class MtgDeveloper : AuditableEntity
{
    public long DeveloperId { get; set; }

    public string DeveloperCode { get; set; } = string.Empty;

    /// <summary>CLIENT_ID (Ahmed, 31 Dec 2026): the CRM customer with the Real Estate Developer role; the developer is made from CRM, its details come from there.</summary>
    public long? ClientId { get; set; }

    public string LegalNameAr { get; set; } = string.Empty;

    public string? LegalNameEn { get; set; }

    public string? CommercialRegNo { get; set; }

    public string? TaxRegNo { get; set; }

    public DateOnly? IncorporationDate { get; set; }

    public string? AddressText { get; set; }

    public string? PhoneNo { get; set; }

    public string? EmailAddress { get; set; }

    public string? RiskLevelCode { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// The most the company may have with the developer (Ahmed, 31 Dec 2026; FRD Portfolio acquisition 2 and 3): checked when a purchased
    /// portfolio is approved. None: no new portfolio of the developer can be approved.
    /// </summary>
    public decimal? LimitAmount { get; set; }

    /// <summary>A new limit waiting for approval in the Inbox (MPP_DEVELOPER_LIMIT), with why and who asked.</summary>
    public decimal? PendingLimitAmount { get; set; }

    public string? PendingLimitReason { get; set; }

    public string? PendingLimitBy { get; set; }

    public DateTime? PendingLimitAt { get; set; }
}
