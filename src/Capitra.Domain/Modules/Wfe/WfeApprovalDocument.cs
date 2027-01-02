using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Wfe;

/// <summary>The document an approver attaches to an approval (Ahmed, 19 Dec 2026), one per Inbox task: needed when the approval type asks for it.</summary>
public class WfeApprovalDocument : AuditableEntity
{
    public long DocumentId { get; set; }

    public long InboxItemId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public byte[] FileBlob { get; set; } = [];
}
