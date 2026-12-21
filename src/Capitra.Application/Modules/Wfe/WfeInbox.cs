using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Mtg;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Wfe;

public sealed record WfeInboxItemDto(
    long InboxId,
    long TaskId,
    long InstanceId,
    long StepInstanceId,
    string Status,
    string? AssignmentType,
    string? AssignedTo,
    string? AssignedRole,
    string? ClaimedBy,
    string? ClaimedByName,
    bool IsClaimedByMe,
    string? Subject,
    string? Route,
    string? RouteParameters,
    string? AllowedActions,
    string? Outcome,
    DateTime CreatedOn,
    DateTime? ClaimedOn,
    DateTime? CompletedOn,
    string? WorkflowCode,
    string? WorkflowName,
    string? StepCode,
    string? StepName,
    string? ModuleCode,
    string? FunctionCode,
    string? EntityType,
    long? EntityId,
    string? EntityRef,
    long? ClientId,
    string? ClientName,
    decimal? Amount,
    string? CurrencyCode,
    string Priority,
    string? Instructions,
    DateTime? DueDate,
    string? AssignedUserId,
    string? AssignedUserName,
    string? AssignedGroup,
    string? ClientNumber = null,
    string? OnBehalfOf = null,
    DateTime? RemindAt = null,
    string? EscalatedFrom = null,
    DateTime? EscalatedAt = null,
    IReadOnlyList<WfeApproverDto>? Approvers = null);

/// <summary>One approver of a parallel approval, with their answer so far (Status OPEN, CLAIMED, IN_PROGRESS, COMPLETED or CANCELLED).</summary>
public sealed record WfeApproverDto(string? UserName, string Status, string? Outcome, DateTime? AnsweredAt);

/// <summary>RoutingMode USER sends the next task to AssignedUserId instead of the workflow default (FINOVA's routing override).</summary>
/// <param name="Values">The step form's values, for a step worked on its form.</param>
public sealed record CompleteInboxItemRequest(
    string? Action, string? Comment, string? RoutingMode = null, string? AssignedUserId = null, IDictionary<string, string?>? Values = null);

/// <summary>
/// My Inbox: the open tasks the signed-in user may work on (assigned to them, or to one of their roles),
/// and claiming, starting and completing them. The user always comes from the login token.
/// </summary>
public sealed class WfeInbox(ICapitraDbContext db, ICurrentUser currentUser, WfeRuntime runtime, IClock clock, IUserDirectory directory, WfeForms forms)
{
    private string Me => currentUser.UserName ?? throw new BusinessRuleException("No signed-in user.");

    /// <summary>A user who is out of office today with the signed-in user as delegate, for one workflow or all (null), and their roles.</summary>
    private sealed record Cover(string UserName, string? WorkflowCode, IReadOnlyList<string> Roles);

    private List<Cover> covers = [];

    /// <summary>Loads whom the signed-in user covers today, so their tasks show in this user's inbox too.</summary>
    private async Task LoadCoversAsync(CancellationToken ct)
    {
        var me = currentUser.UserName;
        if (string.IsNullOrWhiteSpace(me))
            return;
        var today = Gl.GlTime.Today(clock);
        var rules = await db.Set<WfeOutOfOffice>().AsNoTracking()
            .Where(x => x.IsActive && x.DelegateTo == me && x.FromDate <= today && x.ToDate >= today).ToListAsync(ct);
        if (rules.Count == 0)
        {
            covers = [];
            return;
        }

        var users = (await directory.ActiveUsersAsync(ct)).ToDictionary(x => x.UserName, StringComparer.OrdinalIgnoreCase);
        covers = rules.Select(r => new Cover(r.UserName, r.WorkflowCode, users.TryGetValue(r.UserName, out var u) ? u.Roles : [])).ToList();
    }

    public async Task<IReadOnlyList<WfeInboxItemDto>> MyInboxAsync(CancellationToken cancellationToken)
    {
        await LoadCoversAsync(cancellationToken);
        var rows = await Query()
            .Where(x => x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
        // a request I asked for is never a task of mine (Ahmed, 21 Dec 2026): I cancel it on the screen where I made the change
        return await WithEntityAsync(rows.Where(CanAccess).Where(r => !MyOwnApproval(r)).Select(Map).ToList(), cancellationToken);
    }

    private bool MyOwnApproval(WfeInboxItem r) =>
        r.Instance?.Variables is { } v && v.Any(x => x.VariableName == "approval_type")
        && v.Any(x => x.VariableName == "maker" && string.Equals(x.VariableValue, currentUser.UserName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Every open, claimed or in-progress task of every user, for the live operations of the Workflow Engine home.</summary>
    /// <summary>The tasks I completed, the latest 200 first (Ahmed, 19 Dec 2026: the Inbox's Done tab).</summary>
    public async Task<IReadOnlyList<WfeInboxItemDto>> MyDoneAsync(CancellationToken cancellationToken)
    {
        var me = Me;
        var rows = await Query()
            .Where(x => x.InboxStatus == WfeRuntime.Completed && x.ClaimedBy == me)
            .OrderByDescending(x => x.CompletedAt)
            .Take(200)
            .ToListAsync(cancellationToken);
        return await WithEntityAsync(rows.Select(Map).ToList(), cancellationToken);
    }

    public async Task<IReadOnlyList<WfeInboxItemDto>> AllOpenAsync(CancellationToken cancellationToken)
    {
        var rows = await Query()
            .Where(x => x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
        return await WithEntityAsync(rows.Select(Map).ToList(), cancellationToken);
    }

    public async Task<WfeInboxItemDto> GetAsync(long inboxId, CancellationToken cancellationToken)
    {
        await LoadCoversAsync(cancellationToken);
        var row = await Query().FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
            ?? throw new NotFoundException("Workflow inbox item not found.");
        if (!CanAccess(row))
            throw new BusinessRuleException("This task is not assigned to you.");
        var dto = (await WithEntityAsync([Map(row)], cancellationToken))[0];
        // a parallel approval: everyone the step went to, and how they answered
        var others = await db.Set<WfeInboxItem>().AsNoTracking().Where(x => x.StepInstanceId == row.StepInstanceId)
            .OrderBy(x => x.InboxItemId).Select(x => new WfeApproverDto(x.AssignedTo ?? x.AssignedRole, x.InboxStatus, x.Outcome, x.CompletedAt))
            .ToListAsync(cancellationToken);
        return others.Count > 1 ? dto with { Approvers = others } : dto;
    }

    /// <summary>The workflow data of a task's instance: the fields its version declares, then the other values stored.</summary>
    public async Task<WfeInstanceDataDto> DataAsync(long inboxId, CancellationToken cancellationToken)
    {
        await LoadCoversAsync(cancellationToken);
        var row = await db.Set<WfeInboxItem>().AsNoTracking()
            .Include(x => x.Instance!).ThenInclude(x => x.Definition)
            .Include(x => x.Instance!).ThenInclude(x => x.Version)
            .Include(x => x.Instance!).ThenInclude(x => x.Variables)
            .FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
            ?? throw new NotFoundException("Workflow inbox item not found.");
        if (!CanAccess(row))
            throw new BusinessRuleException("This task is not assigned to you.");
        var instance = row.Instance!;
        var values = instance.Variables.GroupBy(v => v.VariableName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().VariableValue, StringComparer.OrdinalIgnoreCase);
        // the workflow's data fields, then the document fields the instance has values for
        var xml = WfeVersions.XmlOf(instance);
        var own = WfeDataFields.Of(xml);
        var fields = (await WfeForms.AllFieldsAsync(db, xml, cancellationToken))
            .Where(f => own.Any(o => string.Equals(o.Name, f.Name, StringComparison.OrdinalIgnoreCase)) || values.ContainsKey(f.Name)).ToList();
        return WfeDataFields.View(fields, values);
    }

    /// <summary>
    /// The step's form with the instance's values, or null when the step has none. It can be filled in while the task is in progress
    /// with the signed-in user and the step has no business screen; otherwise it shows the values only.
    /// </summary>
    public async Task<WfeFormViewDto?> FormAsync(long inboxId, CancellationToken cancellationToken)
    {
        await LoadCoversAsync(cancellationToken);
        var row = await WithStepAsync(inboxId, cancellationToken);
        if (!CanAccess(row))
            throw new BusinessRuleException("This task is not assigned to you.");
        var (form, fields, readOnly) = await StepFormAsync(row, cancellationToken);
        if (form is null)
            return null;
        var values = row.Instance!.Variables.GroupBy(v => v.VariableName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().VariableValue, StringComparer.OrdinalIgnoreCase);
        var editable = !readOnly && row.InboxStatus == WfeRuntime.InProgress && Same(row.ClaimedBy) && string.IsNullOrWhiteSpace(row.Route);
        return (await forms.ViewAsync(form, fields, values, editable, cancellationToken)) with { IsRequest = readOnly };
    }

    private async Task<WfeInboxItem> WithStepAsync(long inboxId, CancellationToken cancellationToken) =>
        await db.Set<WfeInboxItem>().AsNoTracking()
            .Include(x => x.StepInstance)
            .Include(x => x.Instance!).ThenInclude(x => x.Definition)
            .Include(x => x.Instance!).ThenInclude(x => x.Version)
            .Include(x => x.Instance!).ThenInclude(x => x.Variables)
            .FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
        ?? throw new NotFoundException("Workflow inbox item not found.");

    /// <summary>
    /// The document of the task, its fields, and whether it is read-only. A user-defined workflow shows its one document on every step,
    /// read-only: the requester filled it in. A system-built workflow shows the step's own document (or older form), if it has one.
    /// </summary>
    private async Task<(WfeForm? Form, IReadOnlyList<WfeDataField> Fields, bool ReadOnly)> StepFormAsync(WfeInboxItem row, CancellationToken cancellationToken)
    {
        var instance = row.Instance!;
        var xml = WfeVersions.XmlOf(instance);
        var process = BpmnModel.Process(xml);
        string? code;
        var readOnly = process.IsUserDefined;
        if (readOnly)
            code = WfeForms.StartDocumentCode(xml);
        else
        {
            var elementId = row.StepInstance?.ElementId;
            if (string.IsNullOrWhiteSpace(elementId))
                return (null, [], false);
            try
            {
                code = BpmnModel.Element(xml, elementId).FormCode;
            }
            catch (InvalidOperationException)
            {
                return (null, [], false);
            }
        }

        var form = await forms.FindAsync(instance.WorkflowDefinitionId, code, cancellationToken);
        return (form, form is null ? [] : WfeForms.FieldsOf(form, xml), readOnly);
    }

    public async Task<WfeInboxItemDto> ClaimAsync(long inboxId, CancellationToken cancellationToken)
    {
        var row = await AccessibleAsync(inboxId, cancellationToken);
        // a task the away user had claimed is taken over by their delegate
        if (row.InboxStatus is WfeRuntime.Claimed or WfeRuntime.InProgress && !Same(row.ClaimedBy))
            await runtime.TakeOverAsync(row.TaskId, Me, cancellationToken);
        else
            await runtime.ClaimAsync(row.TaskId, Me, cancellationToken);
        return await GetAsync(inboxId, cancellationToken);
    }

    /// <summary>Gives a task I claimed back to the shared list.</summary>
    public async Task ReleaseAsync(long inboxId, CancellationToken cancellationToken)
    {
        var row = await AccessibleAsync(inboxId, cancellationToken);
        await runtime.ReleaseAsync(row.TaskId, Me, cancellationToken);
    }

    public async Task<WfeInboxItemDto> StartAsync(long inboxId, CancellationToken cancellationToken)
    {
        var row = await AccessibleAsync(inboxId, cancellationToken);
        await runtime.StartTaskAsync(row.TaskId, Me, cancellationToken);
        return await GetAsync(inboxId, cancellationToken);
    }

    public async Task<WfeInboxItemDto> CompleteAsync(long inboxId, CompleteInboxItemRequest request, CancellationToken cancellationToken)
    {
        var row = await AccessibleAsync(inboxId, cancellationToken);
        var action = string.IsNullOrWhiteSpace(request.Action) ? "COMPLETE" : request.Action;
        Dictionary<string, string?>? variables = null;
        // a step worked on its document saves the values with the completion (its required fields filled in first);
        // a user-defined workflow's document is the requester's and is never changed by an approver
        if (string.IsNullOrWhiteSpace(row.Route))
        {
            var (form, fields, readOnly) = await StepFormAsync(await WithStepAsync(inboxId, cancellationToken), cancellationToken);
            if (form is not null && !readOnly && !IsSendBack(action))
            {
                variables = await forms.AcceptAsync(form, fields, request.Values, cancellationToken);
                // automatic fields still empty get the user who works the step (or today)
                var known = await db.Set<WfeInstanceVariable>().AsNoTracking().Where(x => x.WorkflowInstanceId == row.WorkflowInstanceId)
                    .ToDictionaryAsync(x => x.VariableName, x => x.VariableValue, StringComparer.OrdinalIgnoreCase, cancellationToken);
                foreach (var (name, value) in await forms.AutoValuesAsync(fields, known, cancellationToken))
                    variables[name] = value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Comment))
            (variables ??= new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase))["TASK_COMMENT"] = request.Comment;
        var toUser = string.Equals(request.RoutingMode, "USER", StringComparison.OrdinalIgnoreCase);
        if (toUser && string.IsNullOrWhiteSpace(request.AssignedUserId))
            throw new BusinessRuleException("Select a user or turn off Assign to a specific user.");
        await runtime.CompleteAsync(row.TaskId, action, Me, variables, toUser ? request.AssignedUserId : null, cancellationToken);
        db.DiscardChanges();
        var done = await Query().FirstAsync(x => x.InboxItemId == inboxId, cancellationToken);
        return Map(done);
    }

    /// <summary>Rejecting or returning a task does not need its form filled in.</summary>
    private static bool IsSendBack(string action) =>
        action.Trim().ToUpperInvariant() is "REJECT" or "RETURN" or "CANCEL";

    private async Task<WfeInboxItem> AccessibleAsync(long inboxId, CancellationToken cancellationToken)
    {
        await LoadCoversAsync(cancellationToken);
        var row = await db.Set<WfeInboxItem>().AsNoTracking().Include(x => x.Instance!).ThenInclude(x => x.Definition)
            .FirstOrDefaultAsync(x => x.InboxItemId == inboxId, cancellationToken)
            ?? throw new NotFoundException("Workflow inbox item not found.");
        if (!CanAccess(row))
            throw new BusinessRuleException("This task is not assigned to you.");
        return row;
    }

    /// <summary>
    /// A claimed task belongs to whoever claimed it; an open one to its user, or to everyone in its role. A delegate also has
    /// the tasks of the users they cover today (in the covered workflows).
    /// </summary>
    private bool CanAccess(WfeInboxItem x) => CanAccessOwn(x) || OnBehalfOf(x) is not null;

    /// <summary>The away user this task reaches the signed-in user for, or null.</summary>
    private string? OnBehalfOf(WfeInboxItem x)
    {
        if (covers.Count == 0 || CanAccessOwn(x))
            return null;
        var code = x.Instance?.Definition?.WorkflowCode;
        foreach (var c in covers.Where(c => c.WorkflowCode is null || string.Equals(c.WorkflowCode, code, StringComparison.OrdinalIgnoreCase)))
        {
            if (x.InboxStatus is WfeRuntime.Claimed or WfeRuntime.InProgress)
            {
                if (string.Equals(x.ClaimedBy, c.UserName, StringComparison.OrdinalIgnoreCase))
                    return c.UserName;
                continue;
            }

            if (string.Equals(x.AssignmentType, "Role", StringComparison.OrdinalIgnoreCase))
            {
                var role = x.AssignedRole ?? x.AssignedTo;
                if (!string.IsNullOrWhiteSpace(role) && c.Roles.Contains(role.Trim(), StringComparer.OrdinalIgnoreCase))
                    return c.UserName;
            }
            else if (string.Equals(x.AssignedTo, c.UserName, StringComparison.OrdinalIgnoreCase))
                return c.UserName;
        }

        return null;
    }

    private bool CanAccessOwn(WfeInboxItem x)
    {
        if (x.InboxStatus is WfeRuntime.Claimed or WfeRuntime.InProgress)
            return Same(x.ClaimedBy);
        if (string.Equals(x.AssignmentType, "Role", StringComparison.OrdinalIgnoreCase))
        {
            var role = x.AssignedRole ?? x.AssignedTo;
            return !string.IsNullOrWhiteSpace(role) && currentUser.Roles.Contains(role.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        return string.Equals(x.AssignmentType, "User", StringComparison.OrdinalIgnoreCase) && Same(x.AssignedTo);
    }

    private bool Same(string? user) =>
        !string.IsNullOrWhiteSpace(user)
        && (string.Equals(user, currentUser.UserName, StringComparison.OrdinalIgnoreCase) || string.Equals(user, currentUser.UserId, StringComparison.OrdinalIgnoreCase));

    private IQueryable<WfeInboxItem> Query() =>
        db.Set<WfeInboxItem>().AsNoTracking()
            .Include(x => x.StepInstance)
            .Include(x => x.Instance!).ThenInclude(x => x.Definition)
            .Include(x => x.Instance!).ThenInclude(x => x.Variables);

    /// <summary>
    /// A purchased-portfolio task shows its portfolio's current figures: the developer as the customer
    /// (name and code), the face value as the amount and the portfolio's currency, where the workflow variables have none.
    /// </summary>
    private async Task<List<WfeInboxItemDto>> WithEntityAsync(List<WfeInboxItemDto> items, CancellationToken cancellationToken)
    {
        items = await WithLoanAsync(items, cancellationToken);
        var ids = items.Where(i => i.EntityType == "PURCHASED_PORTFOLIO" && i.EntityId != null).Select(i => i.EntityId!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return items;
        var portfolios = await db.Set<MtgPurchasedPortfolio>()
            .Where(p => ids.Contains(p.PortfolioId))
            .Join(db.Set<MtgDeveloper>(), p => p.DeveloperId, d => d.DeveloperId,
                (p, d) => new { p.PortfolioId, p.FaceValue, p.CurrencyCode, d.DeveloperId, d.DeveloperCode, d.LegalNameEn, d.LegalNameAr })
            .ToDictionaryAsync(x => x.PortfolioId, cancellationToken);
        return items.Select(i => i.EntityType == "PURCHASED_PORTFOLIO" && i.EntityId is { } id && portfolios.TryGetValue(id, out var p)
            ? i with
            {
                ClientId = i.ClientId ?? p.DeveloperId,
                ClientName = i.ClientName ?? (string.IsNullOrWhiteSpace(p.LegalNameEn) ? p.LegalNameAr : p.LegalNameEn),
                ClientNumber = i.ClientNumber ?? p.DeveloperCode,
                Amount = i.Amount ?? (p.FaceValue > 0 ? p.FaceValue : null),
                CurrencyCode = i.CurrencyCode ?? p.CurrencyCode,
            }
            : i).ToList();
    }

    /// <summary>
    /// A finance's task (LND_LOAN, 28 Nov 2026) shows its customer (name and number), its amount and currency, where the workflow
    /// variables have none, so the Inbox and the task page are filled in.
    /// </summary>
    private async Task<List<WfeInboxItemDto>> WithLoanAsync(List<WfeInboxItemDto> items, CancellationToken cancellationToken)
    {
        var ids = items.Where(i => i.EntityType == "LND_LOAN" && i.EntityId != null).Select(i => i.EntityId!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return items;
        var loans = await db.Set<Capitra.Domain.Modules.Lnd.LndLoan>().AsNoTracking()
            .Where(l => ids.Contains(l.LoanId))
            .Join(db.Set<Capitra.Domain.Modules.Crm.CrmClient>(), l => l.ClientId, c => c.ClientId,
                (l, c) => new { l.LoanId, l.PrincipalAmount, l.CurrencyCode, c.ClientId, c.ClientName, c.ClientNumber })
            .ToDictionaryAsync(x => x.LoanId, cancellationToken);
        return items.Select(i => i.EntityType == "LND_LOAN" && i.EntityId is { } id && loans.TryGetValue(id, out var l)
            ? i with
            {
                ClientId = i.ClientId ?? l.ClientId,
                ClientName = i.ClientName ?? l.ClientName,
                ClientNumber = i.ClientNumber ?? l.ClientNumber,
                Amount = i.Amount ?? l.PrincipalAmount,
                CurrencyCode = i.CurrencyCode ?? l.CurrencyCode,
            }
            : i).ToList();
    }

    private WfeInboxItemDto Map(WfeInboxItem x)
    {
        var vars = x.Instance?.Variables.ToDictionary(v => v.VariableName, v => v.VariableValue, StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        string? V(params string[] names) =>
            names.Select(n => vars.TryGetValue(n, out var v) ? v : null).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        long? L(params string[] names) => long.TryParse(V(names), out var n) ? n : null;
        decimal? D(params string[] names) => decimal.TryParse(V(names), System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
        DateTime? T(params string[] names) => DateTime.TryParse(V(names), System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;

        return new WfeInboxItemDto(
            x.InboxItemId, x.TaskId, x.WorkflowInstanceId, x.StepInstanceId, x.InboxStatus, x.AssignmentType, x.AssignedTo, x.AssignedRole,
            x.ClaimedBy, x.ClaimedBy, Same(x.ClaimedBy), x.Subject, x.Route, x.RouteParameters, x.AllowedActions, x.Outcome,
            x.CreatedAt, x.ClaimedAt, x.CompletedAt,
            x.Instance?.Definition?.WorkflowCode, x.Instance?.Definition?.WorkflowName,
            x.StepInstance?.StepCode, x.StepInstance?.StepName ?? x.Subject,
            V("MODULE_CODE"), V("FUNCTION_CODE"), V("ENTITY_TYPE"), L("ENTITY_ID"),
            V("ENTITY_REF", "BUSINESS_REFERENCE") ?? x.Instance?.BusinessReference,
            L("CLIENT_ID"), V("CLIENT_NAME"), D("AMOUNT"), V("CURRENCY_CODE"), V("PRIORITY") ?? "NORMAL", V("INSTRUCTIONS"), x.DueAt ?? T("DUE_DATE"),
            x.AssignedTo, x.AssignedTo, x.AssignedRole, OnBehalfOf: OnBehalfOf(x),
            RemindAt: x.RemindAt, EscalatedFrom: x.EscalatedFrom, EscalatedAt: x.EscalatedFrom is null ? null : x.EscalatedAt);
    }
}
