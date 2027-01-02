using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Wfe;

/// <summary>A label and a value shown on the approval screen ("Received", "19 Dec 2026").</summary>
public sealed record WfeApprovalFactDto(string Label, string Value);

/// <summary>
/// What a module tells the approval screen about the request: its facts, the changes ("Approved limit: 100 → 120") and the page that shows the
/// item (a route name and its parameters).
/// </summary>
public sealed record WfeApprovalDetailDto(IReadOnlyList<WfeApprovalFactDto> Facts, IReadOnlyList<string> Changes, string? LinkLabel, string? LinkRoute,
    IReadOnlyDictionary<string, string>? LinkParams, string? LinkQuery = null);

/// <summary>
/// A module's approvals (Ahmed, 19 Dec 2026): describes a request and carries it out when it is approved, or undoes what waits when it is
/// rejected. One handler serves one or more approval type codes.
/// </summary>
public interface IWfeApprovalHandler
{
    bool Handles(string typeCode);

    Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken);

    Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken);

    Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken);
}

/// <summary>A request for approval, made by a module when its action needs a second user.</summary>
/// <param name="PickedUser">The approver the maker picked, when the type lets the maker pick.</param>
public sealed record WfeApprovalRequest(string TypeCode, long EntityId, string EntityRef, string Title, decimal? Amount = null, string? ClientName = null,
    string? PickedUser = null);

/// <summary>The approval screen: the request, who asked, where it is and what the signed-in user may do.</summary>
public sealed record WfeApprovalScreenDto(
    long InboxId, string TypeCode, string TypeName, string ModuleCode, string Title, string EntityRef, decimal? Amount, string? ClientName,
    string Maker, DateTime AskedAt, string? AssignedRole, string? AssignedUser, string Status, string? ClaimedBy, DateTime? ClaimedAt,
    bool IsMaker, bool IsClaimedByMe, bool IsClaimedByOther, bool CanDecide, bool IsDocumentNeeded, string? Outcome, string? DecidedBy,
    DateTime? DecidedAt, WfeApprovalDetailDto Detail, string? DocumentName = null);

/// <summary>Cancel change: the approval type and the item waiting.</summary>
public sealed record WfeCancelChangeDto(string TypeCode, long EntityId);

/// <summary>A request the signed-in user asked for that still waits in the Inbox (Ahmed, 21 Dec 2026): Cancel change shows on its screen.</summary>
public sealed record WfeMyApprovalRequestDto(long InboxId, long EntityId, string TypeCode, string TypeName, string ModuleCode, string Title, string EntityRef, string With, DateTime AskedAt);

/// <summary>
/// Set while the maker recalls a request (Ahmed, 21 Dec 2026): the module drops what waits as on a rejection, but without the second-user check,
/// and a module may give it back to the maker (a draft again, a value withdrawn).
/// </summary>
public sealed class WfeRecall
{
    public bool Active { get; set; }
}

/// <summary>Approve or reject; a comment is needed to reject.</summary>
public sealed record WfeApprovalDecisionDto(bool Approve, string? Comment);

/// <summary>An approval type as the Approvals tab of a module's settings shows it, with a change waiting for another user.</summary>
public sealed record WfeApprovalTypeDto(string TypeCode, string ModuleCode, string Name, string? Description, bool IsRequired, bool IsAlways,
    string ApproverRole, bool IsMakerPicks, bool IsDocumentNeeded, bool? PendingIsRequired, string? PendingApproverRole, bool? PendingIsMakerPicks,
    string? PendingReason, string? PendingBy, DateTime? PendingAt, bool CanApprovePending);

/// <summary>A change to an approval type: it waits for another user.</summary>
public sealed record WfeApprovalTypeChangeDto(bool IsRequired, string ApproverRole, bool IsMakerPicks, string? Reason);

/// <summary>
/// The generic approval (agreed with Ahmed, 19 Dec 2026): any action that needs a second user starts the APPROVAL workflow, which sends one task
/// to the Inbox: to the approval type's role, or to the user the maker picked. The approver decides on one screen; Approve carries the action
/// out through the module's handler. The maker never approves their own request.
/// </summary>
public sealed class WfeApprovals(ICapitraDbContext db, ICurrentUser currentUser, WfeRuntime runtime, WfeInbox inbox, IUserDirectory directory,
    IEnumerable<IWfeApprovalHandler> handlers, WfeRecall recall, IClock clock)
{
    public const string WorkflowCode = "APPROVAL";

    /// <summary>The Approve step's assignee in the workflow: decided when each request starts.</summary>
    public const string ApproverToken = "$approver";

    private string Me => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static bool Same(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private IWfeApprovalHandler HandlerOf(string typeCode) =>
        handlers.FirstOrDefault(h => h.Handles(typeCode)) ?? throw new BusinessRuleException($"No module carries out the approval {typeCode}.");

    private async Task<WfeApprovalType> TypeAsync(string typeCode, CancellationToken cancellationToken) =>
        await db.Set<WfeApprovalType>().AsNoTracking().FirstOrDefaultAsync(x => x.TypeCode == typeCode, cancellationToken)
        ?? throw new BusinessRuleException($"The approval type {typeCode} is not set up.");

    /// <summary>Whether the action needs a second user now.</summary>
    public async Task<bool> IsNeededAsync(string typeCode, CancellationToken cancellationToken)
    {
        var t = await TypeAsync(typeCode, cancellationToken);
        if (t.IsAlways || t.IsRequired) return true;
        // switched off (22 Dec 2026): the action is done by this user alone; kept for the maker-checker conflicts report, saved with the action
        db.Set<WfeApprovalSkip>().Add(new WfeApprovalSkip { TypeCode = t.TypeCode });
        return false;
    }

    /// <summary>Whether the type lets the maker pick the approver, and the users they can pick (the role's members, not the maker).</summary>
    public async Task<IReadOnlyList<DirectoryUser>> PickableAsync(string typeCode, CancellationToken cancellationToken)
    {
        var t = await TypeAsync(typeCode, cancellationToken);
        if (!t.IsMakerPicks) return [];
        return [.. (await directory.ActiveUsersAsync(cancellationToken))
            .Where(u => u.Roles.Contains(t.ApproverRole, StringComparer.OrdinalIgnoreCase) && !Same(u.UserName, Me))
            .OrderBy(u => u.FullName ?? u.UserName)];
    }

    /// <summary>Starts the approval: one Inbox task to the type's role, or to the user the maker picked. Returns the workflow instance.</summary>
    public async Task<long> RequestAsync(WfeApprovalRequest request, CancellationToken cancellationToken)
    {
        var t = await TypeAsync(request.TypeCode, cancellationToken);
        _ = HandlerOf(t.TypeCode);
        if (string.IsNullOrWhiteSpace(t.ApproverRole)) throw new BusinessRuleException($"Set the approver role of \"{t.TypeName}\" first (the module's settings, Approvals).");
        var picked = request.PickedUser?.Trim();
        if (!t.IsMakerPicks) picked = null;
        else if (string.IsNullOrEmpty(picked)) throw new BusinessRuleException("Choose who approves it.");
        else if (Same(picked, Me)) throw new BusinessRuleException("Another user must approve it.");
        else if (!(await PickableAsync(t.TypeCode, cancellationToken)).Any(u => Same(u.UserName, picked)))
            throw new BusinessRuleException($"{picked} is not one of the {t.ApproverRole} users.");
        if (await OpenOfAsync(t.TypeCode, request.EntityId, cancellationToken) is not null)
            throw new BusinessRuleException("This is already waiting for approval.");

        var variables = new Dictionary<string, string?>
        {
            ["approval_type"] = t.TypeCode,
            ["entity_type"] = "APPROVAL",
            ["entity_id"] = request.EntityId.ToString(CultureInfo.InvariantCulture),
            ["entity_ref"] = request.EntityRef,
            ["title"] = request.Title,
            ["module_code"] = t.ModuleCode,
            ["amount"] = request.Amount?.ToString(CultureInfo.InvariantCulture),
            ["client_name"] = request.ClientName,
            ["maker"] = Me,
            ["approver_role"] = t.ApproverRole,
            ["approver_user"] = picked,
        };
        var instance = await runtime.StartAsync(WorkflowCode, request.EntityRef, variables, Me, cancellationToken);
        // the Inbox's Step column: "Approve · Activate a tranche"
        var name = $"Approve · {t.TypeName}";
        foreach (var step in await db.Set<WfeStepInstance>().Where(x => x.WorkflowInstanceId == instance.WorkflowInstanceId && x.StepStatus == "WAITING")
                     .ToListAsync(cancellationToken))
            step.StepName = name;
        foreach (var item in await db.Set<WfeInboxItem>().Where(x => x.WorkflowInstanceId == instance.WorkflowInstanceId).ToListAsync(cancellationToken))
            item.Subject = name;
        await db.SaveChangesAsync(cancellationToken);
        return instance.WorkflowInstanceId;
    }

    /// <summary>The open approval of an item, if any: for its page's "Waiting for approval · with …".</summary>
    public async Task<(long InboxId, string With, string Maker)?> OpenOfAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
        var id = entityId.ToString(CultureInfo.InvariantCulture);
        var row = await (from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
                         join d in db.Set<WfeWorkflowDefinition>().AsNoTracking() on i.WorkflowDefinitionId equals d.WorkflowDefinitionId
                         join tv in db.Set<WfeInstanceVariable>().AsNoTracking() on i.WorkflowInstanceId equals tv.WorkflowInstanceId
                         join ev in db.Set<WfeInstanceVariable>().AsNoTracking() on i.WorkflowInstanceId equals ev.WorkflowInstanceId
                         join x in db.Set<WfeInboxItem>().AsNoTracking() on i.WorkflowInstanceId equals x.WorkflowInstanceId
                         where d.WorkflowCode == WorkflowCode && tv.VariableName == "approval_type" && tv.VariableValue == typeCode
                               && ev.VariableName == "entity_id" && ev.VariableValue == id
                               && (x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress)
                         select new { x.InboxItemId, x.ClaimedBy, x.AssignedTo, x.AssignedRole, i.StartedBy }).FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : (row.InboxItemId, row.ClaimedBy ?? row.AssignedTo ?? row.AssignedRole ?? "—", row.StartedBy);
    }

    /// <summary>Every open approval of a type: entity id → who has it ("Mona", or the role), for the items' pages.</summary>
    public async Task<Dictionary<long, string>> OpenOfTypeAsync(string typeCode, CancellationToken cancellationToken)
    {
        var rows = await (from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
                          join d in db.Set<WfeWorkflowDefinition>().AsNoTracking() on i.WorkflowDefinitionId equals d.WorkflowDefinitionId
                          join tv in db.Set<WfeInstanceVariable>().AsNoTracking() on i.WorkflowInstanceId equals tv.WorkflowInstanceId
                          join ev in db.Set<WfeInstanceVariable>().AsNoTracking() on i.WorkflowInstanceId equals ev.WorkflowInstanceId
                          join x in db.Set<WfeInboxItem>().AsNoTracking() on i.WorkflowInstanceId equals x.WorkflowInstanceId
                          where d.WorkflowCode == WorkflowCode && tv.VariableName == "approval_type" && tv.VariableValue == typeCode && ev.VariableName == "entity_id"
                                && (x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress)
                          select new { ev.VariableValue, x.ClaimedBy, x.AssignedTo, x.AssignedRole }).ToListAsync(cancellationToken);
        var map = new Dictionary<long, string>();
        foreach (var r in rows)
            if (long.TryParse(r.VariableValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                map[id] = r.ClaimedBy ?? r.AssignedTo ?? r.AssignedRole ?? "—";
        return map;
    }

    /// <summary>The approval screen of an Inbox task.</summary>
    public async Task<WfeApprovalScreenDto> ScreenAsync(long inboxId, CancellationToken cancellationToken)
    {
        var (item, vars) = await LoadAsync(inboxId, cancellationToken);
        var typeCode = vars.GetValueOrDefault("approval_type") ?? throw new BusinessRuleException("This task is not an approval.");
        var t = await TypeAsync(typeCode, cancellationToken);
        var entityId = long.Parse(vars.GetValueOrDefault("entity_id") ?? "0", CultureInfo.InvariantCulture);
        var maker = vars.GetValueOrDefault("maker") ?? "";
        var open = item.InboxStatus is WfeRuntime.Open or WfeRuntime.Claimed or WfeRuntime.InProgress;
        var claimedByMe = open && item.ClaimedBy is not null && Same(item.ClaimedBy, Me);
        var claimedByOther = open && item.ClaimedBy is not null && !claimedByMe;
        var isMaker = Same(maker, Me);
        WfeApprovalDetailDto detail;
        try { detail = await HandlerOf(typeCode).DescribeAsync(typeCode, entityId, cancellationToken); }
        catch (NotFoundException) { detail = new([], ["The item no longer exists."], null, null, null); }
        decimal? amount = decimal.TryParse(vars.GetValueOrDefault("amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var a) ? a : null;
        return new WfeApprovalScreenDto(item.InboxItemId, typeCode, t.TypeName, t.ModuleCode, vars.GetValueOrDefault("title") ?? t.TypeName,
            vars.GetValueOrDefault("entity_ref") ?? "", amount, vars.GetValueOrDefault("client_name"), maker, item.CreatedAt, item.AssignedRole,
            item.AssignedTo, item.InboxStatus, item.ClaimedBy, item.ClaimedAt, isMaker, claimedByMe, claimedByOther, open && !isMaker && !claimedByOther,
            t.IsDocumentNeeded, item.Outcome, open ? null : item.ClaimedBy, open ? null : item.CompletedAt, detail,
            await db.Set<WfeApprovalDocument>().AsNoTracking().Where(x => x.InboxItemId == inboxId).Select(x => x.FileName).FirstOrDefaultAsync(cancellationToken));
    }

    /// <summary>The setup changes the user who made them can cancel while they wait (Ahmed, 22 Dec 2026).</summary>
    public static readonly string[] CancellableTypes = ["LND_PARAMETER_CHANGE", "LND_PRODUCT_TERMS", "TRS_LIMIT", "TRS_BANK_RULE", "COL_ASSIGN_RULE",
        "CF_SUPPLIER_CHANGE"];

    /// <summary>
    /// Cancel change (Ahmed, 21 Dec 2026): the user who made a change cancels it on its screen while it waits. Already decided: nothing happens
    /// (false), no message.
    /// </summary>
    public async Task<bool> CancelAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
        // setup changes only (Ahmed, 22 Dec 2026): a transaction is approved or rejected, then reversed
        if (!CancellableTypes.Contains(typeCode)) throw new BusinessRuleException("This request cannot be cancelled; once approved it is reversed.");
        var open = await OpenOfAsync(typeCode, entityId, cancellationToken);
        if (open is not { } o || !Same(o.Maker, Me)) return false;
        return await RecallAsync(o.InboxId, cancellationToken);
    }

    /// <summary>
    /// The maker recalls a request still waiting in the Inbox (Ahmed, 21 Dec 2026): the module drops what waits as on a rejection (a hold is
    /// released, a value withdrawn, a change back to draft), and the task closes as RECALLED. Only the maker, and only while it is open.
    /// </summary>
    private async Task<bool> RecallAsync(long inboxId, CancellationToken cancellationToken)
    {
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var (item0, vars) = await LoadAsync(inboxId, cancellationToken);
        if (item0.InboxStatus is not (WfeRuntime.Open or WfeRuntime.Claimed or WfeRuntime.InProgress)) return false;
        if (!Same(vars.GetValueOrDefault("maker"), Me)) return false;
        var typeCode = vars.GetValueOrDefault("approval_type") ?? throw new BusinessRuleException("This task is not an approval.");
        var entityId = long.Parse(vars.GetValueOrDefault("entity_id") ?? "0", CultureInfo.InvariantCulture);
        recall.Active = true;
        try { await HandlerOf(typeCode).RejectAsync(typeCode, entityId, Me, "Change cancelled by the user who made it.", cancellationToken); }
        finally { recall.Active = false; }

        var now = clock.UtcNow;
        var item = await db.Set<WfeInboxItem>().FirstAsync(x => x.InboxItemId == inboxId, cancellationToken);
        item.InboxStatus = WfeRuntime.Cancelled;
        item.Outcome = "RECALLED";
        item.ClaimedBy = Me;
        item.CompletedAt = now;
        if (await db.Set<WfeStepInstance>().FirstOrDefaultAsync(x => x.StepInstanceId == item.StepInstanceId, cancellationToken) is { } step)
        {
            step.StepStatus = WfeRuntime.Cancelled;
            step.Outcome = "RECALLED";
            step.CompletedAt = now;
            step.CompletedBy = Me;
        }
        if (await db.Set<WfeWorkflowInstance>().FirstOrDefaultAsync(x => x.WorkflowInstanceId == item.WorkflowInstanceId, cancellationToken) is { } run)
        {
            run.InstanceStatus = WfeRuntime.Cancelled;
            run.CompletedAt = now;
        }
        db.Set<WfeInstanceHist>().Add(new WfeInstanceHist
        {
            WorkflowInstanceId = item.WorkflowInstanceId, EventType = "RECALLED", ActionCode = "RECALL", PerformedBy = Me, EventAt = now,
            Details = "Change cancelled by the user who made it.",
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>The requests the signed-in user asked for that still wait in the Inbox, newest first.</summary>
    public async Task<IReadOnlyList<WfeMyApprovalRequestDto>> MineAsync(CancellationToken cancellationToken)
    {
        var runs = await db.Set<WfeInstanceVariable>().AsNoTracking().Where(x => x.VariableName == "maker" && x.VariableValue == Me)
            .Select(x => x.WorkflowInstanceId).ToListAsync(cancellationToken);
        var items = await db.Set<WfeInboxItem>().AsNoTracking()
            .Where(x => runs.Contains(x.WorkflowInstanceId) && (x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress))
            .OrderByDescending(x => x.InboxItemId).Take(200).ToListAsync(cancellationToken);
        var ids = items.Select(x => x.WorkflowInstanceId).ToList();
        var vars = (await db.Set<WfeInstanceVariable>().AsNoTracking().Where(x => ids.Contains(x.WorkflowInstanceId)).ToListAsync(cancellationToken))
            .GroupBy(x => x.WorkflowInstanceId).ToDictionary(g => g.Key, g => g.ToDictionary(v => v.VariableName, v => v.VariableValue, StringComparer.OrdinalIgnoreCase));
        var types = await db.Set<WfeApprovalType>().AsNoTracking().ToDictionaryAsync(x => x.TypeCode, cancellationToken);
        var list = new List<WfeMyApprovalRequestDto>();
        foreach (var i in items)
        {
            var v = vars.GetValueOrDefault(i.WorkflowInstanceId) ?? new Dictionary<string, string?>();
            var code = v.GetValueOrDefault("approval_type");
            if (code is null || !types.TryGetValue(code, out var t)) continue;
            list.Add(new WfeMyApprovalRequestDto(i.InboxItemId, long.Parse(v.GetValueOrDefault("entity_id") ?? "0", CultureInfo.InvariantCulture), code, t.TypeName, t.ModuleCode, v.GetValueOrDefault("title") ?? t.TypeName,
                v.GetValueOrDefault("entity_ref") ?? "", i.ClaimedBy ?? i.AssignedTo ?? i.AssignedRole ?? "", i.CreatedAt));
        }
        return list;
    }

    /// <summary>The approver attaches the approval document (one per task; a new one replaces it), before Approve.</summary>
    public async Task AttachAsync(long inboxId, string fileName, string mimeType, byte[] content, CancellationToken cancellationToken)
    {
        var (item, vars) = await LoadAsync(inboxId, cancellationToken);
        if (item.InboxStatus is not (WfeRuntime.Open or WfeRuntime.Claimed or WfeRuntime.InProgress))
            throw new BusinessRuleException("This approval is already decided.");
        if (Same(vars.GetValueOrDefault("maker"), Me)) throw new BusinessRuleException("You asked for this; the approver attaches the document.");
        if (content.Length == 0) throw new BusinessRuleException("The file is empty.");
        if (content.Length > 10 * 1024 * 1024) throw new BusinessRuleException("The file is larger than 10 MB.");
        var name = Path.GetFileName(fileName.Trim());
        var doc = await db.Set<WfeApprovalDocument>().FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken);
        if (doc is null) db.Set<WfeApprovalDocument>().Add(doc = new WfeApprovalDocument { InboxItemId = inboxId });
        doc.FileName = name.Length > 260 ? name[^260..] : name;
        doc.MimeType = string.IsNullOrWhiteSpace(mimeType) ? "application/octet-stream" : mimeType.Trim();
        doc.FileSizeBytes = content.Length;
        doc.FileBlob = content;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The approval document of a task, for the approver, the maker and whoever decided it.</summary>
    public async Task<WfeApprovalDocument> DocumentAsync(long inboxId, CancellationToken cancellationToken)
    {
        _ = await LoadAsync(inboxId, cancellationToken);
        return await db.Set<WfeApprovalDocument>().AsNoTracking().FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
            ?? throw new NotFoundException("No document is attached.");
    }

    /// <summary>
    /// Approve or reject from the approval screen. No claim is needed: a task nobody holds is claimed and decided at once. The module carries the
    /// action out (Approve) or drops what waits (Reject), then the task is completed, all in one transaction.
    /// </summary>
    public async Task<string> DecideAsync(long inboxId, WfeApprovalDecisionDto dto, CancellationToken cancellationToken)
    {
        var comment = dto.Comment?.Trim();
        if (!dto.Approve && string.IsNullOrEmpty(comment)) throw new BusinessRuleException("Write why you reject it.");
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var (item, vars) = await LoadAsync(inboxId, cancellationToken);
        if (item.InboxStatus is not (WfeRuntime.Open or WfeRuntime.Claimed or WfeRuntime.InProgress))
            throw new BusinessRuleException("This approval is already decided.");
        var typeCode = vars.GetValueOrDefault("approval_type") ?? throw new BusinessRuleException("This task is not an approval.");
        if (Same(vars.GetValueOrDefault("maker"), Me)) throw new BusinessRuleException("You asked for this; another user must approve it.");
        if (item.ClaimedBy is not null && !Same(item.ClaimedBy, Me))
            throw new BusinessRuleException($"{item.ClaimedBy} has this approval on their desk; only they can decide while it is there.");
        if (dto.Approve && (await TypeAsync(typeCode, cancellationToken)).IsDocumentNeeded
            && !await db.Set<WfeApprovalDocument>().AnyAsync(x => x.InboxItemId == inboxId, cancellationToken))
            throw new BusinessRuleException("Attach the approval document first.");
        if (item.ClaimedBy is null) await inbox.ClaimAsync(inboxId, cancellationToken);
        var entityId = long.Parse(vars.GetValueOrDefault("entity_id") ?? "0", CultureInfo.InvariantCulture);
        var handler = HandlerOf(typeCode);
        if (dto.Approve) await handler.ApproveAsync(typeCode, entityId, Me, comment, cancellationToken);
        else await handler.RejectAsync(typeCode, entityId, Me, comment, cancellationToken);
        await inbox.CompleteAsync(inboxId, new CompleteInboxItemRequest(dto.Approve ? "ACCEPT" : "REJECT", string.IsNullOrEmpty(comment) ? null : comment), cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return dto.Approve ? "Approved." : "Rejected.";
    }

    private async Task<(WfeInboxItem Item, Dictionary<string, string?> Vars)> LoadAsync(long inboxId, CancellationToken cancellationToken)
    {
        var item = await db.Set<WfeInboxItem>().AsNoTracking().FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
            ?? throw new NotFoundException("Workflow inbox item not found.");
        var vars = await db.Set<WfeInstanceVariable>().AsNoTracking().Where(x => x.WorkflowInstanceId == item.WorkflowInstanceId)
            .ToDictionaryAsync(x => x.VariableName, x => x.VariableValue, StringComparer.OrdinalIgnoreCase, cancellationToken);
        // only an approver (the role, the picked user or their cover) or the maker, who sees it read-only
        if (!Same(vars.GetValueOrDefault("maker"), Me))
        {
            if (item.InboxStatus is WfeRuntime.Open or WfeRuntime.Claimed or WfeRuntime.InProgress) _ = await inbox.GetAsync(inboxId, cancellationToken);
            else if (!Same(item.ClaimedBy, Me)) throw new BusinessRuleException("This approval was decided by another user.");
        }
        return (item, vars);
    }

    // ----- the approval types (the Approvals tab of a module's settings) -----

    private sealed record Pending(bool IsRequired, string ApproverRole, bool IsMakerPicks, string? Reason);

    public async Task<IReadOnlyList<WfeApprovalTypeDto>> TypesAsync(string moduleCode, CancellationToken cancellationToken)
    {
        var rows = await db.Set<WfeApprovalType>().AsNoTracking().Where(x => x.ModuleCode == moduleCode).OrderBy(x => x.SortOrder).ThenBy(x => x.TypeName)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(x =>
        {
            var p = x.PendingJson is null ? null : JsonSerializer.Deserialize<Pending>(x.PendingJson);
            return new WfeApprovalTypeDto(x.TypeCode, x.ModuleCode, x.TypeName, x.Description, x.IsRequired, x.IsAlways, x.ApproverRole, x.IsMakerPicks,
                x.IsDocumentNeeded, p?.IsRequired, p?.ApproverRole, p?.IsMakerPicks, p?.Reason, x.PendingBy, x.PendingAt, p is not null && !Same(x.PendingBy, Me));
        })];
    }

    /// <summary>Every role's name, for the approver role list.</summary>
    public Task<IReadOnlyList<string>> RolesAsync(CancellationToken cancellationToken) => directory.RoleNamesAsync(cancellationToken);

    /// <summary>Changes an approval type at once (no second user, as for every module setting since 19 Dec 2026).</summary>
    public async Task ChangeTypeAsync(string typeCode, WfeApprovalTypeChangeDto dto, CancellationToken cancellationToken)
    {
        var t = await db.Set<WfeApprovalType>().FirstOrDefaultAsync(x => x.TypeCode == typeCode, cancellationToken)
            ?? throw new NotFoundException($"The approval type {typeCode} was not found.");
        var role = dto.ApproverRole?.Trim() ?? "";
        if (role.Length == 0) throw new BusinessRuleException("Choose the approver role.");
        if (!(await directory.RoleNamesAsync(cancellationToken)).Contains(role, StringComparer.OrdinalIgnoreCase))
            throw new BusinessRuleException($"There is no role {role}.");
        if (t.IsAlways && !dto.IsRequired) throw new BusinessRuleException($"\"{t.TypeName}\" always needs approval.");
        if (dto.IsRequired == t.IsRequired && Same(role, t.ApproverRole) && dto.IsMakerPicks == t.IsMakerPicks)
            throw new BusinessRuleException("Nothing changed.");
        // a setup change takes effect at once, no second user (Ahmed, 19 Dec 2026)
        t.IsRequired = dto.IsRequired || t.IsAlways;
        t.ApproverRole = role;
        t.IsMakerPicks = dto.IsMakerPicks;
        t.PendingJson = null;
        t.PendingBy = null;
        t.PendingAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Another user approves or rejects a change to an approval type.</summary>
    public async Task DecideTypeAsync(string typeCode, bool approve, CancellationToken cancellationToken)
    {
        var t = await db.Set<WfeApprovalType>().FirstOrDefaultAsync(x => x.TypeCode == typeCode, cancellationToken)
            ?? throw new NotFoundException($"The approval type {typeCode} was not found.");
        if (t.PendingJson is null) throw new BusinessRuleException("No change is waiting.");
        if (approve && Same(t.PendingBy, Me)) throw new BusinessRuleException("You asked for this change; another user must approve it.");
        if (approve)
        {
            var p = JsonSerializer.Deserialize<Pending>(t.PendingJson)!;
            t.IsRequired = p.IsRequired || t.IsAlways;
            t.ApproverRole = p.ApproverRole;
            t.IsMakerPicks = p.IsMakerPicks;
        }
        t.PendingJson = null;
        t.PendingBy = null;
        t.PendingAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>The maker of an approval cannot claim it: they cannot approve it, so their claim would only hide it from the approvers.</summary>
public sealed class WfeApprovalClaimHandler(ICapitraDbContext db) : IWfeTaskClaimHandler
{
    public bool CanHandle(WfeTaskContext context) => context.WorkflowCode == WfeApprovals.WorkflowCode;

    public async Task HandleAsync(WfeTaskContext context, CancellationToken cancellationToken)
    {
        var maker = await db.Set<WfeInstanceVariable>().AsNoTracking()
            .Where(x => x.WorkflowInstanceId == context.WorkflowInstanceId && x.VariableName == "maker").Select(x => x.VariableValue).FirstOrDefaultAsync(cancellationToken);
        if (maker is not null && string.Equals(maker, context.User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You asked for this, so another user must approve it. The task stays open for them.");
    }
}
