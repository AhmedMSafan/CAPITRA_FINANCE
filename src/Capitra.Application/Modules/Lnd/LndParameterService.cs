using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using S = Capitra.Application.Modules.Lnd.LndParameterCatalog.Statuses;

namespace Capitra.Application.Modules.Lnd;

public sealed record LndParameterPendingDto(
    long ParameterValueId, string Value, string ValueLabel, DateOnly EffectiveFromDate, string? DecisionReference, string Reason,
    string RequestedBy, DateTime RequestedAt, bool CanApprove, string? ApproveBlockedReason);

public sealed record LndParameterDto(
    string Code, string Group, string Label, string Help, string Type, bool IsLegal, decimal? Min, decimal? Max, string? Unit,
    string? SuggestedValue, string? SuggestedLabel, string? Source,
    string? Value, string? ValueLabel, DateOnly? EffectiveFromDate, string? DecisionReference, string? ApprovedBy, DateTime? ApprovedAt,
    string? NextValueLabel, DateOnly? NextEffectiveFromDate, LndParameterPendingDto? Pending);

public sealed record LndScopeDto(
    string Code, string Title, string Description, string Icon, int PendingCount, IReadOnlyList<string> Problems, IReadOnlyList<LndParameterDto> Parameters);

public sealed record LndParameterHistoryDto(
    long ParameterValueId, string Code, string Label, string ScopeCode, string ValueLabel, DateOnly EffectiveFromDate, string? DecisionReference,
    string StatusCode, string Reason, string RequestedBy, DateTime RequestedAt, string? DecidedBy, DateTime? DecidedAt, string? DecisionNotes);

public sealed record LndParametersPageDto(DateOnly Today, bool CanEdit, bool CanApprove, IReadOnlyList<LndScopeDto> Scopes, IReadOnlyList<LndParameterHistoryDto> History);

public sealed record LndParameterRequestDto(string? Value, DateOnly? EffectiveFromDate, string? DecisionReference, string? Reason, string? PickedApprover = null);

public sealed record LndParameterDecisionDto(string? Notes);

/// <summary>One parameter of a request that changes several together.</summary>
public sealed record LndParameterGroupItemDto(string? Code, string? Value);

/// <summary>
/// Several parameters of one licence changed together, from one date, for one reason, approved as one Inbox task (23 Dec 2026): the
/// provision table (bucket ends, rates and stages), and any row of the CF line parameters that holds more than one parameter.
/// </summary>
public sealed record LndParameterGroupRequestDto(string? Title, IReadOnlyList<LndParameterGroupItemDto>? Values, DateOnly? EffectiveFromDate,
    string? DecisionReference, string? Reason, string? PickedApprover = null);

/// <summary>The value of a Retail Lending parameter on a business day, for the lending engine (decision gates, end of day).</summary>
public interface ILndParameters
{
    /// <summary>The approved value in force, or null when there is none (the caller must then stop: no value means no lending).</summary>
    Task<string?> ValueAsync(string code, string scope, DateOnly day, CancellationToken cancellationToken);

    Task<decimal?> NumberAsync(string code, string scope, DateOnly day, CancellationToken cancellationToken);

    /// <summary>The go-live check of a licence: missing values and values that do not fit together. Empty means it can lend.</summary>
    Task<IReadOnlyList<string>> ProblemsAsync(string scope, DateOnly day, CancellationToken cancellationToken);
}

/// <summary>
/// Retail Lending > Parameters. A new value is a request with an effective date and, for a legal figure, the FRA decision it comes
/// from. It is used only after another user approves it (four eyes, always). Values are never edited or deleted, so every past
/// day's value can be shown. A value cannot start before today: a past day keeps the value that was in force on it.
/// </summary>
public sealed class LndParameterService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, IServiceProvider services) : ILndParameters
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private bool SameUser(string? by) => SameUser(by, User);

    private static bool SameUser(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The approval type of a new value (Ahmed, 21 Dec 2026): on, the request goes to the Inbox; off, it is in force at once.</summary>
    public const string ParameterApproval = "LND_PARAMETER_CHANGE";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, Cairo));

    public async Task<LndParametersPageDto> GetAsync(bool canEdit, bool canApprove, CancellationToken cancellationToken)
    {
        var rows = await db.Set<LndParameterValue>().AsNoTracking().ToListAsync(cancellationToken);
        var today = Today;
        // a value waiting for approval is in the Inbox (21 Dec 2026): who has it, for "In the Inbox · with …"
        var inbox = await Approvals.OpenOfTypeAsync(ParameterApproval, cancellationToken);

        var scopes = LndParameterCatalog.Scopes.Select(s =>
        {
            var parameters = LndParameterCatalog.Parameters.Where(d => d.Scopes.Contains(s.Code)).Select(d =>
            {
                var now = LndParameterCatalog.InForce(rows, d.Code, s.Code, today);
                var next = LndParameterCatalog.Next(rows, d.Code, s.Code, today);
                var p = rows.FirstOrDefault(x => x.ParameterCode == d.Code && x.ScopeCode == s.Code && x.StatusCode == S.Pending);
                var suggested = d.Suggested?.GetValueOrDefault(s.Code);
                return new LndParameterDto(d.Code, d.Group, d.Label, d.Help, ModuleSettingCatalog.TypeCode(d.Type), d.IsLegal, d.Min, d.Max, d.Unit,
                    suggested, suggested is null ? null : LndParameterCatalog.Display(d, suggested), d.Source,
                    now?.ValueText, now is null ? null : LndParameterCatalog.Display(d, now.ValueText), now?.EffectiveFromDate, now?.DecisionReference,
                    now?.DecidedBy, now?.DecidedAt,
                    next is null ? null : LndParameterCatalog.Display(d, next.ValueText), next?.EffectiveFromDate,
                    p is null ? null : new LndParameterPendingDto(p.ParameterValueId, p.ValueText, LndParameterCatalog.Display(d, p.ValueText),
                        p.EffectiveFromDate, p.DecisionReference, p.RequestReason, p.RequestedBy, p.RequestedAt,
                        false, inbox.TryGetValue(p.ParameterValueId, out var with) ? $"In the Inbox · with {with}" : "Waiting for approval"));
            }).ToList();
            return new LndScopeDto(s.Code, s.Title, s.Description, s.Icon, parameters.Count(x => x.Pending is not null),
                LndParameterCatalog.Problems(rows, s.Code, today), parameters);
        }).ToList();

        var history = rows.OrderByDescending(x => x.ParameterValueId).Take(200).Select(h =>
        {
            var d = LndParameterCatalog.Find(h.ParameterCode);
            return new LndParameterHistoryDto(h.ParameterValueId, h.ParameterCode, d?.Label ?? h.ParameterCode, h.ScopeCode,
                d is null ? h.ValueText : LndParameterCatalog.Display(d, h.ValueText), h.EffectiveFromDate, h.DecisionReference, h.StatusCode,
                h.RequestReason, h.RequestedBy, h.RequestedAt, h.DecidedBy, h.DecidedAt, h.DecisionNotes);
        }).ToList();

        return new LndParametersPageDto(today, canEdit, canApprove, scopes, history);
    }

    /// <summary>Asks for a new value. One request per parameter and licence at a time; the requester's own earlier request is replaced.</summary>
    public async Task<string> RequestAsync(string code, string scope, LndParameterRequestDto dto, CancellationToken cancellationToken)
    {
        var d = LndParameterCatalog.Find(code) ?? throw new NotFoundException($"Parameter {code} was not found.");
        var s = LndParameterCatalog.FindScope(scope) ?? throw new NotFoundException($"Licence {scope} was not found.");
        if (!d.Scopes.Contains(s.Code)) throw new BusinessRuleException($"{d.Label} does not apply to {s.Title}.");

        var errors = new Dictionary<string, string[]>();
        var (value, error) = LndParameterCatalog.Normalize(d, dto.Value);
        if (error is not null) errors["value"] = [error];
        var today = Today;
        if (dto.EffectiveFromDate is not { } from) errors["effectiveFromDate"] = ["Enter the date the value starts."];
        else if (from < today) errors["effectiveFromDate"] = ["A value cannot start before today."];
        var reference = Blank(dto.DecisionReference);
        if (d.IsLegal && reference is null) errors["decisionReference"] = ["Enter the FRA decision this value comes from."];
        var reason = Blank(dto.Reason);
        if (reason is null) errors["reason"] = ["Give the reason for the change."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        var rows = await db.Set<LndParameterValue>().Where(x => x.ParameterCode == d.Code && x.ScopeCode == s.Code).ToListAsync(cancellationToken);
        if (rows.FirstOrDefault(x => x.StatusCode == S.Pending) is { } pending)
            throw new BusinessRuleException($"{pending.RequestedBy} has already asked for a new value; it waits in the Inbox. It must be approved or rejected first.");
        var inForce = LndParameterCatalog.InForce(rows, d.Code, s.Code, dto.EffectiveFromDate!.Value);
        if (inForce is not null && inForce.ValueText == value && inForce.EffectiveFromDate == dto.EffectiveFromDate)
            throw new BusinessRuleException("This value is already approved from this date.");

        // a second user through the Inbox, when Consumer finance settings › Approvals say so (21 Dec 2026); otherwise in force at once
        var needed = await Approvals.IsNeededAsync(ParameterApproval, cancellationToken);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var row = new LndParameterValue
        {
            ParameterCode = d.Code, ScopeCode = s.Code, ValueText = value!, EffectiveFromDate = dto.EffectiveFromDate.Value,
            DecisionReference = reference, RequestReason = reason!, StatusCode = needed ? S.Pending : S.Approved, RequestedBy = User, RequestedAt = clock.UtcNow,
        };
        if (!needed) Decide(row, S.Approved, "No approval needed (Consumer finance settings).");
        db.Set<LndParameterValue>().Add(row);
        await db.SaveChangesAsync(cancellationToken);
        if (needed)
            await Approvals.RequestAsync(new WfeApprovalRequest(ParameterApproval, row.ParameterValueId, d.Code,
                $"{d.Label}: {LndParameterCatalog.Display(d, row.ValueText)} from {row.EffectiveFromDate:d MMM yyyy}", PickedUser: dto.PickedApprover), cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return needed ? "Sent for approval: it waits in the Inbox." : "Saved: the value is in force from its date.";
    }

    /// <summary>
    /// Asks for several values together (23 Dec 2026): each is checked as on its own, the values left as they are skipped, and the result must
    /// fit together (bucket ends growing, rates not falling from one bucket to the next, stage 3 after stage 2). The rows share the request's
    /// user and time, which is how the group is found again; one Inbox task, on the first row, approves or rejects them all.
    /// </summary>
    public async Task<string> RequestGroupAsync(string scope, LndParameterGroupRequestDto dto, CancellationToken cancellationToken)
    {
        var s = LndParameterCatalog.FindScope(scope) ?? throw new NotFoundException($"Licence {scope} was not found.");
        var errors = new Dictionary<string, string[]>();
        var today = Today;
        if (dto.EffectiveFromDate is not { } from) { errors["effectiveFromDate"] = ["Enter the date the values start."]; from = today; }
        else if (from < today) errors["effectiveFromDate"] = ["A value cannot start before today."];
        var reference = Blank(dto.DecisionReference);
        var reason = Blank(dto.Reason);
        if (reason is null) errors["reason"] = ["Give the reason for the change."];

        var codes = (dto.Values ?? []).Select(v => v.Code ?? "").ToList();
        if (codes.Count == 0) throw new BusinessRuleException("Nothing to change.");
        if (codes.Distinct(StringComparer.Ordinal).Count() != codes.Count) throw new BusinessRuleException("A parameter is given twice.");
        var rows = await db.Set<LndParameterValue>().Where(x => codes.Contains(x.ParameterCode) && x.ScopeCode == s.Code).ToListAsync(cancellationToken);
        var changes = new List<(LndParameterDefinition D, string Value)>();
        foreach (var item in dto.Values!)
        {
            var d = LndParameterCatalog.Find(item.Code ?? "") ?? throw new NotFoundException($"Parameter {item.Code} was not found.");
            if (!d.Scopes.Contains(s.Code)) throw new BusinessRuleException($"{d.Label} does not apply to {s.Title}.");
            var (value, error) = LndParameterCatalog.Normalize(d, item.Value);
            if (error is not null) { errors[d.Code] = [$"{d.Label}: {error}"]; continue; }
            if (LndParameterCatalog.InForce(rows, d.Code, s.Code, from)?.ValueText == value) continue; // left as it is
            if (d.IsLegal && reference is null) errors["decisionReference"] = ["Enter the FRA decision or policy these values come from."];
            if (rows.FirstOrDefault(x => x.ParameterCode == d.Code && x.StatusCode == S.Pending) is { } pending)
                throw new BusinessRuleException($"{d.Label}: {pending.RequestedBy} has already asked for a new value; it waits in the Inbox.");
            changes.Add((d, value!));
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        if (changes.Count == 0) throw new BusinessRuleException("Nothing changed: every value is the one in force.");

        // the values together, the new ones over those in force on the date, must fit
        var all = await db.Set<LndParameterValue>().AsNoTracking().Where(x => x.ScopeCode == s.Code && x.StatusCode == S.Approved).ToListAsync(cancellationToken);
        decimal? Num(string code) => changes.FirstOrDefault(c => c.D.Code == code).Value is { } v ? decimal.Parse(v, NumberStyles.Number, CultureInfo.InvariantCulture)
            : LndParameterCatalog.InForce(all, code, s.Code, from)?.ValueText is { } t ? decimal.Parse(t, NumberStyles.Number, CultureInfo.InvariantCulture) : null;
        string[] ends = [LndParameterCatalog.Codes.Bucket1MaxDays, LndParameterCatalog.Codes.Bucket2MaxDays, LndParameterCatalog.Codes.Bucket3MaxDays, LndParameterCatalog.Codes.Bucket4MaxDays];
        string[] rates = [LndParameterCatalog.Codes.Provision1Pct, LndParameterCatalog.Codes.Provision2Pct, LndParameterCatalog.Codes.Provision3Pct,
            LndParameterCatalog.Codes.Provision4Pct, LndParameterCatalog.Codes.Provision5Pct];
        var fit = new List<string>();
        for (var i = 1; i < ends.Length; i++)
            if (Num(ends[i - 1]) is { } low && Num(ends[i]) is { } high && high <= low) fit.Add($"Bucket {i + 1} must end later than bucket {i}.");
        for (var i = 1; i < rates.Length; i++)
            if (Num(rates[i - 1]) is { } low && Num(rates[i]) is { } high && high < low) fit.Add($"The rate of bucket {i + 1} cannot be lower than bucket {i}.");
        if (Num(LndParameterCatalog.Codes.Stage2FromBucket) is { } s2 && Num(LndParameterCatalog.Codes.Stage3FromBucket) is { } s3 && s3 <= s2)
            fit.Add("Stage 3 must start at a later bucket than stage 2.");
        if (fit.Count > 0) throw new BusinessValidationException(new Dictionary<string, string[]> { ["values"] = [.. fit] });

        var needed = await Approvals.IsNeededAsync(ParameterApproval, cancellationToken);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var at = clock.UtcNow;
        var made = changes.Select(c => new LndParameterValue
        {
            ParameterCode = c.D.Code, ScopeCode = s.Code, ValueText = c.Value, EffectiveFromDate = from, DecisionReference = reference, RequestReason = reason!,
            StatusCode = needed ? S.Pending : S.Approved, RequestedBy = User, RequestedAt = at,
        }).ToList();
        foreach (var r in made)
        {
            if (!needed) Decide(r, S.Approved, "No approval needed (Consumer finance settings).");
            db.Set<LndParameterValue>().Add(r);
        }
        await db.SaveChangesAsync(cancellationToken);
        if (needed)
        {
            var title = Blank(dto.Title) ?? string.Join(", ", changes.Select(c => c.D.Label));
            await Approvals.RequestAsync(new WfeApprovalRequest(ParameterApproval, made[0].ParameterValueId, made[0].ParameterCode,
                $"{(title.Length > 150 ? title[..150] : title)} from {from:d MMM yyyy}", PickedUser: dto.PickedApprover), cancellationToken);
        }
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return needed ? "Sent for approval as one task: it waits in the Inbox." : "Saved: the values are in force from their date.";
    }

    /// <summary>The rows asked for together with a row: same licence, user and time (a single request is a group of one).</summary>
    private async Task<List<LndParameterValue>> GroupAsync(LndParameterValue r, bool tracked, CancellationToken cancellationToken)
    {
        var q = db.Set<LndParameterValue>().Where(x => x.ScopeCode == r.ScopeCode && x.RequestedBy == r.RequestedBy && x.RequestedAt == r.RequestedAt
            && x.EffectiveFromDate == r.EffectiveFromDate && x.StatusCode == r.StatusCode);
        var list = await (tracked ? q : q.AsNoTracking()).OrderBy(x => x.ParameterValueId).ToListAsync(cancellationToken);
        return list.Count == 0 ? [r] : list;
    }

    /// <summary>
    /// Carries out the Inbox decision on a requested value (the approval type LND_PARAMETER_CHANGE). The approval engine has already checked
    /// that the approver is not the user who asked.
    /// </summary>
    public async Task DecideAsync(long id, bool approve, string approver, string? notes, CancellationToken cancellationToken)
    {
        var r = await PendingAsync(id, cancellationToken);
        // a request of several values (23 Dec 2026) is decided as one
        var group = await GroupAsync(r, true, cancellationToken);
        var recall = services.GetRequiredService<WfeRecall>().Active;
        if (recall)
        {
            // the maker recalls the request (21 Dec 2026): the values in force stay
            foreach (var g in group) Decide(g, S.Withdrawn, "Cancelled by the user who asked.");
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        if (SameUser(r.RequestedBy, approver)) throw new BusinessRuleException("You asked for this value. Another user must approve it.");
        if (approve && r.EffectiveFromDate < Today) throw new BusinessRuleException("The value's start date has passed. Reject it and ask again with a new date.");
        foreach (var g in group)
        {
            g.StatusCode = approve ? S.Approved : S.Rejected;
            g.DecidedBy = approver;
            g.DecidedAt = clock.UtcNow;
            g.DecisionNotes = Blank(notes);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>What the approval screen shows of a requested value: the parameter, the value in force and the new one, from when and why.</summary>
    public async Task<WfeApprovalDetailDto> DescribeAsync(long id, CancellationToken cancellationToken)
    {
        var r = await db.Set<LndParameterValue>().AsNoTracking().SingleOrDefaultAsync(x => x.ParameterValueId == id, cancellationToken)
            ?? throw new NotFoundException($"Parameter value {id} was not found.");
        var group = await GroupAsync(r, false, cancellationToken);
        var codes = group.Select(x => x.ParameterCode).ToList();
        var rows = await db.Set<LndParameterValue>().AsNoTracking().Where(x => codes.Contains(x.ParameterCode) && x.ScopeCode == r.ScopeCode).ToListAsync(cancellationToken);
        // each value: in force now → new (23 Dec 2026: a request of several values shows them all)
        var lines = group.Select(g =>
        {
            var d = LndParameterCatalog.Find(g.ParameterCode);
            string Show(string? v) => v is null ? "—" : d is null ? v : LndParameterCatalog.Display(d, v);
            var now = LndParameterCatalog.InForce(rows, g.ParameterCode, g.ScopeCode, Today);
            return (Label: d?.Label ?? g.ParameterCode, Now: Show(now?.ValueText), New: Show(g.ValueText));
        }).ToList();
        var facts = new List<WfeApprovalFactDto> { new("Licence", LndParameterCatalog.FindScope(r.ScopeCode)?.Title ?? r.ScopeCode) };
        if (lines.Count == 1)
        {
            facts.Insert(0, new("Parameter", lines[0].Label));
            facts.Add(new("In force now", lines[0].Now));
            facts.Add(new("New value", lines[0].New));
        }
        else facts.AddRange(lines.Select(l => new WfeApprovalFactDto(l.Label, $"{l.Now} → {l.New}")));
        facts.Add(new("From", r.EffectiveFromDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture)));
        facts.Add(new("FRA decision or policy", r.DecisionReference ?? "—"));
        facts.Add(new("Reason", r.RequestReason));
        return new WfeApprovalDetailDto(facts, [.. lines.Select(l => $"{l.Label}: {l.Now} → {l.New}")], "Open the CF line parameters", "adm-cf-line-parameters", null);
    }

    public async Task<string?> ValueAsync(string code, string scope, DateOnly day, CancellationToken cancellationToken)
    {
        var rows = await db.Set<LndParameterValue>().AsNoTracking()
            .Where(x => x.ParameterCode == code && x.ScopeCode == scope && x.StatusCode == S.Approved && x.EffectiveFromDate <= day)
            .ToListAsync(cancellationToken);
        return LndParameterCatalog.InForce(rows, code, scope, day)?.ValueText;
    }

    public async Task<decimal?> NumberAsync(string code, string scope, DateOnly day, CancellationToken cancellationToken) =>
        await ValueAsync(code, scope, day, cancellationToken) is { } v ? decimal.Parse(v, NumberStyles.Number, CultureInfo.InvariantCulture) : null;

    public async Task<IReadOnlyList<string>> ProblemsAsync(string scope, DateOnly day, CancellationToken cancellationToken)
    {
        var rows = await db.Set<LndParameterValue>().AsNoTracking()
            .Where(x => x.ScopeCode == scope && x.StatusCode == S.Approved && x.EffectiveFromDate <= day)
            .ToListAsync(cancellationToken);
        return LndParameterCatalog.Problems(rows, scope, day);
    }

    private async Task<LndParameterValue> PendingAsync(long id, CancellationToken cancellationToken)
    {
        var r = await db.Set<LndParameterValue>().SingleOrDefaultAsync(x => x.ParameterValueId == id, cancellationToken)
            ?? throw new NotFoundException($"Parameter value {id} was not found.");
        return r.StatusCode == S.Pending ? r : throw new BusinessRuleException("This value is no longer waiting for approval.");
    }

    private void Decide(LndParameterValue r, string status, string? notes)
    {
        r.StatusCode = status;
        r.DecidedBy = User;
        r.DecidedAt = clock.UtcNow;
        r.DecisionNotes = notes;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
