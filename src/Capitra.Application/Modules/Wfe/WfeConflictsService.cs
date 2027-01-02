using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Wfe;

/// <summary>One user on both sides of something: the two steps, when each was done.</summary>
public sealed record WfeConflictRowDto(string Kind, string Reference, string Title, string UserName, string FirstStep, DateTime? FirstAt, string SecondStep,
    DateTime? SecondAt, string? Route, long? RouteId);

/// <summary>A user whose roles let them do both sides, or an approval type its role cannot cover.</summary>
public sealed record WfeRoleConflictDto(string? UserName, string? FullName, string Conflict, string Roles);

/// <summary>An approval type switched off: since when, by whom, and what was done by one user alone in the period.</summary>
public sealed record WfeApprovalOffDto(string ModuleCode, string TypeCode, string TypeName, string ApproverRole, string? ChangedBy, DateTime? ChangedAt,
    int DoneAlone, string? DoneBy);

/// <summary>An approval type switched on: the role that approves it and the active users holding that role (never the maker of a request).</summary>
public sealed record WfeApprovalRoleDto(string ModuleCode, string TypeCode, string TypeName, string? Description, string ApproverRole, IReadOnlyList<string> Users,
    bool IsMakerPicks, bool IsDocumentNeeded, string? Warning);

public sealed record WfeConflictsDto(DateOnly From, DateOnly To, IReadOnlyList<WfeConflictRowDto> SameUser, IReadOnlyList<WfeRoleConflictDto> Roles,
    IReadOnlyList<WfeApprovalOffDto> Off, IReadOnlyList<WfeApprovalRoleDto> Approvers);

/// <summary>
/// The maker-checker conflicts report (Ahmed, 22 Dec 2026), read only. Same user, both sides: an approval decided by the user who asked for it,
/// and a consumer finance whose entry, Credit approval and Supplier payment were not done by different users. Conflicting roles: users holding two
/// roles of the finance's workflow that segregation keeps apart, and approval types whose approver role has no member or only one. Approvals
/// switched off: each type that is off, its last change, and the actions done by one user alone in the period.
/// </summary>
public sealed class WfeConflictsService(ICapitraDbContext db, IUserDirectory users)
{
    private static bool Same(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public async Task<WfeConflictsDto> GetAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) (from, to) = (to, from);
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-2);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-2);
        var types = await db.Set<WfeApprovalType>().AsNoTracking().OrderBy(x => x.ModuleCode).ThenBy(x => x.SortOrder).ToListAsync(ct);
        var people = await users.ActiveUsersAsync(ct);
        return new(from, to, await SameUserAsync(start, end, types, ct), await RolesAsync(types, people, ct), await OffAsync(start, end, types, ct),
            Approvers(types, people));
    }

    // ---------------------------------------------------------------- who approves what (Ahmed, 25 Dec 2026)

    /// <summary>Each approval type switched on: its approver role and who holds it today, with a warning when nobody, or one user only, can approve.</summary>
    private static List<WfeApprovalRoleDto> Approvers(List<WfeApprovalType> types, IReadOnlyList<DirectoryUser> people) =>
    [.. types.Where(t => t.IsRequired || t.IsAlways).Select(t =>
    {
        var role = t.ApproverRole;
        var holders = string.IsNullOrWhiteSpace(role) ? [] : people.Where(u => u.Roles.Contains(role, StringComparer.OrdinalIgnoreCase))
            .Select(u => u.UserName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        var warning = string.IsNullOrWhiteSpace(role) ? "No approver role"
            : holders.Count == 0 ? "No user holds this role: nobody can approve it"
            : holders.Count == 1 ? "One user only: their own requests cannot be approved" : null;
        return new WfeApprovalRoleDto(t.ModuleCode, t.TypeCode, t.TypeName, t.Description, role, holders, t.IsMakerPicks, t.IsDocumentNeeded, warning);
    })];

    // ---------------------------------------------------------------- same user, both sides

    private async Task<List<WfeConflictRowDto>> SameUserAsync(DateTime start, DateTime end, List<WfeApprovalType> types, CancellationToken ct)
    {
        var rows = new List<WfeConflictRowDto>();
        // an approval decided by the user who asked for it
        var approvals = await (from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
                               join d in db.Set<WfeWorkflowDefinition>().AsNoTracking() on i.WorkflowDefinitionId equals d.WorkflowDefinitionId
                               join s in db.Set<WfeStepInstance>().AsNoTracking() on i.WorkflowInstanceId equals s.WorkflowInstanceId
                               where d.WorkflowCode == WfeApprovals.WorkflowCode && s.CompletedBy != null && s.CompletedAt >= start && s.CompletedAt < end
                                     && s.CompletedBy == i.StartedBy && (s.ElementType == "userTask" || s.ElementType == "manualTask")
                                     // a request its maker cancelled closes under the maker's name: not a decision (Ahmed, 24 Dec 2026)
                                     && (s.Outcome == null || s.Outcome != "RECALLED")
                               select new { i.WorkflowInstanceId, i.BusinessReference, i.StartedBy, i.StartedAt, s.StepName, s.CompletedAt }).ToListAsync(ct);
        var ids = approvals.Select(x => x.WorkflowInstanceId).ToList();
        var vars = (await db.Set<WfeInstanceVariable>().AsNoTracking()
                .Where(v => ids.Contains(v.WorkflowInstanceId) && (v.VariableName == "title" || v.VariableName == "approval_type"))
                .Select(v => new { v.WorkflowInstanceId, v.VariableName, v.VariableValue }).ToListAsync(ct))
            .ToLookup(v => v.WorkflowInstanceId);
        foreach (var a in approvals)
        {
            var title = vars[a.WorkflowInstanceId].FirstOrDefault(v => v.VariableName == "title")?.VariableValue ?? "";
            var type = vars[a.WorkflowInstanceId].FirstOrDefault(v => v.VariableName == "approval_type")?.VariableValue;
            var name = types.FirstOrDefault(t => t.TypeCode == type)?.TypeName ?? type ?? "Approval";
            rows.Add(new($"Approval · {name}", a.BusinessReference ?? "—", title, a.StartedBy, "Asked for it", a.StartedAt, "Decided it", a.CompletedAt,
                null, null));
        }

        // a consumer finance: entry, Credit approval and Supplier payment by different users
        var steps = await (from l in db.Set<LndLoan>().AsNoTracking()
                           from s in db.Set<WfeStepInstance>().AsNoTracking()
                           where l.WorkflowInstanceId == s.WorkflowInstanceId && s.CompletedBy != null && (s.StepCode == LndCfFinanceRules.Credit || s.StepCode == LndCfFinanceRules.SupplierPayment)
                           select new { l.LoanId, l.LoanNumber, l.ClientId, l.CreatedBy, l.CreatedAt, s.StepCode, s.CompletedBy, s.CompletedAt }).ToListAsync(ct);
        var clients = await ClientsAsync([.. steps.Select(x => x.ClientId).Distinct()], ct);
        foreach (var g in steps.GroupBy(x => x.LoanId))
        {
            var first = g.First();
            var credit = g.Where(x => x.StepCode == LndCfFinanceRules.Credit).OrderByDescending(x => x.CompletedAt).FirstOrDefault();
            var pay = g.Where(x => x.StepCode == LndCfFinanceRules.SupplierPayment).OrderByDescending(x => x.CompletedAt).FirstOrDefault();
            var title = clients.GetValueOrDefault(first.ClientId, "");
            void Add(string by, string a, DateTime? aAt, string b, DateTime? bAt)
            {
                if (bAt is { } t && t >= start && t < end)
                    rows.Add(new("Consumer finance", first.LoanNumber, title, by, a, aAt, b, bAt, "lnd-loan", first.LoanId));
            }
            if (credit is not null && Same(credit.CompletedBy, first.CreatedBy)) Add(first.CreatedBy, "New Finance", first.CreatedAt, "Credit approval", credit.CompletedAt);
            if (pay is not null && Same(pay.CompletedBy, first.CreatedBy)) Add(first.CreatedBy, "New Finance", first.CreatedAt, "Supplier payment", pay.CompletedAt);
            if (pay is not null && credit is not null && Same(pay.CompletedBy, credit.CompletedBy))
                Add(credit.CompletedBy!, "Credit approval", credit.CompletedAt, "Supplier payment", pay.CompletedAt);
        }
        return [.. rows.OrderByDescending(x => x.SecondAt)];
    }

    private async Task<Dictionary<long, string>> ClientsAsync(List<long> ids, CancellationToken ct) =>
        await db.Set<CrmClient>().AsNoTracking().Where(c => ids.Contains(c.ClientId)).ToDictionaryAsync(c => c.ClientId, c => c.ClientName, ct);

    // ---------------------------------------------------------------- conflicting roles

    private async Task<List<WfeRoleConflictDto>> RolesAsync(List<WfeApprovalType> types, IReadOnlyList<DirectoryUser> people, CancellationToken ct)
    {
        var rows = new List<WfeRoleConflictDto>();
        static bool Has(DirectoryUser u, string? role) => role is not null && u.Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

        // the consumer finance workflow's roles that segregation keeps apart
        var xml = await db.Set<WfeWorkflowDefinition>().AsNoTracking().Where(x => x.WorkflowCode == LndCfFinanceRules.WorkflowCode).Select(x => x.BpmnXml).FirstOrDefaultAsync(ct);
        const string entry = "SALES_OFFICER";
        var credit = xml is null ? null : BpmnModel.StepByCode(xml, LndCfFinanceRules.Credit)?.Assignee;
        var pay = xml is null ? null : BpmnModel.StepByCode(xml, LndCfFinanceRules.SupplierPayment)?.Assignee;
        foreach (var u in people)
        {
            if (Has(u, entry) && Has(u, credit)) rows.Add(new(u.UserName, u.FullName, "Enters a finance and approves its credit", $"{entry} · {credit}"));
            if (Has(u, credit) && Has(u, pay)) rows.Add(new(u.UserName, u.FullName, "Approves a finance's credit and pays its supplier", $"{credit} · {pay}"));
            if (Has(u, entry) && Has(u, pay)) rows.Add(new(u.UserName, u.FullName, "Enters a finance and pays its supplier", $"{entry} · {pay}"));
        }

        // approval types switched on whose approver role has no member, or one only (that user's own requests cannot be approved)
        foreach (var t in types.Where(t => t.IsRequired || t.IsAlways))
        {
            var members = people.Where(u => Has(u, t.ApproverRole)).ToList();
            if (string.IsNullOrWhiteSpace(t.ApproverRole))
                rows.Add(new(null, null, $"\"{t.TypeName}\" has no approver role", "—"));
            else if (members.Count == 0)
                rows.Add(new(null, null, $"No user holds {t.ApproverRole}: nobody can approve \"{t.TypeName}\"", t.ApproverRole));
            else if (members.Count == 1)
                rows.Add(new(members[0].UserName, members[0].FullName, $"The only {t.ApproverRole}: their own \"{t.TypeName}\" requests cannot be approved",
                    t.ApproverRole));
        }
        return rows;
    }

    // ---------------------------------------------------------------- approvals switched off

    private async Task<List<WfeApprovalOffDto>> OffAsync(DateTime start, DateTime end, List<WfeApprovalType> types, CancellationToken ct)
    {
        var off = types.Where(t => !t.IsRequired && !t.IsAlways).ToList();
        var codes = off.Select(t => t.TypeCode).ToList();
        var skips = (await db.Set<WfeApprovalSkip>().AsNoTracking().Where(x => codes.Contains(x.TypeCode) && x.CreatedAt >= start && x.CreatedAt < end)
                .Select(x => new { x.TypeCode, x.CreatedBy }).ToListAsync(ct))
            .ToLookup(x => x.TypeCode);
        return [.. off.Select(t =>
        {
            var done = skips[t.TypeCode].ToList();
            var by = done.Count == 0 ? null
                : string.Join(", ", done.GroupBy(x => x.CreatedBy).OrderByDescending(g => g.Count()).Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Key} ({g.Count()})")));
            return new WfeApprovalOffDto(t.ModuleCode, t.TypeCode, t.TypeName, t.ApproverRole, t.UpdatedBy ?? t.CreatedBy, t.UpdatedAt ?? t.CreatedAt, done.Count, by);
        })];
    }
}
