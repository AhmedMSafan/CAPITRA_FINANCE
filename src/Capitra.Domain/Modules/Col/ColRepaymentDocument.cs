using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_REPAYMENT_DOCUMENTS (Ahmed, 11 Dec 2026): the proof of payment of a bank transfer (the deposit slip or the bank's advice), kept
/// in the database like the other uploaded documents. One per transfer; a new upload replaces it.
/// </summary>
public class ColRepaymentDocument : AuditableEntity
{
    public long DocumentId { get; set; }

    public long RepaymentTxnId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public byte[] FileBlob { get; set; } = [];
}
