using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Wfe;

/// <summary>
/// WFE_APPROVAL_SKIPS (Ahmed, 22 Dec 2026): an action done by one user alone because its approval type was switched off; CREATED_BY is the
/// user and CREATED_AT the time. Shown on the maker-checker conflicts report.
/// </summary>
public class WfeApprovalSkip : AuditableEntity
{
    public long ApprovalSkipId { get; set; }

    public string TypeCode { get; set; } = string.Empty;
}
