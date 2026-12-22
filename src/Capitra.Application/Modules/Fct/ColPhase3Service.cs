using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Modules.Wfe;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

public sealed record ColAssignRuleDto(long RuleId, int OrderNo, string Name, int? DaysFrom, int? DaysTo, decimal? AmountFrom, decimal? AmountTo,
    string? ProductCode, string? ProductName, IReadOnlyList<string> Governorates, IReadOnlyList<string> Collectors, IReadOnlyList<string> CollectorNames,
    string PickCode, int? MaxPerCollector, bool IsActive, string? PendingBy, bool IsNew, bool CanDecide);

public sealed record ColAssignCollectorDto(string UserName, string Name, int Finances);

public sealed record ColAssignRulesDto(IReadOnlyList<ColAssignRuleDto> Rules, IReadOnlyList<ColAssignCollectorDto> Collectors,
    IReadOnlyList<ColOptionDto> Products, IReadOnlyList<ColOptionDto> Governorates, bool MoveOnChange, bool CanEdit);

public sealed record ColAssignRuleSaveDto(long? RuleId, int OrderNo, string? Name, int? DaysFrom, int? DaysTo, decimal? AmountFrom, decimal? AmountTo,
    string? ProductCode, IReadOnlyList<string>? Governorates, IReadOnlyList<string>? Collectors, string? PickCode, int? MaxPerCollector, bool IsActive,
    string? PickedApprover = null);

public sealed record ColDecisionDto(bool Approve, string? Comment = null);

public sealed record ColVisitDto(long VisitId, long LoanId, string LoanNumber, string ClientName, string? Mobile, string Address, DateOnly VisitDate,
    string Collector, string CollectorName, string PlannedByName, string? Note, string StatusCode, string? OutcomeCode, string? ResultNote, DateTime? DoneAt,
    int DaysLate, decimal OverdueAmount);

public sealed record ColVisitPlanDto(DateOnly? VisitDate, string? Address, string? Collector, string? Note);

public sealed record ColVisitResultDto(string? OutcomeCode, string? Note, decimal? PromiseAmount, DateOnly? PromiseDate);

public sealed record ColRepossessionDto(long RepossessionId, string StatusCode, string Reason, DateOnly OpenedDate, string OpenedByName, string? DecidedByName,
    DateOnly? TakenDate, string? Storage, string? ConditionCode, decimal? EstimatedValue, decimal? OwedAtRepossession, DateOnly? SaleDate, string? Buyer,
    decimal? SalePrice, string? BankAccount, string? SaleStatusCode, decimal? ResaleLoss, decimal? Surplus, string SurplusRule, string? GlTranSetId,
    string? SaleSurplusRule, string? SaleByName, bool CanDecideSale, string? ReversalStatusCode = null, string? ReversalKindCode = null,
    string? ReversalReason = null, string? ReversalRequestedBy = null, bool CanReverse = false);

public sealed record ColBankAccountOptionDto(long AccountId, string Label, string GlCode);

public sealed record ColRepossessionViewDto(ColRepossessionDto? Repossession, string Goods, string Supplier, decimal PayoffToday, bool CanOpen, bool CanDecide,
    bool CanWork, IReadOnlyList<ColBankAccountOptionDto> Accounts, decimal? GoodsPrice, DateOnly BoughtOn, DateOnly Today);

public sealed record ColRepossessionOpenDto(string? Reason, string? PickedApprover = null);

public sealed record ColRepossessionTakenDto(DateOnly? TakenDate, string? Storage, string? ConditionCode, decimal? EstimatedValue);

public sealed record ColRepossessionSaleDto(DateOnly? SaleDate, string? Buyer, decimal? SalePrice, long? AccountId, string? SurplusRule,
    string? PickedApprover = null);

public sealed record ColPerformanceRowDto(string Collector, string Name, int Finances, decimal OverdueAmount, int Contacts, int Visits, int PromisesMade,
    int PromisesKept, int PromisesBroken, decimal Collected, int Settlements, int SentToLegal);

public sealed record ColPerformanceDto(DateOnly From, DateOnly To, IReadOnlyList<ColPerformanceRowDto> Rows);

/// <summary>
/// Collections Phase 3 (agreed with Ahmed, 18 Dec 2026, Previews 32 to 35): A the assignment rules and assigning automatically (End of Day and a
/// supervisor's Assign automatically now), B field visits, C repossession of the goods of a consumer finance, D collector performance.
/// </summary>
public sealed class ColPhase3Service(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay, IModuleSettings settings,
    IUserDirectory users, ColCollectionsService collections, AdmProductEventRuleService rules, ProductActionPosting posting, LndLoanService loans,
    IServiceProvider services)
{
    /// <summary>The approval types (Collection Settings, Approvals; through the Inbox, Ahmed 20 Dec 2026).</summary>
    public const string RuleApproval = "COL_ASSIGN_RULE";
    public const string RepossessionApproval = "COL_REPOSSESSION";
    public const string SaleApproval = "COL_REPOSSESSION_SALE";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public const string Auto = "AUTO";
    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";
    private static string[] Split(string? s) => (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static string? Cut(string? s, int n) => s is null ? null : s.Length <= n ? s : s[..n];
    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>The governorates of the Egyptian national ID (digits 8 and 9: where the birth was registered).</summary>
    public static readonly ColOptionDto[] Governorates =
    [
        new("01", "Cairo"), new("02", "Alexandria"), new("03", "Port Said"), new("04", "Suez"), new("11", "Damietta"), new("12", "Dakahlia"),
        new("13", "Sharkia"), new("14", "Qalyubia"), new("15", "Kafr El Sheikh"), new("16", "Gharbia"), new("17", "Monufia"), new("18", "Beheira"),
        new("19", "Ismailia"), new("21", "Giza"), new("22", "Beni Suef"), new("23", "Fayoum"), new("24", "Minya"), new("25", "Assiut"),
        new("26", "Sohag"), new("27", "Qena"), new("28", "Aswan"), new("29", "Luxor"), new("31", "Red Sea"), new("32", "New Valley"),
        new("33", "Matrouh"), new("34", "North Sinai"), new("35", "South Sinai"), new("88", "Born outside Egypt"),
    ];

    public static string? GovernorateOf(string? nationalId) =>
        nationalId is { Length: 14 } n && n.All(char.IsAsciiDigit) ? n.Substring(7, 2) : null;

    // ================================================================ A. assignment rules

    private sealed record RuleValues(int OrderNo, string Name, int? DaysFrom, int? DaysTo, decimal? AmountFrom, decimal? AmountTo, string? ProductCode,
        string? Governorates, string Collectors, string PickCode, int? MaxPerCollector, bool IsActive);

    private static RuleValues ValuesOf(ColAssignRule r) => r.PendingJson is { } j && r.IsApproved
        ? JsonSerializer.Deserialize<RuleValues>(j)!
        : new(r.OrderNo, r.RuleName, r.DaysFrom, r.DaysTo, r.AmountFrom, r.AmountTo, r.ProductCode, r.Governorates, r.Collectors, r.PickCode, r.MaxPerCollector, r.IsActive);

    /// <summary>The rule as the approval screen shows it: the values to approve, and what changes for a rule in force.</summary>
    public async Task<WfeApprovalDetailDto> DescribeRuleAsync(long id, CancellationToken ct)
    {
        var r = await db.Set<ColAssignRule>().AsNoTracking().FirstOrDefaultAsync(x => x.RuleId == id, ct) ?? throw new NotFoundException($"Rule {id} was not found.");
        var v = ValuesOf(r);
        static string Range(object? from, object? to) => from is null && to is null ? "Any" : $"{from ?? "0"} to {to ?? "no limit"}";
        static string Amount(decimal? a) => a?.ToString("N2", CultureInfo.InvariantCulture) ?? "";
        var facts = new List<WfeApprovalFactDto>
        {
            new("Rule", $"{v.OrderNo} · {v.Name}"), new("Days late", Range(v.DaysFrom, v.DaysTo)),
            new("Overdue amount", v.AmountFrom is null && v.AmountTo is null ? "Any" : $"{(v.AmountFrom is null ? "0" : Amount(v.AmountFrom))} to {(v.AmountTo is null ? "no limit" : Amount(v.AmountTo))}"),
            new("Product", v.ProductCode ?? "Any"), new("Governorates", string.IsNullOrEmpty(v.Governorates) ? "Any" : v.Governorates),
            new("Collectors", v.Collectors.Replace(",", ", ", StringComparison.Ordinal)), new("Pick", v.PickCode == "ROTATE" ? "In turn" : "Fewest finances first"),
            new("At most per collector", v.MaxPerCollector?.ToString(CultureInfo.InvariantCulture) ?? "No limit"), new("Active", v.IsActive ? "Yes" : "No"),
        };
        var changes = new List<string>();
        if (!r.IsApproved) changes.Add("A new rule: it assigns finances once approved.");
        else
        {
            void C(string label, object? was, object? now) { if (!Equals(was, now)) changes.Add($"{label}: {was ?? "—"} → {now ?? "—"}"); }
            C("Order", r.OrderNo, v.OrderNo); C("Name", r.RuleName, v.Name); C("Days late from", r.DaysFrom, v.DaysFrom); C("Days late to", r.DaysTo, v.DaysTo);
            C("Overdue amount from", r.AmountFrom, v.AmountFrom); C("Overdue amount to", r.AmountTo, v.AmountTo); C("Product", r.ProductCode, v.ProductCode);
            C("Governorates", r.Governorates, v.Governorates); C("Collectors", r.Collectors, v.Collectors); C("Pick", r.PickCode, v.PickCode);
            C("At most per collector", r.MaxPerCollector, v.MaxPerCollector); C("Active", r.IsActive, v.IsActive);
        }
        return new(facts, changes, "Open the assignment rules", "collection-assignment-rules", null);
    }

    private static void Apply(ColAssignRule r, RuleValues v)
    {
        r.OrderNo = v.OrderNo; r.RuleName = v.Name; r.DaysFrom = v.DaysFrom; r.DaysTo = v.DaysTo; r.AmountFrom = v.AmountFrom; r.AmountTo = v.AmountTo;
        r.ProductCode = v.ProductCode; r.Governorates = v.Governorates; r.Collectors = v.Collectors; r.PickCode = v.PickCode; r.MaxPerCollector = v.MaxPerCollector;
        r.IsActive = v.IsActive;
    }

    public async Task<ColAssignRulesDto> RulesAsync(CancellationToken ct)
    {
        var list = await db.Set<ColAssignRule>().AsNoTracking().OrderBy(x => x.OrderNo).ThenBy(x => x.RuleId).ToListAsync(ct);
        var collectors = await collections.CollectorsAsync(ct);
        var names = collectors.ToDictionary(c => c.UserName, c => c.Name, StringComparer.OrdinalIgnoreCase);
        var counts = await db.Set<ColCollectionCase>().AsNoTracking().Where(x => x.CollectorUserName != null)
            .Join(db.Set<LndLoan>().Where(l => l.StatusCode == St.Active), c => c.LoanId, l => l.LoanId, (c, l) => c.CollectorUserName!)
            .GroupBy(x => x).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var products = await db.Set<AdmProduct>().AsNoTracking().Where(p => p.BusinessLineCode == "CONSUMER_FINANCE")
            .OrderBy(p => p.ProductNameEn).Select(p => new ColOptionDto(p.ProductCode, p.ProductNameEn)).ToListAsync(ct);
        var canEdit = await users.HasPermissionAsync(User, Permissions.Adm.SettingsEdit, ct);
        var rows = list.Select(r =>
        {
            var v = ValuesOf(r);
            var who = Split(v.Collectors);
            return new ColAssignRuleDto(r.RuleId, v.OrderNo, v.Name, v.DaysFrom, v.DaysTo, v.AmountFrom, v.AmountTo, v.ProductCode,
                products.FirstOrDefault(p => p.Code == v.ProductCode)?.Name, Split(v.Governorates), who, [.. who.Select(u => names.GetValueOrDefault(u, u))],
                v.PickCode, v.MaxPerCollector, v.IsActive, r.PendingBy, !r.IsApproved,
                canEdit && r.PendingBy is not null && !string.Equals(r.PendingBy, User, StringComparison.OrdinalIgnoreCase));
        }).OrderBy(r => r.OrderNo).ToList();
        return new ColAssignRulesDto(rows,
            [.. collectors.Select(c => new ColAssignCollectorDto(c.UserName, c.Name, counts.FirstOrDefault(x => string.Equals(x.Key, c.UserName, StringComparison.OrdinalIgnoreCase))?.N ?? 0))],
            products, Governorates, await settings.BoolAsync(ModuleSettingCatalog.Codes.ColAssignMoveOnChange, ct), canEdit);
    }

    /// <summary>A new rule, or a change of a rule: it waits for a second user's approval.</summary>
    public async Task<ColAssignRulesDto> SaveRuleAsync(ColAssignRuleSaveDto dto, CancellationToken ct)
    {
        var name = Blank(dto.Name) ?? throw new BusinessRuleException("Enter the rule's name.");
        if (dto.OrderNo < 1) throw new BusinessRuleException("The order must be 1 or more.");
        if (dto.DaysFrom < 0 || dto.DaysTo < 0 || dto.AmountFrom < 0 || dto.AmountTo < 0) throw new BusinessRuleException("Days and amounts cannot be negative.");
        if (dto.DaysFrom is { } df && dto.DaysTo is { } dt && dt < df) throw new BusinessRuleException("Days late to is before days late from.");
        if (dto.AmountFrom is { } af && dto.AmountTo is { } at && at < af) throw new BusinessRuleException("Overdue amount to is less than amount from.");
        if (dto.MaxPerCollector is < 1) throw new BusinessRuleException("The maximum must be 1 or more, or empty for no limit.");
        var known = (await collections.CollectorsAsync(ct)).Select(c => c.UserName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var who = (dto.Collectors ?? []).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (who.Count == 0) throw new BusinessRuleException("Choose at least one collector.");
        if (who.FirstOrDefault(x => !known.Contains(x)) is { } bad) throw new BusinessRuleException($"{bad} is not a collector.");
        var govs = (dto.Governorates ?? []).Where(g => Governorates.Any(x => x.Code == g)).Distinct().ToList();
        var pick = string.Equals((dto.PickCode ?? "").Trim(), "ROTATE", StringComparison.OrdinalIgnoreCase) ? "ROTATE" : "FEWEST";
        var product = Blank(dto.ProductCode)?.ToUpperInvariant();
        if (product is not null && !await db.Set<AdmProduct>().AnyAsync(p => p.ProductCode == product, ct)) throw new BusinessRuleException("Choose a product from the list.");
        var v = new RuleValues(dto.OrderNo, Cut(name, 100)!, dto.DaysFrom, dto.DaysTo, dto.AmountFrom, dto.AmountTo, product, govs.Count == 0 ? null : string.Join(",", govs),
            string.Join(",", who), pick, dto.MaxPerCollector, dto.IsActive);
        await using var tx = await db.BeginTransactionAsync(ct);
        ColAssignRule rule;
        if (dto.RuleId is { } id)
        {
            var r = await db.Set<ColAssignRule>().FirstOrDefaultAsync(x => x.RuleId == id, ct) ?? throw new NotFoundException($"Rule {id} was not found.");
            if (r.PendingBy is not null && await Approvals.OpenOfAsync(RuleApproval, r.RuleId, ct) is not null)
                throw new BusinessRuleException("A change of this rule is waiting for approval in the Inbox.");
            rule = r;
            if (r.IsApproved) r.PendingJson = JsonSerializer.Serialize(v);
            else Apply(r, v);
            r.PendingBy = User;
            r.PendingAt = clock.UtcNow;
        }
        else
        {
            var r = new ColAssignRule { IsApproved = false, PendingBy = User, PendingAt = clock.UtcNow };
            Apply(r, v);
            db.Set<ColAssignRule>().Add(r);
            rule = r;
        }
        await db.SaveChangesAsync(ct);
        // through the Inbox when Collection Settings ask for approval; otherwise in force at once (20 Dec 2026)
        if (await Approvals.IsNeededAsync(RuleApproval, ct))
            await Approvals.RequestAsync(new(RuleApproval, rule.RuleId, rule.RuleName, (rule.IsApproved ? "Change assignment rule " : "New assignment rule ") + rule.RuleName,
                null, null, dto.PickedApprover), ct);
        else await DecideRuleAsync(rule.RuleId, true, false, ct);
        await tx.CommitAsync(ct);
        return await RulesAsync(ct);
    }

    /// <summary>
    /// The approver approves or rejects a new rule or a change (the Inbox); with no approval asked for, the change is put in force at once
    /// (checkMaker false). The caller's transaction holds it.
    /// </summary>
    public async Task DecideRuleAsync(long id, bool approve, bool checkMaker, CancellationToken ct)
    {
        var r = await db.Set<ColAssignRule>().FirstOrDefaultAsync(x => x.RuleId == id, ct) ?? throw new NotFoundException($"Rule {id} was not found.");
        if (r.PendingBy is null) throw new BusinessRuleException("Nothing on this rule waits for approval.");
        if (checkMaker && string.Equals(r.PendingBy, User, StringComparison.OrdinalIgnoreCase)) throw new BusinessRuleException("You made this change; another user must approve or reject it.");
        if (approve)
        {
            if (r.IsApproved && r.PendingJson is { } j) Apply(r, JsonSerializer.Deserialize<RuleValues>(j)!);
            r.IsApproved = true;
            r.ApprovedBy = User;
            r.ApprovedAt = clock.UtcNow;
        }
        else if (!r.IsApproved)
        {
            db.Set<ColAssignRule>().Remove(r);
            await db.SaveChangesAsync(ct);
            return;
        }
        r.PendingJson = null;
        r.PendingBy = null;
        r.PendingAt = null;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The rules applied to the overdue finances (End of Day, or a supervisor's Assign automatically now): a finance assigned by hand is never changed;
    /// one not assigned gets the collector of the first approved active rule it matches; one assigned automatically moves to the rule's collectors
    /// only when Collection Settings say so. Returns (assigned, moved, left not assigned).
    /// </summary>
    public async Task<(int Assigned, int Moved, int Left)> AutoAssignAsync(DateOnly today, CancellationToken ct)
    {
        var all = await db.Set<ColAssignRule>().Where(x => x.IsApproved && x.IsActive).OrderBy(x => x.OrderNo).ThenBy(x => x.RuleId).ToListAsync(ct);
        var rows = (await collections.RowsAsync(today, ct)).Where(r => r.DueInDays is null).ToList();
        if (all.Count == 0 || rows.Count == 0) return (0, 0, rows.Count(r => r.Collector is null));
        var move = await settings.BoolAsync(ModuleSettingCatalog.Codes.ColAssignMoveOnChange, ct);
        var ids = rows.Select(r => r.LoanId).ToList();
        var facts = await (from l in db.Set<LndLoan>().AsNoTracking()
                           join p in db.Set<AdmProduct>().AsNoTracking() on l.ProductId equals p.ProductId
                           join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                           where ids.Contains(l.LoanId)
                           select new { l.LoanId, p.ProductCode, c.NationalId }).ToDictionaryAsync(x => x.LoanId, ct);
        var cases = await db.Set<ColCollectionCase>().Where(x => ids.Contains(x.LoanId)).ToDictionaryAsync(x => x.LoanId, ct);
        var load = (await db.Set<ColCollectionCase>().AsNoTracking().Where(x => x.CollectorUserName != null)
                .Join(db.Set<LndLoan>().Where(l => l.StatusCode == St.Active), c => c.LoanId, l => l.LoanId, (c, l) => c.CollectorUserName!).ToListAsync(ct))
            .GroupBy(x => x, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        int assigned = 0, moved = 0, left = 0;
        foreach (var row in rows.OrderByDescending(r => r.DaysLate))
        {
            cases.TryGetValue(row.LoanId, out var cs);
            var byHand = cs?.CollectorUserName is not null && cs.AssignedBy != Auto;
            if (byHand) continue;
            if (cs?.CollectorUserName is not null && !move) continue;
            facts.TryGetValue(row.LoanId, out var f);
            var gov = GovernorateOf(f?.NationalId);
            var rule = all.FirstOrDefault(r => (r.DaysFrom is null || row.DaysLate >= r.DaysFrom) && (r.DaysTo is null || row.DaysLate <= r.DaysTo)
                && (r.AmountFrom is null || row.OverdueAmount >= r.AmountFrom) && (r.AmountTo is null || row.OverdueAmount <= r.AmountTo)
                && (r.ProductCode is null || r.ProductCode == f?.ProductCode)
                && (r.Governorates is null || (gov is not null && Split(r.Governorates).Contains(gov))));
            var now = cs?.CollectorUserName;
            if (rule is null) { if (now is null) left++; continue; }
            var pool = Split(rule.Collectors);
            if (now is not null && pool.Contains(now, StringComparer.OrdinalIgnoreCase)) continue;
            var free = pool.Where(u => rule.MaxPerCollector is null || load.GetValueOrDefault(u) < rule.MaxPerCollector).ToList();
            if (free.Count == 0) { if (now is null) left++; continue; }
            string pick;
            if (rule.PickCode == "ROTATE")
            {
                var at = rule.LastPicked is null ? -1 : Array.FindIndex(pool, u => string.Equals(u, rule.LastPicked, StringComparison.OrdinalIgnoreCase));
                pick = Enumerable.Range(1, pool.Length).Select(k => pool[(at + k) % pool.Length]).First(u => free.Contains(u));
                rule.LastPicked = pick;
            }
            else pick = free.OrderBy(u => load.GetValueOrDefault(u)).ThenBy(u => u, StringComparer.OrdinalIgnoreCase).First();
            cs ??= await collections.CaseAsync(row.LoanId, ct);
            cases[row.LoanId] = cs;
            if (now is not null) { load[now] = load.GetValueOrDefault(now) - 1; moved++; } else assigned++;
            cs.CollectorUserName = pick;
            cs.AssignedBy = Auto;
            cs.AssignedAt = clock.UtcNow;
            load[pick] = load.GetValueOrDefault(pick) + 1;
        }
        await db.SaveChangesAsync(ct);
        return (assigned, moved, left);
    }

    public async Task<ColMessageDto> AutoAssignNowAsync(CancellationToken ct)
    {
        if (!await collections.CanAssignAsync(ct)) throw new BusinessRuleException("Only a Collections supervisor assigns finances.");
        var (a, m, l) = await AutoAssignAsync(await businessDay.TodayAsync(ct), ct);
        return new ColMessageDto(string.Create(CultureInfo.InvariantCulture,
            $"{a} finance(s) assigned by the rules{(m > 0 ? $", {m} moved to another collector" : "")}; {l} still not assigned (no rule matches, or the rule's collectors are full)."));
    }

    // ================================================================ B. field visits

    private async Task<List<ColVisitDto>> VisitRowsAsync(IQueryable<ColVisit> q, DateOnly today, CancellationToken ct)
    {
        var list = await q.AsNoTracking().OrderBy(x => x.VisitDate).ThenBy(x => x.VisitId).ToListAsync(ct);
        if (list.Count == 0) return [];
        var ids = list.Select(x => x.LoanId).Distinct().ToList();
        var info = await (from l in db.Set<LndLoan>().AsNoTracking()
                          join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                          where ids.Contains(l.LoanId)
                          select new { l.LoanId, l.LoanNumber, c.ClientName, c.MobileNumber }).ToDictionaryAsync(x => x.LoanId, ct);
        var rows = (await collections.RowsAsync(today, ct)).ToDictionary(r => r.LoanId);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        return [.. list.Select(v =>
        {
            var i = info.GetValueOrDefault(v.LoanId);
            rows.TryGetValue(v.LoanId, out var r);
            return new ColVisitDto(v.VisitId, v.LoanId, i?.LoanNumber ?? "", i?.ClientName ?? "", i?.MobileNumber, v.Address, v.VisitDate, v.CollectorUserName,
                names.GetValueOrDefault(v.CollectorUserName, v.CollectorUserName), names.GetValueOrDefault(v.CreatedBy, v.CreatedBy), v.Note, v.StatusCode,
                v.OutcomeCode, v.ResultNote, v.DoneAt, r?.DaysLate ?? 0, r?.OverdueAmount ?? 0);
        })];
    }

    /// <summary>My visits: a collector's own; a supervisor's every collector's. The planned ones and those done in the last 30 days.</summary>
    public async Task<IReadOnlyList<ColVisitDto>> MyVisitsAsync(CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        var since = today.AddDays(-30);
        var q = db.Set<ColVisit>().Where(x => x.StatusCode == "PLANNED" || x.VisitDate >= since);
        if (!await collections.CanAssignAsync(ct)) { var me = User; q = q.Where(x => x.CollectorUserName == me); }
        return await VisitRowsAsync(q, today, ct);
    }

    public async Task<IReadOnlyList<ColVisitDto>> VisitsOfAsync(long loanId, CancellationToken ct) =>
        await VisitRowsAsync(db.Set<ColVisit>().Where(x => x.LoanId == loanId), await businessDay.TodayAsync(ct), ct);

    public async Task<ColVisitDto> PlanVisitAsync(long loanId, ColVisitPlanDto dto, CancellationToken ct)
    {
        if (!await collections.CanAssignAsync(ct)) throw new BusinessRuleException("Only a Collections supervisor plans visits.");
        var today = await businessDay.TodayAsync(ct);
        if (dto.VisitDate is not { } day || day < today) throw new BusinessRuleException("Choose the visit date (today or later).");
        var address = Blank(dto.Address) ?? throw new BusinessRuleException("Enter the address of the visit.");
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (loan.StatusCode == St.Closed) throw new BusinessRuleException(ColCollectionsService.ClosedFinance(loan.LoanNumber));
        // the visit goes to the finance's own collector (Ahmed, 19 Dec 2026); to send someone else, the finance is reassigned first
        var collector = await db.Set<ColCollectionCase>().AsNoTracking().Where(x => x.LoanId == loanId).Select(x => x.CollectorUserName).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(collector)) throw new BusinessRuleException("Assign the finance to a collector first.");
        var v = new ColVisit { LoanId = loanId, ClientId = loan.ClientId, VisitDate = day, CollectorUserName = collector, Address = Cut(address, 300)!, Note = Cut(Blank(dto.Note), 500) };
        db.Set<ColVisit>().Add(v);
        await db.SaveChangesAsync(ct);
        return (await VisitRowsAsync(db.Set<ColVisit>().Where(x => x.VisitId == v.VisitId), today, ct))[0];
    }

    /// <summary>The visit's collector (or a supervisor) records the result: the visit is DONE and a Visit contact is logged.</summary>
    public async Task<ColVisitDto> RecordVisitAsync(long visitId, ColVisitResultDto dto, CancellationToken ct)
    {
        var v = await db.Set<ColVisit>().FirstOrDefaultAsync(x => x.VisitId == visitId, ct) ?? throw new NotFoundException($"Visit {visitId} was not found.");
        if (v.StatusCode != "PLANNED") throw new BusinessRuleException("This visit's result is already recorded.");
        if (!string.Equals(v.CollectorUserName, User, StringComparison.OrdinalIgnoreCase) && !await collections.CanAssignAsync(ct))
            throw new BusinessRuleException($"This visit is planned for {v.CollectorUserName}.");
        var today = await businessDay.TodayAsync(ct);
        if (v.VisitDate > today) throw new BusinessRuleException($"This visit is on {Day(v.VisitDate)}. Record its result on that day or later.");
        var outcome = (dto.OutcomeCode ?? "").Trim().ToUpperInvariant();
        await collections.LogVisitAsync(new ColContactSaveDto(v.LoanId, "VISIT", outcome, dto.Note, null, null, dto.PromiseAmount, dto.PromiseDate), ct);
        v.StatusCode = "DONE";
        v.OutcomeCode = outcome;
        v.ResultNote = Cut(Blank(dto.Note), 1000);
        v.DoneAt = clock.UtcNow;
        v.DoneBy = User;
        v.ContactId = await db.Set<ColCollectionContact>().AsNoTracking().Where(x => x.LoanId == v.LoanId && x.ChannelCode == "VISIT")
            .OrderByDescending(x => x.ContactId).Select(x => (long?)x.ContactId).FirstOrDefaultAsync(ct);
        await db.SaveChangesAsync(ct);
        return (await VisitRowsAsync(db.Set<ColVisit>().Where(x => x.VisitId == visitId), today, ct))[0];
    }

    // ================================================================ C. repossession

    public const string LossGl = "510106";
    public const string SurplusIncomeGl = "410806";
    internal static readonly string[] Live = ["PENDING", "APPROVED", "TAKEN"];

    /// <summary>What the finance owes on the day the goods were repossessed (the pay off of that day on the schedule as it is now).</summary>
    private static LndPrepayment.Quote OwedOn(LndLoan loan, List<LndInstallment> schedule, DateOnly day) =>
        LndPrepayment.Make(loan, schedule, LndPrepayment.Settle, null, day);

    public async Task<ColRepossessionViewDto> RepossessionAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var today = await businessDay.TodayAsync(ct);
        var r = await db.Set<ColRepossession>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.RepossessionId).FirstOrDefaultAsync(ct);
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var payoff = loan.StatusCode == St.Active ? OwedOn(loan, schedule, today) : null;
        var canAssign = await collections.CanAssignAsync(ct);
        var canWork = canAssign || await collections.CanWorkAsync(ct);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        var accounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                              join b in db.Set<TrsBank>().AsNoTracking() on a.BankId equals b.BankId
                              where a.IsActive && a.ErpAccountCode != null
                              orderby b.BankNameEn, a.AccountNo
                              select new ColBankAccountOptionDto(a.AccountId, b.BankNameEn + " · " + a.AccountNo + (a.PurposeEn == null ? "" : " " + a.PurposeEn), a.ErpAccountCode!))
            .ToListAsync(ct);
        ColRepossessionDto? dto = null;
        if (r is not null && r.StatusCode is not ("REJECTED" or "REVERSED"))
        {
            var rule = r.SurplusRule ?? await DefaultSurplusAsync(loan, today, ct);
            var owed = r.RepossessedOn is { } on && loan.StatusCode == St.Active ? OwedOn(loan, [.. schedule.Select(Copy)], on).TotalAmount : r.OwedAtRepossession;
            dto = new ColRepossessionDto(r.RepossessionId, r.StatusCode, r.Reason, r.OpenedDate, names.GetValueOrDefault(r.CreatedBy, r.CreatedBy),
                r.DecidedBy is null ? null : names.GetValueOrDefault(r.DecidedBy, r.DecidedBy), r.TakenDate, r.Storage, r.ConditionCode, r.EstimatedValue, owed,
                r.SaleDate, r.Buyer, r.SalePrice, accounts.FirstOrDefault(a => a.AccountId == r.AccountId)?.Label, r.SaleStatusCode, r.ResaleLoss, r.Surplus,
                await DefaultSurplusAsync(loan, today, ct), r.GlTranSetId, rule, r.SaleBy is null ? null : names.GetValueOrDefault(r.SaleBy, r.SaleBy),
                r.SaleStatusCode == "PENDING" && canAssign && !string.Equals(r.SaleBy, User, StringComparison.OrdinalIgnoreCase),
                r.ReversalStatusCode, r.ReversalKindCode, r.ReversalReason, r.ReversalRequestedBy is null ? null : names.GetValueOrDefault(r.ReversalRequestedBy, r.ReversalRequestedBy),
                // a reversal after approval (22 Dec 2026): a repossession not sold, or a sale posted
                canAssign && r.ReversalStatusCode != "PENDING" && ((r.StatusCode is "APPROVED" or "TAKEN" && r.SaleStatusCode != "PENDING")
                    || (r.StatusCode == "SOLD" && r.SaleStatusCode == "POSTED")));
        }
        var live = r is not null && Live.Contains(r.StatusCode);
        return new ColRepossessionViewDto(dto, loan.GoodsDescription ?? "—", loan.MerchantName ?? "—", payoff?.Problem is null ? payoff?.TotalAmount ?? 0 : 0,
            canAssign && loan.StatusCode == St.Active && !live,
            canAssign && r?.StatusCode == "PENDING" && !string.Equals(r.CreatedBy, User, StringComparison.OrdinalIgnoreCase),
            canWork && loan.StatusCode == St.Active, accounts, loan.GoodsPriceAmount, loan.DisbursementDate, today);
    }

    private static LndInstallment Copy(LndInstallment i) => new()
    {
        InstallmentId = i.InstallmentId, LoanId = i.LoanId, InstallmentNo = i.InstallmentNo, DueDate = i.DueDate, InterestDate = i.InterestDate,
        OpeningPrincipalAmount = i.OpeningPrincipalAmount, PrincipalDueAmount = i.PrincipalDueAmount, InterestDueAmount = i.InterestDueAmount,
        ChargesDueAmount = i.ChargesDueAmount, InsuranceDueAmount = i.InsuranceDueAmount, LateFeeDueAmount = i.LateFeeDueAmount,
        PrincipalPaidAmount = i.PrincipalPaidAmount, InterestPaidAmount = i.InterestPaidAmount, ChargesPaidAmount = i.ChargesPaidAmount,
        InsurancePaidAmount = i.InsurancePaidAmount, LateFeePaidAmount = i.LateFeePaidAmount, InterestAccruedAmount = i.InterestAccruedAmount,
        LateFeeDays = i.LateFeeDays, ClosingPrincipalAmount = i.ClosingPrincipalAmount, StatusCode = i.StatusCode, PaidDate = i.PaidDate,
    };

    /// <summary>The product's default for a sale above what is owed: its terms in force (CUSTOMER unless they say INCOME).</summary>
    private async Task<string> DefaultSurplusAsync(LndLoan loan, DateOnly day, CancellationToken ct)
    {
        var versions = await db.Set<LndProductVersion>().AsNoTracking().Where(x => x.ProductId == loan.ProductId).ToListAsync(ct);
        return LndProductTerms.InForce(versions, loan.ProductId, day)?.ResaleSurplusCode == "INCOME" ? "INCOME" : "CUSTOMER";
    }

    private async Task<(LndLoan Loan, ColRepossession R)> LiveAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var r = await db.Set<ColRepossession>().Where(x => x.LoanId == loanId).OrderByDescending(x => x.RepossessionId).FirstOrDefaultAsync(ct);
        if (r is null || !Live.Contains(r.StatusCode)) throw new BusinessRuleException("This finance has no repossession in progress.");
        return (loan, r);
    }

    public async Task<ColRepossessionViewDto> OpenRepossessionAsync(long loanId, ColRepossessionOpenDto dto, CancellationToken ct)
    {
        if (!await collections.CanAssignAsync(ct)) throw new BusinessRuleException("Only a Collections supervisor opens a repossession.");
        var reason = Blank(dto.Reason) ?? throw new BusinessRuleException("Enter the reason.");
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (loan.StatusCode != St.Active) throw new BusinessRuleException("Only an active finance's goods can be repossessed.");
        // hardship (22 Dec 2026): no repossession while the customer's case pauses Collections
        await services.GetRequiredService<LndHardshipService>().CheckCollectionAsync(loanId, ct);
        if (await db.Set<ColRepossession>().AnyAsync(x => x.LoanId == loanId && Live.Contains(x.StatusCode), ct))
            throw new BusinessRuleException("This finance already has a repossession in progress.");
        await using var tx = await db.BeginTransactionAsync(ct);
        var rp = new ColRepossession { LoanId = loanId, ClientId = loan.ClientId, Reason = Cut(reason, 500)!, OpenedDate = await businessDay.TodayAsync(ct) };
        db.Set<ColRepossession>().Add(rp);
        await db.SaveChangesAsync(ct);
        // through the Inbox when Collection Settings ask for approval; otherwise approved at once (20 Dec 2026)
        if (await Approvals.IsNeededAsync(RepossessionApproval, ct))
        {
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(RepossessionApproval, rp.RepossessionId, loan.LoanNumber, $"Repossess the goods of {loan.LoanNumber}", null, client,
                dto.PickedApprover), ct);
        }
        else await DecideRepossessionAsync(rp.RepossessionId, true, null, false, ct);
        await tx.CommitAsync(ct);
        return await RepossessionAsync(loanId, ct);
    }

    /// <summary>
    /// The approver approves (End of Day stops interest and late fees from today) or rejects the repossession (the Inbox); with no approval asked
    /// for it is approved at once (checkMaker false). The caller's transaction holds it.
    /// </summary>
    public async Task DecideRepossessionAsync(long repossessionId, bool approve, string? comment, bool checkMaker, CancellationToken ct)
    {
        var loanId = await db.Set<ColRepossession>().Where(x => x.RepossessionId == repossessionId).Select(x => x.LoanId).FirstOrDefaultAsync(ct);
        var (loan, r) = await LiveAsync(loanId, ct);
        if (r.RepossessionId != repossessionId || r.StatusCode != "PENDING") throw new BusinessRuleException("The repossession is already decided.");
        if (checkMaker && string.Equals(r.CreatedBy, User, StringComparison.OrdinalIgnoreCase)) throw new BusinessRuleException("You opened this repossession; another user must approve or reject it.");
        var today = await businessDay.TodayAsync(ct);
        r.StatusCode = approve ? "APPROVED" : "REJECTED";
        r.DecidedBy = User;
        r.DecidedAt = clock.UtcNow;
        r.DecisionComment = Cut(Blank(comment), 500);
        if (approve)
        {
            var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
            r.RepossessedOn = today;
            r.OwedAtRepossession = OwedOn(loan, [.. schedule.Select(Copy)], today).TotalAmount;
        }
        await db.SaveChangesAsync(ct);
    }

    private static string Day(DateOnly d) => d.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public async Task<ColRepossessionViewDto> GoodsTakenAsync(long loanId, ColRepossessionTakenDto dto, CancellationToken ct)
    {
        if (!await collections.CanWorkAsync(ct) && !await collections.CanAssignAsync(ct)) throw new BusinessRuleException("You are not a collector.");
        var (_, r) = await LiveAsync(loanId, ct);
        if (r.StatusCode != "APPROVED") throw new BusinessRuleException("The repossession is not approved yet.");
        var today = await businessDay.TodayAsync(ct);
        if (dto.TakenDate is not { } d) throw new BusinessRuleException("Enter the date the goods were taken back.");
        if (d > today) throw new BusinessRuleException($"The goods can't be taken back after today ({Day(today)}).");
        if (d < r.OpenedDate) throw new BusinessRuleException($"The goods can't be taken back before the repossession was opened ({Day(r.OpenedDate)}).");
        var condition = (dto.ConditionCode ?? "").Trim().ToUpperInvariant();
        if (condition is not ("GOOD" or "USED" or "DAMAGED")) throw new BusinessRuleException("Choose the condition.");
        if (dto.EstimatedValue is not > 0) throw new BusinessRuleException("Enter the estimated value.");
        r.TakenDate = d;
        r.Storage = Cut(Blank(dto.Storage) ?? throw new BusinessRuleException("Enter where the goods are stored."), 200);
        r.ConditionCode = condition;
        r.EstimatedValue = dto.EstimatedValue;
        r.StatusCode = "TAKEN";
        await db.SaveChangesAsync(ct);
        return await RepossessionAsync(loanId, ct);
    }

    /// <summary>The sale, saved for a second user's approval.</summary>
    public async Task<ColRepossessionViewDto> SaleAsync(long loanId, ColRepossessionSaleDto dto, CancellationToken ct)
    {
        if (!await collections.CanWorkAsync(ct) && !await collections.CanAssignAsync(ct)) throw new BusinessRuleException("You are not a collector.");
        var (_, r) = await LiveAsync(loanId, ct);
        if (r.StatusCode != "TAKEN") throw new BusinessRuleException("Record the goods taken back first.");
        if (r.SaleStatusCode == "PENDING") throw new BusinessRuleException("A sale already waits for approval.");
        var today = await businessDay.TodayAsync(ct);
        if (dto.SaleDate is not { } d) throw new BusinessRuleException("Enter the sale date.");
        if (d > today) throw new BusinessRuleException($"The sale date can't be after today ({Day(today)}).");
        if (d < (r.TakenDate ?? r.OpenedDate)) throw new BusinessRuleException($"The sale date can't be before the goods were taken back ({Day(r.TakenDate ?? r.OpenedDate)}).");
        if (dto.SalePrice is not > 0 || decimal.Round(dto.SalePrice.Value, 2) != dto.SalePrice) throw new BusinessRuleException("Enter the sale price (2 decimals at most).");
        if (dto.AccountId is not { } acc || !await db.Set<TrsBankAccount>().AnyAsync(x => x.AccountId == acc && x.IsActive && x.ErpAccountCode != null, ct))
            throw new BusinessRuleException("Choose the account the buyer paid into.");
        r.SaleDate = d;
        r.Buyer = Cut(Blank(dto.Buyer) ?? throw new BusinessRuleException("Enter the buyer."), 200);
        r.SalePrice = dto.SalePrice;
        r.AccountId = acc;
        r.SurplusRule = string.Equals((dto.SurplusRule ?? "").Trim(), "INCOME", StringComparison.OrdinalIgnoreCase) ? "INCOME" : "CUSTOMER";
        r.SaleStatusCode = "PENDING";
        r.SaleBy = User;
        await using var tx = await db.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        // through the Inbox when Collection Settings ask for approval; otherwise posted at once (20 Dec 2026)
        if (await Approvals.IsNeededAsync(SaleApproval, ct))
        {
            var loan = await db.Set<LndLoan>().AsNoTracking().FirstAsync(x => x.LoanId == loanId, ct);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(SaleApproval, r.RepossessionId, loan.LoanNumber, $"Sale of the repossessed goods of {loan.LoanNumber}", r.SalePrice, client,
                dto.PickedApprover), ct);
        }
        else await DecideSaleAsync(r.RepossessionId, true, false, ct);
        await tx.CommitAsync(ct);
        return await RepossessionAsync(loanId, ct);
    }

    /// <summary>
    /// Another user approves the sale: in one transaction the finance is settled in full with its pay off of the repossession day (the product's
    /// rule LND_RECEIPT, posted by Collection: CAP-COL, source COLLECTION), the money side being Dr our bank account (the price, up to what is owed)
    /// and Dr 510106 Finance Resale Losses (a shortfall); a surplus is Dr our bank / Cr 230104 for the customer or Cr 410806 our income. The bank
    /// account's balance goes up, the finance closes. Rejecting clears the sale to enter it again.
    /// </summary>
    public async Task DecideSaleAsync(long repossessionId, bool approve, bool checkMaker, CancellationToken ct)
    {
        var loanId = await db.Set<ColRepossession>().Where(x => x.RepossessionId == repossessionId).Select(x => x.LoanId).FirstOrDefaultAsync(ct);
        var (loan, r) = await LiveAsync(loanId, ct);
        if (r.RepossessionId != repossessionId || r.SaleStatusCode != "PENDING") throw new BusinessRuleException("No sale waits for approval.");
        if (checkMaker && string.Equals(r.SaleBy, User, StringComparison.OrdinalIgnoreCase)) throw new BusinessRuleException("You entered this sale; another user must approve or reject it.");
        if (!approve)
        {
            r.SaleStatusCode = null; r.SaleDate = null; r.Buyer = null; r.SalePrice = null; r.AccountId = null; r.SurplusRule = null; r.SaleBy = null;
            await db.SaveChangesAsync(ct);
            return;
        }
        if (loan.StatusCode != St.Active) throw new BusinessRuleException("The finance is no longer active.");
        var day = r.RepossessedOn ?? r.OpenedDate;
        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var q = OwedOn(loan, schedule, day);
        if (q.Problem is not null) throw new BusinessRuleException(q.Problem);
        var owed = q.TotalAmount;
        var price = r.SalePrice!.Value;
        var loss = Math.Max(0, owed - price);
        var surplus = Math.Max(0, price - owed);
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleAsync(x => x.AccountId == r.AccountId, ct);
        var bankGl = account.ErpAccountCode!.Trim();
        var postDate = await businessDay.PostingDateAsync(ct);

        // the bills as they were, so the sale can be reversed (22 Dec 2026)
        var before = schedule.Select(LndPaymentUndo.Of).ToList();
        var loanBefore = new LndPaymentUndo.LoanFields(loan.RescheduledOn, loan.InstallmentCount, loan.MaturityDate, loan.InstallmentAmount,
            loan.TotalInterestAmount, loan.RepaymentFrequencyCode, loan.InterestMethodCode, loan.HolidayRuleCode, loan.StatusCode);
        var lines = LndReceiptService.Settle(loan, schedule, q, day);
        var paid = LndReceiptService.Parts.ToDictionary(p => p, p => lines.Where(l => l.PartCode == p).Sum(l => l.Amount));
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        var rule = await rules.PlanByCodeAsync(product.ProductCode, LndReceiptService.RuleCode, postDate, ct)
            ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndReceiptService.RuleCode}.");
        var money = new List<(string, decimal)> { (bankGl, Math.Min(price, owed)) };
        if (loss > 0) money.Add((LossGl, loss));
        var gl = LndReceiptService.Lines(rule, paid, money, 0, 0, null, q.FeeAmount).ToList();
        if (surplus > 0)
        {
            var j = gl[0].JournalNo;
            gl.Add(new ProductEventPostingLine(j, bankGl, surplus, 0, "Resale surplus"));
            gl.Add(new ProductEventPostingLine(j, r.SurplusRule == "INCOME" ? SurplusIncomeGl : ColCustomerAccountBook.ReceiptsGlAccount, 0, surplus, "Resale surplus"));
        }
        var doc = new ProductActionDocument("COL_REPOSSESSION", r.RepossessionId.ToString(CultureInfo.InvariantCulture), $"RPS-{loan.LoanNumber}", postDate,
            loan.CurrencyCode, $"Finance {loan.LoanNumber}: repossessed goods sold to {r.Buyer} for {price:#,0.00}, owed {owed:#,0.00}");
        string ts;
        try
        {
            ts = await posting.PostLinesAsync(rule, gl, ColCustomerAccountBook.TranSetCode, "Repossessed goods sale", "3100", product.BusinessLineCode, doc, ct,
                ColCustomerAccountBook.Source);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was saved: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        await TrsAccountBook.MoveAsync(db, account.AccountId, postDate, price, "COL_REPOSSESSION", $"RPS-{loan.LoanNumber}", $"Repossessed goods of {loan.LoanNumber} sold", ts, ct);
        if (surplus > 0 && r.SurplusRule != "INCOME")
            await ColCustomerAccountBook.MoveAsync(db, loan.ClientId, postDate, surplus, "COL_REPOSSESSION", null, $"RPS-{loan.LoanNumber}",
                $"Surplus of the sale of the repossessed goods of {loan.LoanNumber}", ts, ct);
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "SETTLEMENT", EventDate = postDate, EventAmount = owed, GlTranSetId = ts, SourceDocumentType = "COL_REPOSSESSION",
            SourceDocumentId = r.RepossessionId, ReversalData = JsonSerializer.Serialize(new LndPaymentUndo("SALE", [], [], [], before, loanBefore)),
            Notes = $"Repossessed goods sold for {price:#,0.00} to {r.Buyer}; owed {owed:#,0.00}" + (loss > 0 ? $", resale loss {loss:#,0.00}." : surplus > 0 ? $", surplus {surplus:#,0.00}." : "."),
        });
        r.StatusCode = "SOLD";
        r.SaleStatusCode = "POSTED";
        r.SaleApprovedBy = User;
        r.SaleApprovedAt = clock.UtcNow;
        r.OwedAtRepossession = owed;
        r.ResaleLoss = loss;
        r.Surplus = surplus;
        r.GlTranSetId = ts;
        await db.SaveChangesAsync(ct);
        await loans.ChangeStatusAsync(loan.LoanId, St.Closed, $"Settled by the sale of the repossessed goods ({ts}).", null, ct);
    }

    // ================================================================ D. collector performance

    public async Task<ColPerformanceDto> PerformanceAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        var t = to ?? today;
        var f = from ?? new DateOnly(t.Year, t.Month, 1);
        if (f > t) (f, t) = (t, f);
        var start = f.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = t.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var collectors = await collections.CollectorsAsync(ct);
        var rows = await collections.RowsAsync(today, ct);
        // a contact (and its promise) logged from a visit result counts for the visit's collector, whoever recorded it (Ahmed, 19 Dec 2026)
        var byVisit = await (from v in db.Set<ColVisit>().AsNoTracking()
                             join k in db.Set<ColCollectionContact>().AsNoTracking() on v.ContactId equals k.ContactId
                             select new { k.ContactId, k.PromiseId, v.CollectorUserName }).ToListAsync(ct);
        var contactBy = byVisit.ToDictionary(x => x.ContactId, x => x.CollectorUserName);
        var promiseBy = byVisit.Where(x => x.PromiseId != null).ToDictionary(x => x.PromiseId!.Value, x => x.CollectorUserName);
        var contacts = (await db.Set<ColCollectionContact>().AsNoTracking().Where(x => x.ContactAt >= start && x.ContactAt < end)
                .Select(x => new { x.ContactId, x.CreatedBy }).ToListAsync(ct))
            .GroupBy(x => contactBy.GetValueOrDefault(x.ContactId, x.CreatedBy)).Select(g => new { g.Key, N = g.Count() }).ToList();
        var visits = await db.Set<ColVisit>().AsNoTracking().Where(x => x.StatusCode == "DONE" && x.VisitDate >= f && x.VisitDate <= t)
            .GroupBy(x => x.CollectorUserName).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var made = (await db.Set<ColPromiseToPay>().AsNoTracking().Where(x => x.MadeDate >= f && x.MadeDate <= t)
                .Select(x => new { x.PromiseId, x.CreatedBy }).ToListAsync(ct))
            .GroupBy(x => promiseBy.GetValueOrDefault(x.PromiseId, x.CreatedBy)).Select(g => new { g.Key, N = g.Count() }).ToList();
        var closed = (await db.Set<ColPromiseToPay>().AsNoTracking().Where(x => x.ClosedDate >= f && x.ClosedDate <= t && (x.StatusCode == "KEPT" || x.StatusCode == "BROKEN"))
                .Select(x => new { x.PromiseId, x.CreatedBy, x.StatusCode }).ToListAsync(ct))
            .GroupBy(x => new { CreatedBy = promiseBy.GetValueOrDefault(x.PromiseId, x.CreatedBy), x.StatusCode })
            .Select(g => new { g.Key.CreatedBy, g.Key.StatusCode, N = g.Count() }).ToList();
        var stl = await db.Set<ColSettlement>().AsNoTracking().Where(x => x.ProposedDate >= f && x.ProposedDate <= t)
            .GroupBy(x => x.CreatedBy).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var legal = await db.Set<ColLegalCase>().AsNoTracking().Where(x => x.SentDate >= f && x.SentDate <= t)
            .GroupBy(x => x.SentBy).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var collected = await (from e in db.Set<LndLoanEvent>().AsNoTracking()
                               join c in db.Set<ColCollectionCase>().AsNoTracking() on e.LoanId equals c.LoanId
                               where c.CollectorUserName != null && ColCollectionsService.PaymentEvents.Contains(e.EventCode) && e.EventDate >= f && e.EventDate <= t
                               group e by c.CollectorUserName into g
                               select new { Key = g.Key!, Amount = g.Sum(x => x.EventAmount) }).ToListAsync(ct);
        int N<TK>(IEnumerable<TK> list, Func<TK, string?> key, Func<TK, int> n, string user) =>
            list.Where(x => string.Equals(key(x), user, StringComparison.OrdinalIgnoreCase)).Sum(n);
        var result = collectors.Select(c =>
        {
            var mine = rows.Where(r => string.Equals(r.Collector, c.UserName, StringComparison.OrdinalIgnoreCase)).ToList();
            return new ColPerformanceRowDto(c.UserName, c.Name, mine.Count, mine.Where(r => r.DueInDays is null).Sum(r => r.OverdueAmount),
                N(contacts, x => x.Key, x => x.N, c.UserName), N(visits, x => x.Key, x => x.N, c.UserName), N(made, x => x.Key, x => x.N, c.UserName),
                N(closed.Where(x => x.StatusCode == "KEPT"), x => x.CreatedBy, x => x.N, c.UserName),
                N(closed.Where(x => x.StatusCode == "BROKEN"), x => x.CreatedBy, x => x.N, c.UserName),
                collected.Where(x => string.Equals(x.Key, c.UserName, StringComparison.OrdinalIgnoreCase)).Sum(x => x.Amount),
                N(stl, x => x.Key, x => x.N, c.UserName), N(legal, x => x.Key, x => x.N, c.UserName));
        }).ToList();
        return new ColPerformanceDto(f, t, result);
    }
}
