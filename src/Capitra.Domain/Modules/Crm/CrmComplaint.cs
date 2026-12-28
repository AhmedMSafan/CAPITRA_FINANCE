using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Crm;

/// <summary>
/// A customer complaint (Ahmed, 28 Dec 2026; RFP 4.I.2; FRA Decision 204/2020: a complaints unit decides within two weeks of the complaint
/// having its documents). DueDate is DocumentsCompleteDate + the CRM setting Complaint decided within; none while documents are missing.
/// StatusCode OPEN, IN_PROGRESS, ANSWERED or CLOSED. Money is never moved here: a refund or waiver goes through its own flow and approval.
/// </summary>
public class CrmComplaint : AuditableEntity
{
    public long ComplaintId { get; set; }

    public string ComplaintNumber { get; set; } = string.Empty;

    public long ClientId { get; set; }

    /// <summary>The finance it is about, if any.</summary>
    public long? LoanId { get; set; }

    public string? LoanNumber { get; set; }

    /// <summary>BRANCH, PHONE, EMAIL, WEBSITE, WHATSAPP or FRA (referred by the FRA).</summary>
    public string ChannelCode { get; set; } = string.Empty;

    /// <summary>COLLECTION, FEES, STATEMENT, CONTRACT, DATA_PRIVACY, GOODS_SUPPLIER or OTHER.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    public DateOnly ReceivedDate { get; set; }

    public DateOnly? DocumentsCompleteDate { get; set; }

    public DateOnly? DueDate { get; set; }

    public string Description { get; set; } = string.Empty;

    public string StatusCode { get; set; } = "OPEN";

    public string? AssignedTo { get; set; }

    public bool IsEscalatedToFra { get; set; }

    public string? FraReference { get; set; }

    /// <summary>UPHELD, PARTLY_UPHELD or NOT_UPHELD.</summary>
    public string? ResultCode { get; set; }

    public string? ReplyText { get; set; }

    public string? ReplyChannelCode { get; set; }

    public DateOnly? ReplyDate { get; set; }

    public DateOnly? ClosedDate { get; set; }
}

/// <summary>What happened on a complaint, in order (never edited): received, taken, a note or document, documents complete, escalated, answered, closed.</summary>
public class CrmComplaintEvent : AuditableEntity
{
    public long ComplaintEventId { get; set; }

    public long ComplaintId { get; set; }

    public string EventCode { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public string? FileName { get; set; }

    public string? MimeType { get; set; }

    public long? FileSizeBytes { get; set; }

    public string? Sha256Hash { get; set; }

    public byte[]? FileBlob { get; set; }
}
