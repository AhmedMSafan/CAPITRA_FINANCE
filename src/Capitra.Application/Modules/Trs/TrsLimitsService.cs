using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

public sealed record TrsOptionDto(string Value, string Label);

public sealed record TrsSublimitNodeDto(
    long SublimitId, long TrancheId, string SublimitName, decimal LimitAmount, string PoolTypeCode, string StatusCode, string? Notes,
    IReadOnlyList<string> BusinessLines, decimal Outstanding, decimal Reserved, decimal Available);

public sealed record TrsTrancheNodeDto(
    long TrancheId, long FacilityId, string TrancheName, decimal TrancheAmount, string StatusCode, DateOnly? ReleasedDate, DateOnly? MaturityDate,
    string? Notes, decimal Outstanding, decimal Reserved, decimal Available, IReadOnlyList<TrsSublimitNodeDto> Sublimits, long? AccountId = null,
    string? GlTranSetId = null);

public sealed record TrsFacilityNodeDto(
    long FacilityId, long BankId, string FacilityRef, string FacilityTypeCode, string CurrencyCode, decimal ApprovedLimit, string InterestRateType,
    string? BaseRateCode, decimal? MarginBps, decimal? AllInRatePct, DateOnly StartDate, DateOnly MaturityDate, string FacilityStatus, bool IsRevolving,
    decimal Outstanding, decimal Reserved, decimal Available, decimal NotReleased, IReadOnlyList<TrsTrancheNodeDto> Tranches,
    bool IsBankRateUsed, long? RateIndexId, decimal? MarginPct, string? RateText = null, decimal? LimitFeePct = null, string? LimitFeeBaseCode = null,
    long? PaymentAccountId = null, IReadOnlyList<TrsLineRuleFormDto>? LineRules = null, bool IsLocked = false);

/// <summary>A business line's share of a limit (Ahmed, 19 Dec 2026): a percent of the approved limit, and what happens when a payment goes above it.</summary>
public sealed record TrsLineRuleFormDto(string BusinessLineCode, decimal Pct, string BreachActionCode);

/// <summary>
/// A business line on a limit: its rule (percent and amount of the approved limit, Block or Needs approval, Active or To verify), what it has used
/// and what it can still use: the smaller of its share left and what is left in the released tranches.
/// </summary>
public sealed record TrsLimitLineDto(string BusinessLineCode, string BusinessLineName, decimal RulePct, decimal RuleAmount, string BreachActionCode,
    string StatusCode, decimal Used, decimal Available);

/// <summary>One of the bank's current accounts a limit can pay from: active, with its currency.</summary>
public sealed record TrsLimitAccountOptionDto(long AccountId, long BankId, string AccountNo, string CurrencyCode, string? Name);

/// <summary>The highest exposure under a concentration rule right now; Level is OK, WARN or BREACH.</summary>
public sealed record TrsRuleUsageDto(string SubjectName, decimal Exposure, decimal? Pct, string Level);

public sealed record TrsBankRuleDto(
    long RuleId, long BankId, long? FacilityId, string? FacilityRef, string RuleTypeCode, string SubjectTypeCode, long? SubjectClientId,
    string? SubjectValue, string SubjectLabel, decimal? LimitPct, decimal? LimitAmount, decimal? WarningPct, int? MaxTenorDays, string BasisCode,
    string BreachActionCode, string StatusCode, string ChangedBy, DateTime ChangedAt, string? VerifiedBy, DateTime? VerifiedAt, string? Notes,
    bool CanVerify, string? VerifyBlockedReason, TrsRuleUsageDto? Highest);

public sealed record TrsBankNodeDto(
    long BankId, string BankCode, string BankName, decimal ApprovedLimit, decimal Outstanding, decimal Reserved, decimal Available,
    IReadOnlyList<TrsFacilityNodeDto> Facilities, IReadOnlyList<TrsBankRuleDto> Rules);

public sealed record TrsLimitsDto(IReadOnlyList<TrsBankNodeDto> Banks);

public sealed record TrsSubjectOptionsDto(
    IReadOnlyList<TrsClientOptionDto> Clients, IReadOnlyList<string> Groups, IReadOnlyList<TrsOptionDto> Products, IReadOnlyList<TrsOptionDto> Segments);

public sealed record TrsClientOptionDto(long ClientId, string ClientNumber, string ClientName);

public sealed record TrsLimitsOptionsDto(
    IReadOnlyList<TrsOptionDto> BusinessLines, IReadOnlyList<TrsOptionDto> FacilityTypes, IReadOnlyList<TrsOptionDto> RuleTypes,
    IReadOnlyList<TrsOptionDto> SubjectTypes, IReadOnlyList<TrsOptionDto> Bases, IReadOnlyList<TrsOptionDto> BreachActions,
    TrsSubjectOptionsDto Subjects, IReadOnlyList<TrsLimitAccountOptionDto>? Accounts = null);

public sealed record TrsFacilityFormDto(
    long BankId, string FacilityRef, string FacilityTypeCode, string CurrencyCode, decimal ApprovedLimit, string InterestRateType,
    string? BaseRateCode, decimal? MarginBps, decimal? AllInRatePct, DateOnly StartDate, DateOnly MaturityDate, bool IsRevolving, string FacilityStatus,
    bool IsBankRateUsed = true, long? RateIndexId = null, decimal? MarginPct = null, decimal? LimitFeePct = null, string? LimitFeeBaseCode = null,
    long? PaymentAccountId = null, IReadOnlyList<TrsLineRuleFormDto>? LineRules = null, string? PickedApprover = null);

/// <summary>A tranche is saved as Requested (DRAFT); it becomes Active only through Activate on the Banks page (Ahmed, 10 Dec 2026).</summary>
public sealed record TrsTrancheFormDto(string TrancheName, decimal TrancheAmount, string StatusCode, DateOnly? ReleasedDate, DateOnly? MaturityDate,
    string? Notes, long? AccountId = null);

public sealed record TrsSublimitFormDto(string SublimitName, decimal LimitAmount, string PoolTypeCode, string StatusCode, IReadOnlyList<string>? BusinessLines,
    string? Notes);

public sealed record TrsBankRuleFormDto(
    long BankId, long? FacilityId, string RuleTypeCode, string SubjectTypeCode, long? SubjectClientId, string? SubjectValue, decimal? LimitPct,
    decimal? LimitAmount, decimal? WarningPct, int? MaxTenorDays, string BasisCode, string BreachActionCode, string? Notes, string? PickedApprover = null);

public sealed record TrsNotesDto(string? Notes);

/// <summary>
/// Treasury Bank Limits (agreed with Ahmed, 5 Nov 2026): each bank's facilities as a tree of facility, tranches (what the bank released)
/// and sublimits (which business lines a slice may fund), with live usage from TRS_SUBLIMIT_MOVEMENTS, and the bank's rules (concentration,
/// exclusions, tenor). What can be drawn at any node is the smallest of what is free at that node and at every node above it. A bank
/// rule is checked only once a second user has verified it.
/// </summary>
/// <summary>One movement on a sublimit: what changed its outstanding or reserved amount, and for which finance or disbursement.</summary>
public sealed record TrsSublimitMovementDto(long MovementId, DateOnly MovementDate, string MovementTypeCode, decimal OutstandingChange, decimal ReservedChange,
    string? Reference, long? LoanId, string? Notes, string? CreatedBy);

public sealed class TrsLimitsService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, Capitra.Application.Modules.Wfe.WfeApprovals approvals)
{
    // the approvals of Treasury go through the generic Approval workflow to the Inbox (Ahmed, 19 Dec 2026)
    public const string LimitApproval = "TRS_LIMIT";
    public const string RuleApproval = "TRS_BANK_RULE";

    /// <summary>The bank rules waiting for approval: rule id → who has the approval.</summary>
    private Dictionary<long, string> ruleWith = [];

    private async Task LoadSettingsAsync(CancellationToken cancellationToken) =>
        ruleWith = await approvals.OpenOfTypeAsync(RuleApproval, cancellationToken);

    /// <summary>
    /// The business lines a bank line can fund, read from Admin (Ahmed, 16 Dec 2026: no list of its own): the active lines with an active
    /// financing product (not a core service's own line, not a service such as screening).
    /// </summary>
    public async Task<List<TrsOptionDto>> BusinessLinesAsync(CancellationToken cancellationToken)
    {
        var funded = db.Set<AdmProduct>().Where(p => p.IsActive && !p.IsCoreModule && p.ProductTypeCode != "SERVICE").Select(p => p.BusinessLineCode);
        return await db.Set<AdmLkpBusinessLine>().AsNoTracking().Where(x => x.IsActive && funded.Contains(x.Code)).OrderBy(x => x.DisplayOrder)
            .Select(x => new TrsOptionDto(x.Code, x.NameEn)).ToListAsync(cancellationToken);
    }

    /// <summary>A business line's name from its code: CONSUMER_FINANCE is "Consumer Finance".</summary>
    public static string LineLabel(string? code) => string.IsNullOrWhiteSpace(code) ? ""
        : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(code.Replace('_', ' ').ToLowerInvariant());

    public static readonly IReadOnlyList<TrsOptionDto> FacilityTypes =
    [
        new("RCF", "Revolving credit"), new("TERM_LOAN", "Term loan"), new("OVERDRAFT", "Overdraft"), new("WORKING_CAPITAL", "Working capital"),
        new("REVOLVING", "Revolving"), new("MIXED", "Mixed"),
    ];

    public static readonly IReadOnlyList<TrsOptionDto> RuleTypes =
        [new("CONCENTRATION", "Concentration"), new("EXCLUDE", "Exclude"), new("MAX_TENOR", "Maximum tenor")];

    public static readonly IReadOnlyList<TrsOptionDto> SubjectTypes =
    [
        new("DEBTOR", "Debtor"), new("SELLER", "Seller"), new("DEBTOR_GROUP", "Debtor group"), new("BUSINESS_LINE", "Business line"),
        new("PRODUCT", "Product"), new("CLIENT_SEGMENT", "Client segment"), new("INVOICE", "Invoice"),
    ];

    public static readonly IReadOnlyList<TrsOptionDto> DefaultSegments =
        [new("SME", "SME"), new("CORPORATE", "Corporate"), new("LARGE_CORPORATE", "Large corporate")];

    public static readonly IReadOnlyList<TrsOptionDto> Bases = [new("FUNDED_POOL", "Funded pool"), new("FACILITY_LIMIT", "Facility limit")];

    // two choices (Ahmed, 19 Dec 2026): refuse the payment, or let it go above the rule once another user approves it with the approval document
    public static readonly IReadOnlyList<TrsOptionDto> BreachActions = [new("BLOCK", "Not allowed"), new("OVERRIDE", "Allowed with approval")];

    private static readonly string[] SublimitStatuses = ["ACTIVE", "SUSPENDED", "CLOSED"];
    private static readonly string[] PoolTypes = ["DEDICATED", "SHARED"];
    private static readonly string[] FacilityStatuses = ["TERM_SHEET", "ACTIVE", "SUSPENDED", "UNDER_RENEWAL", "EXPIRED", "CLOSED"];
    private static readonly string[] RateTypes = ["FIXED", "FLOATING"];

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private bool SameUser(string? by) => by is not null && string.Equals(by, User, StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- read

    public async Task<TrsLimitsOptionsDto> OptionsAsync(CancellationToken cancellationToken)
    {
        var clients = await db.Set<CrmClient>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.ClientName)
            .Select(x => new TrsClientOptionDto(x.ClientId, x.ClientNumber, x.ClientName)).ToListAsync(cancellationToken);
        var groups = await db.Set<CrmClient>().AsNoTracking().Where(x => x.GroupName != null && x.GroupName != "").Select(x => x.GroupName!)
            .Distinct().OrderBy(x => x).ToListAsync(cancellationToken);
        var products = await db.Set<AdmProduct>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.ProductNameEn)
            .Select(x => new TrsOptionDto(x.ProductCode, x.ProductNameEn)).ToListAsync(cancellationToken);
        var segments = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientSegment != null && x.ClientSegment != "").Select(x => x.ClientSegment!)
            .Distinct().ToListAsync(cancellationToken);
        var segmentOptions = DefaultSegments.Concat(segments.Where(x => DefaultSegments.All(d => d.Value != x)).Order()
            .Select(x => new TrsOptionDto(x, TrsFundingProfiles.Segment(x)))).ToList();
        var accounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                              where a.IsActive
                              orderby a.AccountNo
                              select new { a.AccountId, a.BankId, a.AccountNo, a.CurrencyCode, a.PurposeEn }).ToListAsync(cancellationToken);
        return new TrsLimitsOptionsDto(await BusinessLinesAsync(cancellationToken), FacilityTypes, RuleTypes, SubjectTypes, Bases, BreachActions,
            new TrsSubjectOptionsDto(clients, groups, products, segmentOptions),
            [.. accounts.Select(a => new TrsLimitAccountOptionDto(a.AccountId, a.BankId, a.AccountNo, a.CurrencyCode, a.PurposeEn))]);
    }

    /// <summary>A sublimit's movements, newest first (Ahmed, 10 Dec 2026): drawdowns, reservations, releases and repayments.</summary>
    public async Task<IReadOnlyList<TrsSublimitMovementDto>> MovementsAsync(long sublimitId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.SublimitId == sublimitId)
            .OrderByDescending(x => x.MovementDate).ThenByDescending(x => x.MovementId).Take(200).ToListAsync(cancellationToken);
        var loanIds = rows.Where(x => x.LoanId != null).Select(x => x.LoanId!.Value).Distinct().ToList();
        var disbIds = rows.Where(x => x.DisbursementId != null).Select(x => x.DisbursementId!.Value).Distinct().ToList();
        var loans = await db.Set<Domain.Modules.Lnd.LndLoan>().AsNoTracking().Where(x => loanIds.Contains(x.LoanId))
            .ToDictionaryAsync(x => x.LoanId, x => x.LoanNumber, cancellationToken);
        var disbs = await db.Set<Domain.Modules.Fct.FctDisbursement>().AsNoTracking().Where(x => disbIds.Contains(x.DisbursementId))
            .ToDictionaryAsync(x => x.DisbursementId, x => x.DisbursementNumber, cancellationToken);
        return rows.Select(x => new TrsSublimitMovementDto(x.MovementId, x.MovementDate, x.MovementTypeCode, x.OutstandingChange, x.ReservedChange,
            x.LoanId is { } l ? loans.GetValueOrDefault(l) : x.DisbursementId is { } d ? disbs.GetValueOrDefault(d) : null, x.LoanId, x.Notes, x.CreatedBy)).ToList();
    }

    public async Task<TrsLimitsDto> GetAsync(CancellationToken cancellationToken)
    {
        await LoadSettingsAsync(cancellationToken);
        // the banks we work with (25 Dec 2026), and any bank that still has an open facility
        var open = db.Set<TrsCreditFacility>().Where(f => f.FacilityStatus != "CLOSED").Select(f => f.BankId);
        var banks = await db.Set<TrsBank>().AsNoTracking().Where(x => x.IsWorkingWith || open.Contains(x.BankId)).OrderBy(x => x.BankNameEn).ToListAsync(cancellationToken);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityStatus != "CLOSED")
            .OrderBy(x => x.FacilityRef).ToListAsync(cancellationToken);
        var tranches = await db.Set<TrsFacilityTranche>().AsNoTracking().OrderBy(x => x.TrancheName).ToListAsync(cancellationToken);
        var sublimits = await db.Set<TrsFacilitySublimit>().AsNoTracking().OrderBy(x => x.SublimitName).ToListAsync(cancellationToken);
        var scopes = (await db.Set<TrsSublimitScope>().AsNoTracking().ToListAsync(cancellationToken)).ToLookup(x => x.SublimitId, x => x.ScopeValue);
        var usage = await db.Set<TrsSublimitMovement>().AsNoTracking().GroupBy(x => x.SublimitId)
            .Select(g => new { SublimitId = g.Key, Out = g.Sum(x => x.OutstandingChange), Res = g.Sum(x => x.ReservedChange) })
            .ToDictionaryAsync(x => x.SublimitId, x => (x.Out, x.Res), cancellationToken);
        var rules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.StatusCode != "INACTIVE").OrderBy(x => x.RuleId).ToListAsync(cancellationToken);

        // each facility's rate in words: the bank's default or its own (agreed with Ahmed, 10 Dec 2026)
        var indexes = (await TrsBanksService.LoadRateIndexesAsync(db, DateOnly.FromDateTime(clock.UtcNow), cancellationToken)).ToDictionary(x => x.RateIndexId);
        var bankRates = banks.ToDictionary(b => b.BankId, b => TrsBanksService.RateText(b.RateTypeCode, b.RateIndexId, b.MarginPct, b.FixedRatePct, indexes).Text);
        var used = await LimitUsedAsync(cancellationToken);
        var facilityNodes = facilities.Select(f => FacilityNode(f, tranches, sublimits, scopes, usage) with
        {
            PaymentAccountId = f.PaymentAccountId,
            LineRules = LineRulesOf(rules, f.FacilityId),
            IsLocked = used.ContainsKey(f.FacilityId),
            RateText = f.IsBankRateUsed
                ? $"Bank default: {bankRates.GetValueOrDefault(f.BankId)}"
                : TrsBanksService.RateText(f.InterestRateType, f.RateIndexId, f.MarginPct, f.AllInRatePct, indexes, f.BaseRateCode).Text,
        }).ToList();
        var ruleDtos = await RulesAsync(rules, facilities, sublimits, cancellationToken);

        var result = banks.Select(b =>
        {
            var fs = facilityNodes.Where(x => x.BankId == b.BankId).ToList();
            return new TrsBankNodeDto(b.BankId, b.BankCode, b.BankNameEn, fs.Sum(x => x.ApprovedLimit), fs.Sum(x => x.Outstanding), fs.Sum(x => x.Reserved),
                fs.Sum(x => x.Available), fs, [.. ruleDtos.Where(x => x.BankId == b.BankId)]);
        }).Where(x => x.Facilities.Count > 0 || x.Rules.Count > 0).ToList();
        return new TrsLimitsDto(result);
    }

    /// <summary>The Rules tab of the Banks page (Ahmed, 11 Dec 2026): every rule of one bank, the inactive ones last.</summary>
    public async Task<IReadOnlyList<TrsBankRuleDto>> BankRulesAsync(long bankId, CancellationToken cancellationToken)
    {
        await LoadSettingsAsync(cancellationToken);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.BankId == bankId).ToListAsync(cancellationToken);
        var facilityIds = facilities.Select(x => x.FacilityId).ToList();
        var sublimits = await db.Set<TrsFacilitySublimit>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId)).ToListAsync(cancellationToken);
        var rules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.BankId == bankId).ToListAsync(cancellationToken);
        rules = [.. rules.OrderBy(x => x.StatusCode == "INACTIVE").ThenBy(x => x.StatusCode != "PENDING").ThenBy(x => x.RuleId)];
        return await RulesAsync(rules, facilities, sublimits, cancellationToken);
    }

    internal static TrsFacilityNodeDto FacilityNode(TrsCreditFacility f, List<TrsFacilityTranche> tranches, List<TrsFacilitySublimit> sublimits,
        ILookup<long, string> scopes, Dictionary<long, (decimal Out, decimal Res)> usage)
    {
        var fSubs = sublimits.Where(x => x.FacilityId == f.FacilityId).ToList();
        decimal Out(IEnumerable<TrsFacilitySublimit> xs) => xs.Sum(x => usage.GetValueOrDefault(x.SublimitId).Out);
        decimal Res(IEnumerable<TrsFacilitySublimit> xs) => xs.Sum(x => usage.GetValueOrDefault(x.SublimitId).Res);

        var fOut = Out(fSubs);
        var fRes = Res(fSubs);
        var fAvail = f.FacilityStatus == "ACTIVE" ? Math.Max(0, f.ApprovedLimit - fOut - fRes) : 0;

        var tNodes = tranches.Where(x => x.FacilityId == f.FacilityId).Select(t =>
        {
            var tSubs = fSubs.Where(x => x.TrancheId == t.TrancheId).ToList();
            var tOut = Out(tSubs);
            var tRes = Res(tSubs);
            var tAvail = t.StatusCode == "ACTIVE" ? Math.Min(Math.Max(0, t.TrancheAmount - tOut - tRes), fAvail) : 0;
            var sNodes = tSubs.Select(s =>
            {
                var (sOut, sRes) = usage.GetValueOrDefault(s.SublimitId);
                var sAvail = s.StatusCode == "ACTIVE" ? Math.Min(Math.Max(0, s.LimitAmount - sOut - sRes), tAvail) : 0;
                return new TrsSublimitNodeDto(s.SublimitId, s.TrancheId, s.SublimitName, s.LimitAmount, s.PoolTypeCode, s.StatusCode, s.Notes,
                    [.. scopes[s.SublimitId].Order()], sOut, sRes, sAvail);
            }).ToList();
            return new TrsTrancheNodeDto(t.TrancheId, t.FacilityId, t.TrancheName, t.TrancheAmount, t.StatusCode, t.ReleasedDate, t.MaturityDate, t.Notes,
                tOut, tRes, tAvail, sNodes, t.AccountId, t.GlTranSetId);
        }).ToList();

        // only what is released in an ACTIVE tranche can be drawn; the rest of the facility is waiting for the bank
        var released = tNodes.Where(x => x.StatusCode == "ACTIVE").Sum(x => x.TrancheAmount);
        var drawable = Math.Min(fAvail, tNodes.Sum(x => x.Available));
        var notReleased = Math.Max(0, f.ApprovedLimit - released);
        return new TrsFacilityNodeDto(f.FacilityId, f.BankId, f.FacilityRef, f.FacilityTypeCode, f.CurrencyCode, f.ApprovedLimit, f.InterestRateType,
            f.BaseRateCode, f.MarginBps, f.AllInRatePct, f.StartDate, f.MaturityDate, f.FacilityStatus, f.IsRevolving, fOut, fRes, drawable, notReleased, tNodes,
            f.IsBankRateUsed, f.RateIndexId, f.MarginPct, null, f.LimitFeePct, f.LimitFeeBaseCode);
    }

    private async Task<List<TrsBankRuleDto>> RulesAsync(List<TrsBankRule> rules, List<TrsCreditFacility> facilities, List<TrsFacilitySublimit> sublimits,
        CancellationToken cancellationToken)
    {
        if (rules.Count == 0) return [];
        var refs = facilities.ToDictionary(x => x.FacilityId, x => x.FacilityRef);
        var subjectIds = rules.Where(x => x.SubjectClientId is not null).Select(x => x.SubjectClientId!.Value).ToHashSet();

        // exposure by debtor and seller per sublimit; a debtor's group comes from its customer record
        var exposures = await db.Set<TrsSublimitMovement>().AsNoTracking()
            .Where(x => x.DebtorClientId != null || x.SellerClientId != null)
            .GroupBy(x => new { x.SublimitId, x.DebtorClientId, x.SellerClientId })
            .Select(g => new { g.Key.SublimitId, g.Key.DebtorClientId, g.Key.SellerClientId, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
            .ToListAsync(cancellationToken);
        var poolBySub = await db.Set<TrsSublimitMovement>().AsNoTracking().GroupBy(x => x.SublimitId)
            .Select(g => new { g.Key, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) }).ToDictionaryAsync(x => x.Key, x => x.Amount, cancellationToken);
        var clientIds = exposures.SelectMany(x => new[] { x.DebtorClientId, x.SellerClientId }).Where(x => x is not null).Select(x => x!.Value)
            .Concat(subjectIds).ToHashSet();
        var clients = await db.Set<CrmClient>().AsNoTracking().Where(x => clientIds.Contains(x.ClientId))
            .Select(x => new { x.ClientId, x.ClientName, x.GroupName }).ToDictionaryAsync(x => x.ClientId, cancellationToken);
        var subFacility = sublimits.ToDictionary(x => x.SublimitId, x => x.FacilityId);

        // business line, product and client segment rules: what the bank holds of each disbursement, and what each disbursement is
        var productNames = await db.Set<AdmProduct>().AsNoTracking().ToDictionaryAsync(x => x.ProductCode, x => x.ProductNameEn, cancellationToken);
        var dimensional = rules.Any(x => TrsFundingProfiles.IsDimension(x.SubjectTypeCode) && x.RuleTypeCode == "CONCENTRATION");
        var byDisbursement = dimensional
            ? await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.DisbursementId != null).GroupBy(x => new { x.SublimitId, x.DisbursementId })
                .Select(g => new { g.Key.SublimitId, DisbursementId = g.Key.DisbursementId!.Value, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
                .ToListAsync(cancellationToken)
            : [];
        var profiles = await TrsFundingProfiles.LoadAsync(db, byDisbursement.Select(x => x.DisbursementId), cancellationToken);
        // and of each consumer finance or microfinance (30 Nov 2026)
        var byLoan = dimensional
            ? await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.LoanId != null).GroupBy(x => new { x.SublimitId, x.LoanId })
                .Select(g => new { g.Key.SublimitId, LoanId = g.Key.LoanId!.Value, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
                .ToListAsync(cancellationToken)
            : [];
        var loanProfiles = await TrsFundingProfiles.LoadLoansAsync(db, byLoan.Select(x => x.LoanId), cancellationToken);
        var heldBy = byDisbursement.Select(x => (x.SublimitId, Profile: profiles.GetValueOrDefault(x.DisbursementId), x.Amount))
            .Concat(byLoan.Select(x => (x.SublimitId, Profile: loanProfiles.GetValueOrDefault(x.LoanId), x.Amount))).ToList();

        return [.. rules.Select(r =>
        {
            var inScope = facilities.Where(f => f.BankId == r.BankId && (r.FacilityId is null || f.FacilityId == r.FacilityId)).Select(f => f.FacilityId).ToHashSet();
            var subject = r.SubjectTypeCode switch
            {
                "INVOICE" => "Invoice tenor",
                "BUSINESS_LINE" or "PRODUCT" or "CLIENT_SEGMENT" => Cap(TrsFundingProfiles.Describe(r.SubjectTypeCode, r.SubjectValue, productNames)),
                "DEBTOR_GROUP" => r.SubjectValue is null ? "Any single debtor group" : $"Debtor group: {r.SubjectValue}",
                _ => r.SubjectClientId is long id
                    ? $"{(r.SubjectTypeCode == "SELLER" ? "Seller" : "Debtor")}: {(clients.TryGetValue(id, out var c) ? c.ClientName : id.ToString())}"
                    : r.SubjectTypeCode == "SELLER" ? "Any single seller" : "Any single debtor",
            };

            TrsRuleUsageDto? highest = null;
            if (r.RuleTypeCode == "CONCENTRATION")
            {
                var rows = exposures.Where(x => subFacility.TryGetValue(x.SublimitId, out var fid) && inScope.Contains(fid));
                IEnumerable<(string Key, string Name, decimal Amount)> bySubject = r.SubjectTypeCode switch
                {
                    "BUSINESS_LINE" or "PRODUCT" or "CLIENT_SEGMENT" => heldBy
                        .Where(x => subFacility.TryGetValue(x.SublimitId, out var fid) && inScope.Contains(fid)
                            && x.Profile is { } pr && pr.Member(r.SubjectTypeCode) == r.SubjectValue)
                        .GroupBy(_ => r.SubjectValue!).Select(g => (g.Key, Cap(TrsFundingProfiles.Describe(r.SubjectTypeCode, g.Key, productNames)), g.Sum(x => x.Amount))),
                    "SELLER" => rows.Where(x => x.SellerClientId is not null).GroupBy(x => x.SellerClientId!.Value)
                        .Select(g => (g.Key.ToString(), clients.TryGetValue(g.Key, out var c) ? c.ClientName : g.Key.ToString(), g.Sum(x => x.Amount))),
                    "DEBTOR_GROUP" => rows.Where(x => x.DebtorClientId is not null && clients.TryGetValue(x.DebtorClientId.Value, out var c) && c.GroupName != null)
                        .GroupBy(x => clients[x.DebtorClientId!.Value].GroupName!).Select(g => (g.Key, g.Key, g.Sum(x => x.Amount))),
                    _ => rows.Where(x => x.DebtorClientId is not null).GroupBy(x => x.DebtorClientId!.Value)
                        .Select(g => (g.Key.ToString(), clients.TryGetValue(g.Key, out var c) ? c.ClientName : g.Key.ToString(), g.Sum(x => x.Amount))),
                };
                if (r.SubjectClientId is long sid) bySubject = bySubject.Where(x => x.Key == sid.ToString());
                if (r.SubjectValue is string sv && r.SubjectTypeCode == "DEBTOR_GROUP") bySubject = bySubject.Where(x => x.Key == sv);
                var top = bySubject.OrderByDescending(x => x.Amount).FirstOrDefault();
                if (top.Name is not null && top.Amount > 0)
                {
                    var denominator = r.BasisCode == "FACILITY_LIMIT"
                        ? facilities.Where(f => inScope.Contains(f.FacilityId)).Sum(f => f.ApprovedLimit)
                        : poolBySub.Where(x => subFacility.TryGetValue(x.Key, out var fid) && inScope.Contains(fid)).Sum(x => x.Value);
                    decimal? pct = denominator > 0 ? Money.Round(top.Amount / denominator * 100, 1) : null;
                    var level = (r.LimitPct, r.LimitAmount) switch
                    {
                        (decimal lp, _) when pct > lp => "BREACH",
                        (_, decimal la) when top.Amount > la => "BREACH",
                        _ when r.WarningPct is decimal wp && pct >= wp => "WARN",
                        _ => "OK",
                    };
                    highest = new TrsRuleUsageDto(top.Name, top.Amount, pct, level);
                }
            }

            // a rule waiting is approved from the Inbox, not here
            var (canVerify, blocked) = r.StatusCode != "PENDING" ? (false, (string?)null)
                : (false, ruleWith.TryGetValue(r.RuleId, out var w) ? $"Waiting for approval · with {w}" : "Waiting for approval");
            return new TrsBankRuleDto(r.RuleId, r.BankId, r.FacilityId, r.FacilityId is long fid2 ? refs.GetValueOrDefault(fid2) : null, r.RuleTypeCode,
                r.SubjectTypeCode, r.SubjectClientId, r.SubjectValue, subject, r.LimitPct, r.LimitAmount, r.WarningPct, r.MaxTenorDays, r.BasisCode,
                r.BreachActionCode, r.StatusCode, r.ChangedBy, r.ChangedAt, r.VerifiedBy, r.VerifiedAt, r.Notes, canVerify, blocked, highest);
        })];
    }

    // ---------------------------------------------------------------- facilities

    public async Task<long> SaveFacilityAsync(long? facilityId, TrsFacilityFormDto dto, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var reference = dto.FacilityRef?.Trim() ?? "";
        if (reference.Length == 0) Err("facilityRef", "Enter the facility reference.");
        if (!await db.Set<TrsBank>().AnyAsync(x => x.BankId == dto.BankId && x.IsWorkingWith, cancellationToken)) Err("bankId", "Choose a bank we work with.");
        if (FacilityTypes.All(x => x.Value != dto.FacilityTypeCode)) Err("facilityTypeCode", "Choose the facility type.");
        if (string.IsNullOrWhiteSpace(dto.CurrencyCode) || dto.CurrencyCode.Trim().Length != 3) Err("currencyCode", "Enter the 3-letter currency code.");
        if (dto.ApprovedLimit <= 0) Err("approvedLimit", "Enter the approved limit.");
        if (dto.LimitFeePct is < 0m or > 100m) Err("limitFeePct", "Enter the limit fee in percent a year, for example 0.5.");
        if (dto.LimitFeePct is > 0m && dto.LimitFeeBaseCode is not ("TOTAL_LIMIT" or "UNUSED")) Err("limitFeeBaseCode", "Choose what the fee is worked on.");
        if (!dto.IsBankRateUsed)
        {
            // the facility's own rate overrides the bank's: a base rate from Admin + margin %, or a fixed rate
            if (!RateTypes.Contains(dto.InterestRateType)) Err("interestRateType", "Choose fixed or floating.");
            if (dto.InterestRateType == "FLOATING" && (dto.RateIndexId is not long ix
                    || !await db.Set<AdmRateIndex>().AnyAsync(x => x.RateIndexId == ix && x.IsActive, cancellationToken)))
                Err("rateIndexId", "Choose the base rate.");
            if (dto.InterestRateType == "FIXED" && dto.AllInRatePct is not > 0m) Err("allInRatePct", "Enter the fixed rate.");
            if (dto.MarginPct is < -100m or > 100m) Err("marginPct", "Enter the margin in percent, for example 2.5 or -0.5.");
        }
        if (dto.MaturityDate <= dto.StartDate) Err("maturityDate", "The maturity date must be after the start date.");
        if (!FacilityStatuses.Contains(dto.FacilityStatus)) Err("facilityStatus", "Choose the status.");
        if (reference.Length > 0 && await db.Set<TrsCreditFacility>().AnyAsync(x => x.FacilityRef == reference && x.FacilityId != facilityId, cancellationToken))
            Err("facilityRef", "Another facility has this reference.");

        // the limit's account and its business-line rules (Ahmed, 19 Dec 2026)
        var currency = dto.CurrencyCode?.Trim().ToUpperInvariant() ?? "";
        if (dto.PaymentAccountId is not long payAccount) Err("paymentAccountId", "Choose the current account the limit pays from.");
        else if (!await db.Set<TrsBankAccount>().AnyAsync(x => x.AccountId == payAccount && x.BankId == dto.BankId && x.IsActive && x.CurrencyCode == currency,
                     cancellationToken))
            Err("paymentAccountId", "Choose an active current account of this bank in the limit's currency.");
        else if (await db.Set<TrsBankAccount>().AnyAsync(x => x.AccountId == payAccount && x.AccountTypeCode == "ESCROW", cancellationToken))
            Err("paymentAccountId", "An escrow account cannot pay. Choose a current account.");
        var lineRules = (dto.LineRules ?? []).Select(x => x with { BusinessLineCode = (x.BusinessLineCode ?? "").Trim().ToUpperInvariant() }).ToList();
        var knownLines = await BusinessLinesAsync(cancellationToken);
        if (lineRules.Any(x => knownLines.All(o => o.Value != x.BusinessLineCode))) Err("lineRules", "Choose each business line from the list.");
        else if (lineRules.GroupBy(x => x.BusinessLineCode).Any(g => g.Count() > 1)) Err("lineRules", "Each business line can have one rule.");
        else if (lineRules.Any(x => x.Pct <= 0 || x.Pct > 100)) Err("lineRules", "Each percent must be above 0 and at most 100.");
        else if (lineRules.Sum(x => x.Pct) > 100) Err("lineRules", $"The rules add up to {lineRules.Sum(x => x.Pct):0.##}%; they cannot be more than 100%.");
        else if (lineRules.Any(x => BreachActions.All(o => o.Value != x.BreachActionCode))) Err("lineRules", "Choose Not allowed or Allowed with approval for each rule.");

        TrsCreditFacility? f = null;
        if (facilityId is long id)
        {
            f = await db.Set<TrsCreditFacility>().SingleOrDefaultAsync(x => x.FacilityId == id, cancellationToken)
                ?? throw new NotFoundException($"Facility {id} was not found.");
            var tranchesTotal = await db.Set<TrsFacilityTranche>().Where(x => x.FacilityId == id && x.StatusCode != "CLOSED")
                .SumAsync(x => (decimal?)x.TrancheAmount, cancellationToken) ?? 0;
            if (dto.ApprovedLimit < tranchesTotal) Err("approvedLimit", $"The tranches already add up to {tranchesTotal:N0}; the limit cannot be lower.");

            // once the limit is used, its account, its amount and its business-line rules stay as they are (Ahmed, 19 Dec 2026)
            if (await db.Set<TrsLimitUsage>().AnyAsync(x => x.FacilityId == id && x.StatusCode != "RELEASED", cancellationToken))
            {
                if (dto.PaymentAccountId != f.PaymentAccountId) Err("paymentAccountId", "The limit is already used; its account cannot change.");
                if (dto.ApprovedLimit != f.ApprovedLimit) Err("approvedLimit", "The limit is already used; its amount cannot change.");
                var current = LineRulesOf(await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.FacilityId == id && x.StatusCode != "INACTIVE")
                    .ToListAsync(cancellationToken), id);
                if (!SameRules(current, lineRules)) Err("lineRules", "The limit is already used; its business-line rules cannot change.");
            }
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        // a new limit, or a change to an approved one, waits for another user (Ahmed, 19 Dec 2026, TRS.LIMIT_SECOND_USER); the business-line
        // rules have their own verification
        var secondUser = await approvals.IsNeededAsync(LimitApproval, cancellationToken);
        if (f is null)
        {
            f = new TrsCreditFacility { CompanyId = 1, IsActive = true, ApprovalStatusCode = secondUser ? "NEW" : "APPROVED" };
            db.Set<TrsCreditFacility>().Add(f);
            await ApplyFacilityAsync(f, dto, currency, cancellationToken);
            if (secondUser) { f.PendingBy = User; f.PendingAt = clock.UtcNow; }
        }
        else if (secondUser && f.ApprovalStatusCode == "APPROVED")
        {
            // nothing on the limit itself changed (only its business-line rules, which have their own approval): no limit approval (22 Dec 2026)
            var bankAccounts = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => x.BankId == f.BankId || x.BankId == dto.BankId).ToListAsync(cancellationToken);
            var indexNames = await db.Set<AdmRateIndex>().AsNoTracking().ToDictionaryAsync(x => x.RateIndexId, x => x.RateIndexName, cancellationToken);
            if (TrsBanksService.Changes(f, dto, bankAccounts, indexNames).Count == 0)
            {
                await db.SaveChangesAsync(cancellationToken);
                await SaveLineRulesAsync(f, lineRules, dto.PickedApprover, cancellationToken);
                return f.FacilityId;
            }
            f.PendingJson = System.Text.Json.JsonSerializer.Serialize(dto with { LineRules = null });
            f.PendingBy = User;
            f.PendingAt = clock.UtcNow;
        }
        else
        {
            await ApplyFacilityAsync(f, dto, currency, cancellationToken);
            if (f.ApprovalStatusCode == "NEW") { f.PendingBy = User; f.PendingAt = clock.UtcNow; }
            f.PendingJson = null;
        }
        await db.SaveChangesAsync(cancellationToken);
        await SaveLineRulesAsync(f, lineRules, dto.PickedApprover, cancellationToken);
        // the new limit or the change goes to the Inbox for approval
        if ((f.ApprovalStatusCode == "NEW" || f.PendingJson is not null) && await approvals.OpenOfAsync(LimitApproval, f.FacilityId, cancellationToken) is null)
        {
            var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == f.BankId).Select(x => x.BankNameEn).FirstOrDefaultAsync(cancellationToken);
            await approvals.RequestAsync(new(LimitApproval, f.FacilityId, f.FacilityRef,
                f.ApprovalStatusCode == "NEW" ? $"New limit {f.FacilityRef}" : $"Change limit {f.FacilityRef}", f.ApprovedLimit, bank, dto.PickedApprover), cancellationToken);
        }
        return f.FacilityId;
    }

    /// <summary>Puts the form's values on the limit.</summary>
    private async Task ApplyFacilityAsync(TrsCreditFacility f, TrsFacilityFormDto dto, string currency, CancellationToken cancellationToken)
    {
        f.BankId = dto.BankId;
        f.FacilityRef = dto.FacilityRef?.Trim() ?? "";
        f.FacilityTypeCode = dto.FacilityTypeCode;
        f.CurrencyCode = currency;
        f.ApprovedLimit = dto.ApprovedLimit;
        // the limit fee (11 Dec 2026): a yearly % accrued every day on the whole limit or on its unused part
        f.LimitFeePct = dto.LimitFeePct is > 0m ? dto.LimitFeePct : null;
        f.LimitFeeBaseCode = f.LimitFeePct is null ? null : dto.LimitFeeBaseCode;
        f.IsBankRateUsed = dto.IsBankRateUsed;
        if (dto.IsBankRateUsed)
        {
            // the bank's rate type is kept on the facility too (the column is required)
            f.InterestRateType = await db.Set<TrsBank>().Where(x => x.BankId == dto.BankId).Select(x => x.RateTypeCode).SingleAsync(cancellationToken);
            f.RateIndexId = null;
            f.MarginPct = null;
            f.AllInRatePct = null;
        }
        else
        {
            f.InterestRateType = dto.InterestRateType;
            f.RateIndexId = dto.InterestRateType == "FLOATING" ? dto.RateIndexId : null;
            f.MarginPct = dto.InterestRateType == "FLOATING" ? dto.MarginPct : null;
            f.AllInRatePct = dto.InterestRateType == "FIXED" ? dto.AllInRatePct : null;
        }
        f.BaseRateCode = null;
        f.MarginBps = null;
        f.StartDate = dto.StartDate;
        f.MaturityDate = dto.MaturityDate;
        f.IsRevolving = dto.IsRevolving;
        f.FacilityStatus = dto.FacilityStatus;
        f.AvailableBalance = Math.Max(0, f.ApprovedLimit - f.OutstandingBalance - f.ReservedBalance);
        f.PaymentAccountId = dto.PaymentAccountId;
    }

    /// <summary>
    /// Approve a new limit or a change waiting for approval (Ahmed, 19 Dec 2026): another user than the one who saved it, while
    /// TRS.LIMIT_SECOND_USER is Yes. A change is checked again: a limit used since cannot change its amount or account.
    /// </summary>
    internal async Task ApproveFacilityAsync(long facilityId, CancellationToken cancellationToken)
    {
        var f = await db.Set<TrsCreditFacility>().SingleOrDefaultAsync(x => x.FacilityId == facilityId, cancellationToken)
            ?? throw new NotFoundException($"Facility {facilityId} was not found.");
        if (f.ApprovalStatusCode != "NEW" && f.PendingJson is null) throw new BusinessRuleException("Nothing on this limit is waiting for approval.");
        if (f.PendingJson is { } json)
        {
            var dto = System.Text.Json.JsonSerializer.Deserialize<TrsFacilityFormDto>(json)
                ?? throw new BusinessRuleException("The change waiting for approval cannot be read. Save it again.");
            if (await db.Set<TrsLimitUsage>().AnyAsync(x => x.FacilityId == facilityId && x.StatusCode != "RELEASED", cancellationToken)
                && (dto.ApprovedLimit != f.ApprovedLimit || dto.PaymentAccountId != f.PaymentAccountId))
                throw new BusinessRuleException("The limit has been used since; its amount and account can no longer change. Reject the change.");
            await ApplyFacilityAsync(f, dto, dto.CurrencyCode?.Trim().ToUpperInvariant() ?? f.CurrencyCode, cancellationToken);
        }
        f.ApprovalStatusCode = "APPROVED";
        f.PendingJson = null;
        f.PendingBy = null;
        f.PendingAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Reject a new limit (it is closed) or a change waiting for approval (the approved values stay).</summary>
    internal async Task RejectFacilityAsync(long facilityId, CancellationToken cancellationToken)
    {
        var f = await db.Set<TrsCreditFacility>().SingleOrDefaultAsync(x => x.FacilityId == facilityId, cancellationToken)
            ?? throw new NotFoundException($"Facility {facilityId} was not found.");
        if (f.ApprovalStatusCode == "NEW")
        {
            if (await db.Set<TrsFacilityTranche>().AnyAsync(x => x.FacilityId == facilityId && x.StatusCode != "DRAFT", cancellationToken))
                throw new BusinessRuleException("A tranche of this limit is already received.");
            f.ApprovalStatusCode = "REJECTED";
            f.FacilityStatus = "CLOSED";
        }
        else if (f.PendingJson is null) throw new BusinessRuleException("Nothing on this limit is waiting for approval.");
        f.PendingJson = null;
        f.PendingBy = null;
        f.PendingAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The limit's business-line rules are bank rules on the limit: Concentration on the business line, a percent of the facility limit. A new or
    /// changed one waits for another user to verify it; one taken off stops (Ahmed, 19 Dec 2026).
    /// </summary>
    private async Task SaveLineRulesAsync(TrsCreditFacility f, List<TrsLineRuleFormDto> lineRules, string? picked, CancellationToken cancellationToken)
    {
        var changed = new List<TrsBankRule>();
        var current = await db.Set<TrsBankRule>().Where(x => x.FacilityId == f.FacilityId && x.StatusCode != "INACTIVE" && x.RuleTypeCode == "CONCENTRATION"
            && x.SubjectTypeCode == "BUSINESS_LINE").ToListAsync(cancellationToken);
        var now = clock.UtcNow;
        foreach (var r in current.Where(r => lineRules.All(x => x.BusinessLineCode != r.SubjectValue)))
        {
            r.StatusCode = "INACTIVE";
            r.Notes = "Taken off the limit.";
            r.ChangedBy = User;
            r.ChangedAt = now;
        }
        foreach (var x in lineRules)
        {
            var r = current.FirstOrDefault(c => c.SubjectValue == x.BusinessLineCode);
            if (r is not null && r.LimitPct == x.Pct && r.BreachActionCode == x.BreachActionCode && r.BankId == f.BankId) continue;
            if (r is null)
            {
                r = new TrsBankRule { RuleTypeCode = "CONCENTRATION", SubjectTypeCode = "BUSINESS_LINE", SubjectValue = x.BusinessLineCode, FacilityId = f.FacilityId };
                db.Set<TrsBankRule>().Add(r);
            }
            else KeepPrevious(r);
            r.BankId = f.BankId;
            r.LimitPct = x.Pct;
            r.LimitAmount = null;
            r.WarningPct = null;
            r.BasisCode = "FACILITY_LIMIT";
            r.BreachActionCode = x.BreachActionCode;
            r.StatusCode = "PENDING";
            r.ChangedBy = User;
            r.ChangedAt = now;
            r.VerifiedBy = null;
            r.VerifiedAt = null;
            changed.Add(r);
        }
        await db.SaveChangesAsync(cancellationToken);
        foreach (var r in changed) await RequestRuleAsync(r, picked, cancellationToken);
    }

    /// <summary>A limit's business-line rules (not stopped), by business line.</summary>
    internal static List<TrsLineRuleFormDto> LineRulesOf(IEnumerable<TrsBankRule> rules, long facilityId) =>
        [.. rules.Where(r => r.FacilityId == facilityId && r.StatusCode != "INACTIVE" && r.RuleTypeCode == "CONCENTRATION" && r.SubjectTypeCode == "BUSINESS_LINE"
                && r.SubjectValue is not null && r.LimitPct is not null)
            .OrderBy(r => r.SubjectValue).Select(r => new TrsLineRuleFormDto(r.SubjectValue!, r.LimitPct!.Value, r.BreachActionCode))];

    private static bool SameRules(List<TrsLineRuleFormDto> a, List<TrsLineRuleFormDto> b) =>
        a.Count == b.Count && a.All(x => b.Any(y => y.BusinessLineCode == x.BusinessLineCode && y.Pct == x.Pct && y.BreachActionCode == x.BreachActionCode));

    /// <summary>What each limit has used (reserved or paid), by facility.</summary>
    private async Task<Dictionary<long, decimal>> LimitUsedAsync(CancellationToken cancellationToken) =>
        await db.Set<TrsLimitUsage>().AsNoTracking().Where(x => x.StatusCode != "RELEASED").GroupBy(x => x.FacilityId)
            .Select(g => new { g.Key, Amount = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Amount, cancellationToken);

    // ---------------------------------------------------------------- tranches

    public async Task<long> SaveTrancheAsync(long facilityId, long? trancheId, TrsTrancheFormDto dto, CancellationToken cancellationToken)
    {
        var f = await db.Set<TrsCreditFacility>().AsNoTracking().SingleOrDefaultAsync(x => x.FacilityId == facilityId, cancellationToken)
            ?? throw new NotFoundException($"Facility {facilityId} was not found.");
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var name = dto.TrancheName?.Trim() ?? "";
        if (name.Length == 0) Err("trancheName", "Enter the tranche name.");
        if (dto.TrancheAmount <= 0) Err("trancheAmount", "Enter the tranche amount.");
        // a tranche is created and edited while Requested; Activate posts it and locks it (Ahmed, 10 Dec 2026)
        if (dto.AccountId is long acc && !await db.Set<TrsBankAccount>().AnyAsync(x => x.AccountId == acc && x.BankId == f.BankId && x.IsActive
                && x.CurrencyCode == f.CurrencyCode, cancellationToken))
            Err("accountId", "Choose an active current account of this bank in the facility's currency.");
        if (name.Length > 0 && await db.Set<TrsFacilityTranche>().AnyAsync(x => x.FacilityId == facilityId && x.TrancheName == name && x.TrancheId != trancheId,
                cancellationToken))
            Err("trancheName", "This facility already has a tranche with this name.");

        var others = await db.Set<TrsFacilityTranche>().Where(x => x.FacilityId == facilityId && x.TrancheId != trancheId && x.StatusCode != "CLOSED")
            .SumAsync(x => (decimal?)x.TrancheAmount, cancellationToken) ?? 0;
        if (others + dto.TrancheAmount > f.ApprovedLimit)
            Err("trancheAmount", $"The tranches would add up to {others + dto.TrancheAmount:N0}, above the facility limit of {f.ApprovedLimit:N0}.");

        TrsFacilityTranche? t = null;
        if (trancheId is long id)
        {
            t = await db.Set<TrsFacilityTranche>().SingleOrDefaultAsync(x => x.TrancheId == id && x.FacilityId == facilityId, cancellationToken)
                ?? throw new NotFoundException($"Tranche {id} was not found.");
            if (t.StatusCode != "DRAFT") throw new BusinessRuleException("An active tranche cannot be changed.");
            if (t.PendingActionCode is not null) throw new BusinessRuleException("This tranche is waiting for approval; it cannot be changed now.");
            var subs = await db.Set<TrsFacilitySublimit>().Where(x => x.TrancheId == id && x.StatusCode != "CLOSED")
                .Select(x => new { x.SublimitId, x.LimitAmount, x.PoolTypeCode }).ToListAsync(cancellationToken);
            var dedicated = subs.Where(x => x.PoolTypeCode == "DEDICATED").Sum(x => x.LimitAmount);
            if (dto.TrancheAmount < dedicated) Err("trancheAmount", $"Its dedicated sublimits add up to {dedicated:N0}; the tranche cannot be smaller.");
            var used = await UsedAsync(subs.Select(x => x.SublimitId), cancellationToken);
            if (dto.TrancheAmount < used) Err("trancheAmount", $"{used:N0} is already used or reserved in this tranche.");
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        if (t is null)
        {
            t = new TrsFacilityTranche { FacilityId = facilityId };
            db.Set<TrsFacilityTranche>().Add(t);
        }
        t.TrancheName = name;
        t.TrancheAmount = dto.TrancheAmount;
        t.StatusCode = "DRAFT";
        t.ReleasedDate = null;
        t.MaturityDate = dto.MaturityDate;
        // the tranche is received into the limit's account (Ahmed, 19 Dec 2026)
        t.AccountId = f.PaymentAccountId ?? dto.AccountId;
        t.Notes = Blank(dto.Notes);
        await db.SaveChangesAsync(cancellationToken);
        return t.TrancheId;
    }

    // ---------------------------------------------------------------- sublimits

    public async Task<long> SaveSublimitAsync(long trancheId, long? sublimitId, TrsSublimitFormDto dto, CancellationToken cancellationToken)
    {
        var t = await db.Set<TrsFacilityTranche>().AsNoTracking().SingleOrDefaultAsync(x => x.TrancheId == trancheId, cancellationToken)
            ?? throw new NotFoundException($"Tranche {trancheId} was not found.");
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var name = dto.SublimitName?.Trim() ?? "";
        var lines = (dto.BusinessLines ?? []).Select(x => x.Trim().ToUpperInvariant()).Where(x => x.Length > 0).Distinct().ToList();
        if (name.Length == 0) Err("sublimitName", "Enter the sublimit name.");
        if (dto.LimitAmount <= 0) Err("limitAmount", "Enter the sublimit amount.");
        if (!PoolTypes.Contains(dto.PoolTypeCode)) Err("poolTypeCode", "Choose dedicated or shared.");
        if (!SublimitStatuses.Contains(dto.StatusCode)) Err("statusCode", "Choose the status.");
        var known = await BusinessLinesAsync(cancellationToken);
        if (lines.Any(x => known.All(o => o.Value != x))) Err("businessLines", "Choose business lines from the list.");
        if (name.Length > 0 && await db.Set<TrsFacilitySublimit>().AnyAsync(x => x.TrancheId == trancheId && x.SublimitName == name && x.SublimitId != sublimitId,
                cancellationToken))
            Err("sublimitName", "This tranche already has a sublimit with this name.");
        if (dto.LimitAmount > t.TrancheAmount) Err("limitAmount", $"A sublimit cannot be above its tranche ({t.TrancheAmount:N0}).");
        if (dto.PoolTypeCode == "DEDICATED" && dto.StatusCode != "CLOSED")
        {
            var others = await db.Set<TrsFacilitySublimit>()
                .Where(x => x.TrancheId == trancheId && x.SublimitId != sublimitId && x.PoolTypeCode == "DEDICATED" && x.StatusCode != "CLOSED")
                .SumAsync(x => (decimal?)x.LimitAmount, cancellationToken) ?? 0;
            if (others + dto.LimitAmount > t.TrancheAmount)
                Err("limitAmount", $"The dedicated sublimits would add up to {others + dto.LimitAmount:N0}, above the tranche ({t.TrancheAmount:N0}).");
        }

        TrsFacilitySublimit? s = null;
        if (sublimitId is long id)
        {
            s = await db.Set<TrsFacilitySublimit>().SingleOrDefaultAsync(x => x.SublimitId == id && x.TrancheId == trancheId, cancellationToken)
                ?? throw new NotFoundException($"Sublimit {id} was not found.");
            var used = await UsedAsync([id], cancellationToken);
            if (dto.LimitAmount < used) Err("limitAmount", $"{used:N0} is already used or reserved in this sublimit.");
            if (dto.StatusCode == "CLOSED" && used > 0) Err("statusCode", "The sublimit has money drawn or reserved; it cannot be closed.");
        }
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        if (s is null)
        {
            s = new TrsFacilitySublimit { FacilityId = t.FacilityId, TrancheId = trancheId };
            db.Set<TrsFacilitySublimit>().Add(s);
        }
        s.SublimitName = name;
        s.LimitAmount = dto.LimitAmount;
        s.PoolTypeCode = dto.PoolTypeCode;
        s.StatusCode = dto.StatusCode;
        s.Notes = Blank(dto.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var current = await db.Set<TrsSublimitScope>().Where(x => x.SublimitId == s.SublimitId).ToListAsync(cancellationToken);
        db.Set<TrsSublimitScope>().RemoveRange(current.Where(x => !lines.Contains(x.ScopeValue)));
        foreach (var line in lines.Where(l => current.All(x => x.ScopeValue != l)))
            db.Set<TrsSublimitScope>().Add(new TrsSublimitScope { SublimitId = s.SublimitId, ScopeTypeCode = "BUSINESS_LINE", ScopeValue = line });
        await db.SaveChangesAsync(cancellationToken);
        return s.SublimitId;
    }

    private async Task<decimal> UsedAsync(IEnumerable<long> sublimitIds, CancellationToken cancellationToken)
    {
        var ids = sublimitIds.ToList();
        if (ids.Count == 0) return 0;
        return await db.Set<TrsSublimitMovement>().Where(x => ids.Contains(x.SublimitId))
            .SumAsync(x => (decimal?)(x.OutstandingChange + x.ReservedChange), cancellationToken) ?? 0;
    }

    // ---------------------------------------------------------------- bank rules (four eyes)

    public async Task<long> SaveRuleAsync(long? ruleId, TrsBankRuleFormDto dto, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        if (!await db.Set<TrsBank>().AnyAsync(x => x.BankId == dto.BankId && x.IsWorkingWith, cancellationToken)) Err("bankId", "Choose a bank we work with.");
        // a rule is on one limit (Ahmed, 19 Dec 2026)
        if (dto.FacilityId is not long fid) Err("facilityId", "Choose the limit the rule is on.");
        else if (!await db.Set<TrsCreditFacility>().AnyAsync(x => x.FacilityId == fid && x.BankId == dto.BankId, cancellationToken))
            Err("facilityId", "The limit is not one of this bank's.");
        if (RuleTypes.All(x => x.Value != dto.RuleTypeCode)) Err("ruleTypeCode", "Choose the rule type.");
        if (SubjectTypes.All(x => x.Value != dto.SubjectTypeCode)) Err("subjectTypeCode", "Choose what the rule applies to.");
        if (Bases.All(x => x.Value != dto.BasisCode)) Err("basisCode", "Choose the basis.");
        if (BreachActions.All(x => x.Value != dto.BreachActionCode)) Err("breachActionCode", "Choose what happens on a breach.");

        var subjectValue = Blank(dto.SubjectValue);
        var dimension = TrsFundingProfiles.IsDimension(dto.SubjectTypeCode);
        long? subjectClient = dto.SubjectClientId;
        switch (dto.RuleTypeCode)
        {
            case "MAX_TENOR":
                if (dto.MaxTenorDays is not > 0) Err("maxTenorDays", "Enter the maximum tenor in days.");
                break;
            case "CONCENTRATION":
                if (dimension && subjectValue is null) Err("subjectValue", "Choose which one the limit is for.");
                if (dto.SubjectTypeCode == "BUSINESS_LINE")
                    Err("subjectTypeCode", "A business line's share is set on the limit itself: Edit limit, Business-line rules.");
                if (dto.LimitPct is null && dto.LimitAmount is null) Err("limitPct", "Enter the limit as a percent or as an amount.");
                if (dto.LimitPct is decimal p && (p <= 0 || p > 100)) Err("limitPct", "The percent must be above 0 and at most 100.");
                if (dto.LimitAmount is decimal a && a <= 0) Err("limitAmount", "The amount must be above 0.");
                if (dto.WarningPct is decimal w && (w <= 0 || (dto.LimitPct is decimal lp && w >= lp)))
                    Err("warningPct", "The warning must be above 0 and below the limit.");
                if (dto.SubjectTypeCode == "INVOICE") Err("subjectTypeCode", "A concentration rule applies to a debtor, a seller or a debtor group.");
                break;
            case "EXCLUDE":
                if (dto.SubjectTypeCode == "INVOICE") Err("subjectTypeCode", "An exclusion applies to a debtor, a seller or a debtor group.");
                if (dto.SubjectTypeCode == "DEBTOR_GROUP" || dimension ? subjectValue is null : subjectClient is null)
                    Err(dto.SubjectTypeCode == "DEBTOR_GROUP" || dimension ? "subjectValue" : "subjectClientId",
                        dimension ? "Choose what is excluded." : "Choose who is excluded.");
                break;
        }
        if (dto.RuleTypeCode == "MAX_TENOR") { subjectClient = null; subjectValue = null; }
        else if (dto.SubjectTypeCode == "DEBTOR_GROUP" || dimension) subjectClient = null;
        else subjectValue = null;
        if (dto.RuleTypeCode != "MAX_TENOR" && subjectValue is string member)
        {
            var known = dto.SubjectTypeCode switch
            {
                "BUSINESS_LINE" => (await BusinessLinesAsync(cancellationToken)).Any(x => x.Value == member),
                "PRODUCT" => await db.Set<AdmProduct>().AnyAsync(x => x.ProductCode == member, cancellationToken),
                _ => true,
            };
            if (!known) Err("subjectValue", "Choose from the list.");
        }
        if (subjectClient is long cid && !await db.Set<CrmClient>().AnyAsync(x => x.ClientId == cid, cancellationToken))
            Err("subjectClientId", "Choose the customer.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        TrsBankRule r;
        if (ruleId is long id)
        {
            r = await db.Set<TrsBankRule>().SingleOrDefaultAsync(x => x.RuleId == id, cancellationToken) ?? throw new NotFoundException($"Rule {id} was not found.");
            KeepPrevious(r);
            // an inactive rule changed again is checked once more after a second user verifies it (Ahmed, 11 Dec 2026)
        }
        else
        {
            r = new TrsBankRule();
            db.Set<TrsBankRule>().Add(r);
        }
        var concentration = dto.RuleTypeCode == "CONCENTRATION";
        r.BankId = dto.BankId;
        r.FacilityId = dto.FacilityId;
        r.RuleTypeCode = dto.RuleTypeCode;
        r.SubjectTypeCode = dto.RuleTypeCode == "MAX_TENOR" ? "INVOICE" : dto.SubjectTypeCode;
        r.SubjectClientId = subjectClient;
        r.SubjectValue = subjectValue;
        r.LimitPct = concentration ? dto.LimitPct : null;
        r.LimitAmount = concentration ? dto.LimitAmount : null;
        r.WarningPct = concentration ? dto.WarningPct : null;
        r.MaxTenorDays = dto.RuleTypeCode == "MAX_TENOR" ? dto.MaxTenorDays : null;
        r.BasisCode = dto.BasisCode;
        r.BreachActionCode = dto.BreachActionCode;
        r.Notes = Blank(dto.Notes);
        r.StatusCode = "PENDING";
        r.ChangedBy = User;
        r.ChangedAt = clock.UtcNow;
        r.VerifiedBy = null;
        r.VerifiedAt = null;
        await db.SaveChangesAsync(cancellationToken);
        await RequestRuleAsync(r, dto.PickedApprover, cancellationToken);
        return r.RuleId;
    }

    /// <summary>The approval of a rule (from the Inbox): it is checked from now on. A rejected rule stops.</summary>
    internal async Task DecideRuleAsync(long ruleId, bool approve, string approver, string? comment, CancellationToken cancellationToken)
    {
        var r = await db.Set<TrsBankRule>().SingleOrDefaultAsync(x => x.RuleId == ruleId, cancellationToken)
            ?? throw new NotFoundException($"Rule {ruleId} was not found.");
        if (r.StatusCode != "PENDING") throw new BusinessRuleException("The rule is not waiting for approval.");
        if (approve) { r.StatusCode = "ACTIVE"; r.VerifiedBy = approver; r.VerifiedAt = clock.UtcNow; r.PreviousJson = null; }
        // a change rejected or cancelled brings the rule back as it was approved (22 Dec 2026); a new rule rejected stays off
        else if (r.PreviousJson is not null) RestorePrevious(r);
        else { r.StatusCode = "INACTIVE"; r.Notes = Cut("Rejected: " + (comment ?? ""), 500); }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The rule as approved, kept once when a change of an active rule starts (a second change while it waits keeps the first).</summary>
    private sealed record RuleBefore(long BankId, long? FacilityId, string RuleTypeCode, string SubjectTypeCode, long? SubjectClientId, string? SubjectValue,
        decimal? LimitPct, decimal? LimitAmount, decimal? WarningPct, int? MaxTenorDays, string BasisCode, string BreachActionCode, string StatusCode,
        string ChangedBy, DateTime ChangedAt, string? VerifiedBy, DateTime? VerifiedAt, string? Notes);

    private static void KeepPrevious(TrsBankRule r)
    {
        if (r.PreviousJson is not null || r.StatusCode != "ACTIVE") return;
        r.PreviousJson = JsonSerializer.Serialize(new RuleBefore(r.BankId, r.FacilityId, r.RuleTypeCode, r.SubjectTypeCode, r.SubjectClientId, r.SubjectValue,
            r.LimitPct, r.LimitAmount, r.WarningPct, r.MaxTenorDays, r.BasisCode, r.BreachActionCode, r.StatusCode, r.ChangedBy, r.ChangedAt, r.VerifiedBy,
            r.VerifiedAt, r.Notes));
    }

    private static void RestorePrevious(TrsBankRule r)
    {
        var b = JsonSerializer.Deserialize<RuleBefore>(r.PreviousJson!)!;
        r.BankId = b.BankId; r.FacilityId = b.FacilityId; r.RuleTypeCode = b.RuleTypeCode; r.SubjectTypeCode = b.SubjectTypeCode;
        r.SubjectClientId = b.SubjectClientId; r.SubjectValue = b.SubjectValue; r.LimitPct = b.LimitPct; r.LimitAmount = b.LimitAmount;
        r.WarningPct = b.WarningPct; r.MaxTenorDays = b.MaxTenorDays; r.BasisCode = b.BasisCode; r.BreachActionCode = b.BreachActionCode;
        r.StatusCode = b.StatusCode; r.ChangedBy = b.ChangedBy; r.ChangedAt = b.ChangedAt; r.VerifiedBy = b.VerifiedBy; r.VerifiedAt = b.VerifiedAt;
        r.Notes = b.Notes; r.PreviousJson = null;
    }

    /// <summary>A new or changed rule waits for approval in the Inbox, or is checked at once when the approval type says No.</summary>
    private async Task RequestRuleAsync(TrsBankRule r, string? picked, CancellationToken cancellationToken)
    {
        if (!await approvals.IsNeededAsync(RuleApproval, cancellationToken))
        {
            r.StatusCode = "ACTIVE";
            r.VerifiedBy = User;
            r.VerifiedAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        if (await approvals.OpenOfAsync(RuleApproval, r.RuleId, cancellationToken) is not null) return;
        var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == r.BankId).Select(x => x.BankNameEn).FirstOrDefaultAsync(cancellationToken);
        var facility = r.FacilityId is long fid
            ? await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityId == fid).Select(x => x.FacilityRef).FirstOrDefaultAsync(cancellationToken) : null;
        var what = r.RuleTypeCode switch
        {
            "CONCENTRATION" => $"{Cap((r.SubjectValue ?? r.SubjectTypeCode).Replace('_', ' ').ToLowerInvariant())} at most {(r.LimitPct is decimal p ? p.ToString("0.##", CultureInfo.InvariantCulture) + "%" : r.LimitAmount?.ToString("N2", CultureInfo.InvariantCulture))}",
            "EXCLUDE" => $"exclude {(r.SubjectValue ?? r.SubjectClientId?.ToString(CultureInfo.InvariantCulture) ?? "")}",
            _ => $"maximum tenor {r.MaxTenorDays} days",
        };
        await approvals.RequestAsync(new(RuleApproval, r.RuleId, facility ?? bank ?? "", $"Bank rule on {facility ?? bank}: {what}", null, bank, picked), cancellationToken);
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    public async Task DeactivateRuleAsync(long ruleId, TrsNotesDto dto, CancellationToken cancellationToken)
    {
        var r = await db.Set<TrsBankRule>().SingleOrDefaultAsync(x => x.RuleId == ruleId, cancellationToken)
            ?? throw new NotFoundException($"Rule {ruleId} was not found.");
        var notes = Blank(dto.Notes) ?? throw BusinessValidationException.For("notes", "Enter why the rule no longer applies.");
        r.StatusCode = "INACTIVE";
        r.Notes = notes;
        r.ChangedBy = User;
        r.ChangedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
