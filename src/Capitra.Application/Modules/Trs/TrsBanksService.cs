using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Gl.Setup;
using System.Globalization;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>A base rate from Admin > Rate indexes, with the value in force today.</summary>
public sealed record TrsRateIndexOptionDto(long RateIndexId, string Code, string Name, decimal? TodayPct, DateOnly? FromDate);

public sealed record TrsGlOptionDto(string Code, string Name);

public sealed record TrsBanksOptionsDto(IReadOnlyList<TrsRateIndexOptionDto> RateIndexes, IReadOnlyList<TrsGlOptionDto> GlAccounts,
    IReadOnlyList<string> AccountTypes);

public sealed record TrsBankListItemDto(long BankId, string BankCode, string BankName, bool IsActive, int Facilities, decimal TotalDue, bool IsWorkingWith);

/// <summary>One of the bank's GL accounts and its balance on the primary ledger (for interest expense: this year only).</summary>
public sealed record TrsGlBalanceDto(string? Code, string? Name, decimal Balance);

public sealed record TrsBankCurrentAccountDto(long AccountId, string AccountNo, string? Iban, string CurrencyCode, string AccountTypeCode,
    string? GlCode, string? GlName, decimal Balance, string? PurposeEn, DateOnly? OpeningDate, bool IsActive);

public sealed record TrsBankTrancheRowDto(long TrancheId, string TrancheName, string StatusCode, DateOnly? ReleasedDate, DateOnly? MaturityDate,
    decimal Amount, decimal Repaid, decimal Outstanding, long? AccountId, string? AccountName, string? GlTranSetId, bool IsUsed,
    decimal InterestAccrued, decimal Used = 0, decimal Available = 0, string? PendingActionCode = null, DateOnly? PendingDate = null,
    string? PendingBy = null, bool CanApprove = false, string? ApprovalWith = null);

/// <summary>Activate a tranche: the day the bank paid it and our current account it was paid into.</summary>
public sealed record TrsActivateTrancheDto(DateOnly ReceivedDate, long AccountId, string? PickedApprover = null);

/// <summary>Reverse a tranche; the approver the maker picked, when the approval type lets them.</summary>
public sealed record TrsReverseTrancheDto(string? PickedApprover);

public sealed record TrsBankFacilityRowDto(long FacilityId, string FacilityRef, string FacilityStatus, decimal ApprovedLimit, decimal Free,
    DateOnly MaturityDate, bool IsBankRateUsed, string RateText, decimal Outstanding, IReadOnlyList<TrsBankTrancheRowDto> Tranches,
    string FacilityTypeCode, DateOnly StartDate, decimal Received, decimal Requested, decimal? LimitFeePct, string? LimitFeeBaseCode, decimal FeeDue,
    long? PaymentAccountId = null, string? PaymentAccountName = null, bool IsLocked = false, decimal Used = 0, decimal Available = 0,
    IReadOnlyList<TrsLimitLineDto>? Lines = null, string ApprovalStatusCode = "APPROVED", IReadOnlyList<string>? PendingChanges = null,
    string? PendingBy = null, bool CanApprove = false, string? ApprovalWith = null);

/// <summary>One posted GL line on a current account's GL account: + money in, - money out.</summary>
public sealed record TrsAccountMoveDto(DateOnly Date, string JournalNo, string? Description, decimal Amount);

/// <summary>A current account's history (Ahmed, 10 Dec 2026): the opening balance, then its posted GL lines, oldest first.</summary>
public sealed record TrsAccountHistoryDto(string? GlCode, string? GlName, decimal Opening, IReadOnlyList<TrsAccountMoveDto> Moves);

public sealed record TrsBankDetailDto(
    long BankId, string BankCode, string BankNameEn, string BankNameAr, string? CbeCode, string? SwiftBic, string? FraRegistrationNo,
    string? RelationshipManagerName, string? RelationshipManagerEmail, string? RelationshipManagerPhone, string KycStatus, DateOnly? KycReviewDate,
    DateOnly? KycExpiryDate, bool IsActive, string RateTypeCode, long? RateIndexId, decimal? MarginPct, decimal? FixedRatePct, string InterestDayBasisCode,
    string? InterestPaymentCode, string RateText, decimal? AllInTodayPct, TrsGlBalanceDto Principal, TrsGlBalanceDto InterestPayable,
    TrsGlBalanceDto InterestExpenseYtd, decimal TotalDue, IReadOnlyList<TrsBankCurrentAccountDto> Accounts, IReadOnlyList<TrsBankFacilityRowDto> Facilities,
    TrsGlBalanceDto FeesPayable, bool IsWorkingWith = true);

public sealed record TrsBankFormDto(
    string BankCode, string BankNameEn, string BankNameAr, string? CbeCode, string? SwiftBic, string? FraRegistrationNo, string? RelationshipManagerName,
    string? RelationshipManagerEmail, string? RelationshipManagerPhone, string KycStatus, DateOnly? KycReviewDate, DateOnly? KycExpiryDate, bool IsActive,
    string RateTypeCode, long? RateIndexId, decimal? MarginPct, decimal? FixedRatePct, string InterestDayBasisCode, string? InterestPaymentCode,
    string? PrincipalGlCode, string? InterestPayableGlCode, string? InterestExpenseGlCode, string? FeesPayableGlCode = null, bool IsWorkingWith = true);

public sealed record TrsBankAccountFormDto(string AccountNo, string? Iban, string CurrencyCode, string AccountTypeCode, string? ErpAccountCode,
    string? PurposeEn, DateOnly? OpeningDate, bool IsActive);

/// <summary>Create its GL accounts: the bank's name as it appears in the three account names, e.g. NBE or Banque Misr.</summary>
public sealed record TrsCreateBankGlDto(string NameInGl);

/// <summary>
/// Treasury > Banks (agreed with Ahmed, 10 Dec 2026). A bank has facilities; a facility has tranches, and a tranche is the loan: paid into
/// our current account and repaid with its interest. Each bank has its GL accounts (principal, accrued interest payable, interest
/// expense, fees payable), whose balances are read from the GL, and our current accounts at it, each with its own balance kept on it. The bank's default rate is an
/// Admin rate index + margin % (or a fixed rate); a facility uses it unless it overrides it.
/// </summary>
public sealed class TrsBanksService(ICapitraDbContext db, IClock clock, GlCoaSetup coaSetup, GlTranSetIds tranSetIds, GlPostingApi gl, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay,
    ICurrentUser currentUser, Capitra.Application.Modules.Wfe.WfeApprovals approvals)
{
    public static readonly string[] RateTypes = ["FLOATING", "FIXED"];
    public static readonly string[] DayBases = ["ACTUAL_365", "ACTUAL_360", "THIRTY_360"];
    public static readonly string[] InterestPayments = ["MONTHLY", "QUARTERLY", "SEMI_ANNUAL", "AT_MATURITY"];
    public static readonly string[] KycStatuses = ["CURRENT", "EXPIRING", "EXPIRED", "PENDING"];
    private static readonly string[] DefaultAccountTypes = ["CURRENT", "ESCROW"];

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow);

    // ---------------------------------------------------------------- read

    public async Task<TrsBanksOptionsDto> OptionsAsync(CancellationToken cancellationToken)
    {
        var gl = await db.Set<GlAccount>().AsNoTracking().Where(x => x.IsActive && x.IsPostingAllowed && !x.IsSummary).OrderBy(x => x.AccountCode)
            .Select(x => new TrsGlOptionDto(x.AccountCode, x.AccountNameEn)).ToListAsync(cancellationToken);
        var types = await db.Set<TrsBankAccount>().AsNoTracking().Select(x => x.AccountTypeCode).Distinct().ToListAsync(cancellationToken);
        return new TrsBanksOptionsDto(await RateIndexesAsync(cancellationToken), gl, [.. DefaultAccountTypes.Union(types.Where(x => x != "")).Order()]);
    }

    /// <summary>The active rate indexes, each with the value in force today (none when no value covers today).</summary>
    public Task<IReadOnlyList<TrsRateIndexOptionDto>> RateIndexesAsync(CancellationToken cancellationToken) => LoadRateIndexesAsync(db, Today, cancellationToken);

    internal static async Task<IReadOnlyList<TrsRateIndexOptionDto>> LoadRateIndexesAsync(ICapitraDbContext db, DateOnly today,
        CancellationToken cancellationToken)
    {
        var indexes = await db.Set<AdmRateIndex>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.RateIndexName).ToListAsync(cancellationToken);
        var values = (await db.Set<AdmRateIndexValue>().AsNoTracking()
                .Where(x => x.EffectiveFromDate <= today && (x.EffectiveToDate == null || x.EffectiveToDate >= today)).ToListAsync(cancellationToken))
            .GroupBy(x => x.RateIndexId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EffectiveFromDate).First());
        return [.. indexes.Select(x => values.TryGetValue(x.RateIndexId, out var v)
            ? new TrsRateIndexOptionDto(x.RateIndexId, x.RateIndexCode, x.RateIndexName, v.AnnualRatePct, v.EffectiveFromDate)
            : new TrsRateIndexOptionDto(x.RateIndexId, x.RateIndexCode, x.RateIndexName, null, null))];
    }

    public async Task<IReadOnlyList<TrsBankListItemDto>> ListAsync(CancellationToken cancellationToken)
    {
        var banks = await db.Set<TrsBank>().AsNoTracking().OrderBy(x => x.BankNameEn).ToListAsync(cancellationToken);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityStatus != "CLOSED")
            .GroupBy(x => x.BankId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
        var codes = banks.SelectMany(b => new[] { b.PrincipalGlCode, b.InterestPayableGlCode }).OfType<string>().ToHashSet();
        var balances = await GlBalancesAsync(codes, null, cancellationToken);
        return [.. banks.Select(b => new TrsBankListItemDto(b.BankId, b.BankCode, b.BankNameEn, b.IsActive, facilities.GetValueOrDefault(b.BankId),
            Credit(balances, b.PrincipalGlCode) + Credit(balances, b.InterestPayableGlCode), b.IsWorkingWith))];
    }

    public async Task<TrsBankDetailDto> GetAsync(long bankId, CancellationToken cancellationToken)
    {
        var b = await db.Set<TrsBank>().AsNoTracking().SingleOrDefaultAsync(x => x.BankId == bankId, cancellationToken)
            ?? throw new NotFoundException($"Bank {bankId} was not found.");
        var indexes = (await RateIndexesAsync(cancellationToken)).ToDictionary(x => x.RateIndexId);
        var accounts = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => x.BankId == bankId).OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.AccountNo).ToListAsync(cancellationToken);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.BankId == bankId)
            .OrderBy(x => x.FacilityStatus == "CLOSED").ThenBy(x => x.FacilityRef).ToListAsync(cancellationToken);
        var facilityIds = facilities.Select(x => x.FacilityId).ToList();
        var tranches = await db.Set<TrsFacilityTranche>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId))
            .OrderBy(x => x.ReleasedDate).ThenBy(x => x.TrancheName).ToListAsync(cancellationToken);

        var trancheIds = tranches.Select(x => x.TrancheId).ToList();
        // what each tranche gave to payments, by business line (Ahmed, 19 Dec 2026)
        var usages = await db.Set<TrsLimitUsage>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId) && x.StatusCode != "RELEASED")
            .GroupBy(x => new { x.FacilityId, x.TrancheId, x.BusinessLineCode }).Select(g => new { g.Key.FacilityId, g.Key.TrancheId, g.Key.BusinessLineCode, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(cancellationToken);
        var lineRules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.FacilityId != null && facilityIds.Contains(x.FacilityId.Value)
            && x.StatusCode != "INACTIVE" && x.RuleTypeCode == "CONCENTRATION" && x.SubjectTypeCode == "BUSINESS_LINE").ToListAsync(cancellationToken);
        var lineNames = await db.Set<AdmLkpBusinessLine>().AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.NameEn, cancellationToken);
        // who has each approval waiting in the Inbox (Ahmed, 19 Dec 2026): shown as "Waiting for approval · with …"
        var limitWith = await approvals.OpenOfTypeAsync(TrsLimitsService.LimitApproval, cancellationToken);
        var activateWith = await approvals.OpenOfTypeAsync(ActivateApproval, cancellationToken);
        var reverseWith = await approvals.OpenOfTypeAsync(ReverseApproval, cancellationToken);
        var used = (await (from m in db.Set<TrsSublimitMovement>().AsNoTracking()
                           join sl in db.Set<TrsFacilitySublimit>() on m.SublimitId equals sl.SublimitId
                           where trancheIds.Contains(sl.TrancheId) && (m.OutstandingChange != 0 || m.ReservedChange != 0)
                           select sl.TrancheId).Distinct().ToListAsync(cancellationToken)).ToHashSet();
        var codes = new[] { b.PrincipalGlCode, b.InterestPayableGlCode, b.InterestExpenseGlCode, b.FeesPayableGlCode }.Concat(accounts.Select(x => x.ErpAccountCode))
            .OfType<string>().ToHashSet();
        var names = (await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode)).OrderBy(x => x.AccountId)
                .Select(x => new { x.AccountCode, x.AccountNameEn }).ToListAsync(cancellationToken))
            .GroupBy(x => x.AccountCode).ToDictionary(g => g.Key, g => g.First().AccountNameEn);
        var all = await GlBalancesAsync(codes, null, cancellationToken);
        var ytd = await GlBalancesAsync(b.InterestExpenseGlCode is { } e ? [e] : [], new DateOnly(Today.Year, 1, 1), cancellationToken);

        TrsGlBalanceDto Gl(string? code, decimal balance) => new(code, code is null ? null : names.GetValueOrDefault(code), balance);
        var principal = Gl(b.PrincipalGlCode, Credit(all, b.PrincipalGlCode));
        var payable = Gl(b.InterestPayableGlCode, Credit(all, b.InterestPayableGlCode));
        var expense = Gl(b.InterestExpenseGlCode, Debit(ytd, b.InterestExpenseGlCode));

        var bankRate = RateText(b.RateTypeCode, b.RateIndexId, b.MarginPct, b.FixedRatePct, indexes);
        return new TrsBankDetailDto(b.BankId, b.BankCode, b.BankNameEn, b.BankNameAr, b.CbeCode, b.SwiftBic, b.FraRegistrationNo, b.RelationshipManagerName,
            b.RelationshipManagerEmail, b.RelationshipManagerPhone, b.KycStatus, b.KycReviewDate, b.KycExpiryDate, b.IsActive, b.RateTypeCode, b.RateIndexId,
            b.MarginPct, b.FixedRatePct, b.InterestDayBasisCode, b.InterestPaymentCode, bankRate.Text, bankRate.TodayPct, principal, payable, expense,
            principal.Balance + payable.Balance,
            [.. accounts.Select(a => new TrsBankCurrentAccountDto(a.AccountId, a.AccountNo, a.Iban, a.CurrencyCode, a.AccountTypeCode, a.ErpAccountCode,
                a.ErpAccountCode is { } c ? names.GetValueOrDefault(c) : null, a.CurrentBalance, a.PurposeEn, a.OpeningDate, a.IsActive))],
            [.. facilities.Select(f =>
            {
                var rows = tranches.Where(t => t.FacilityId == f.FacilityId).Select(t =>
                {
                    // a tranche is the loan: its own outstanding and interest due are kept on it (Ahmed, 11 Dec 2026)
                    var into = t.AccountId is long aid ? accounts.FirstOrDefault(a => a.AccountId == aid) : null;
                    return new TrsBankTrancheRowDto(t.TrancheId, t.TrancheName, t.StatusCode, t.ReleasedDate, t.MaturityDate, t.TrancheAmount,
                        t.StatusCode == "ACTIVE" ? t.TrancheAmount - t.OutstandingAmount : 0, t.OutstandingAmount, t.AccountId,
                        // the account it is paid into: its GL name and its number, since several accounts can share one GL (Ahmed, 11 Dec 2026)
                        into is null ? null : (into.ErpAccountCode is { } ec && names.TryGetValue(ec, out var n) ? n + " · No. " : "No. ") + into.AccountNo,
                        t.GlTranSetId,
                        used.Contains(t.TrancheId) || usages.Any(u => u.TrancheId == t.TrancheId), t.InterestDueAmount,
                        usages.Where(u => u.TrancheId == t.TrancheId).Sum(u => u.Amount),
                        t.StatusCode == "ACTIVE" ? Math.Max(0, t.TrancheAmount - usages.Where(u => u.TrancheId == t.TrancheId).Sum(u => u.Amount)) : 0,
                        t.PendingActionCode, t.PendingDate, t.PendingBy, false,
                        (t.PendingActionCode == "REVERSE" ? reverseWith : activateWith).GetValueOrDefault(t.TrancheId));
                }).ToList();
                var fUsed = usages.Where(u => u.FacilityId == f.FacilityId).Sum(u => u.Amount);
                var fAvailable = rows.Sum(x => x.Available);
                var lines = TrsLimitsService.LineRulesOf(lineRules, f.FacilityId).Select(r =>
                {
                    var rule = lineRules.First(x => x.FacilityId == f.FacilityId && x.SubjectValue == r.BusinessLineCode && x.StatusCode != "INACTIVE");
                    var share = Money.Round(f.ApprovedLimit * r.Pct / 100, 2);
                    var lineUsed = usages.Where(u => u.FacilityId == f.FacilityId && u.BusinessLineCode == r.BusinessLineCode).Sum(u => u.Amount);
                    return new TrsLimitLineDto(r.BusinessLineCode, lineNames.GetValueOrDefault(r.BusinessLineCode, TrsLimitsService.LineLabel(r.BusinessLineCode)),
                        r.Pct, share, r.BreachActionCode, rule.StatusCode, lineUsed, Math.Max(0, Math.Min(share - lineUsed, fAvailable)));
                }).ToList();
                var payAccount = f.PaymentAccountId is long pa ? accounts.FirstOrDefault(a => a.AccountId == pa) : null;
                var requested = tranches.Where(t => t.FacilityId == f.FacilityId && t.StatusCode != "CLOSED").Sum(t => t.TrancheAmount);
                var receivedTotal = tranches.Where(t => t.FacilityId == f.FacilityId && t.StatusCode == "ACTIVE").Sum(t => t.TrancheAmount);
                var rate = f.IsBankRateUsed
                    ? $"Bank default rate ({bankRate.Text})"
                    : RateText(f.InterestRateType, f.RateIndexId, f.MarginPct, f.AllInRatePct, indexes, f.BaseRateCode).Text;
                return new TrsBankFacilityRowDto(f.FacilityId, f.FacilityRef, f.FacilityStatus, f.ApprovedLimit, Math.Max(0, f.ApprovedLimit - requested),
                    f.MaturityDate, f.IsBankRateUsed, rate, rows.Sum(x => x.Outstanding), rows, f.FacilityTypeCode, f.StartDate, receivedTotal,
                    tranches.Where(t => t.FacilityId == f.FacilityId && t.StatusCode == "DRAFT").Sum(t => t.TrancheAmount), f.LimitFeePct, f.LimitFeeBaseCode,
                    f.LimitFeeDueAmount, f.PaymentAccountId,
                    payAccount is null ? null : (payAccount.ErpAccountCode is { } pc && names.TryGetValue(pc, out var pn) ? pn + " · No. " : "No. ") + payAccount.AccountNo,
                    fUsed > 0, fUsed, fAvailable, lines, f.ApprovalStatusCode, PendingChanges(f, accounts, names, indexes.ToDictionary(x => x.Key, x => x.Value.Name)),
                    f.PendingBy, false, limitWith.GetValueOrDefault(f.FacilityId));
            })], Gl(b.FeesPayableGlCode, Credit(all, b.FeesPayableGlCode)), b.IsWorkingWith);
    }

    /// <summary>A change to a limit waiting for approval, in words: "Approved limit: 100,000,000.00 → 120,000,000.00".</summary>
    internal static List<string> PendingChanges(TrsCreditFacility f, List<TrsBankAccount> accounts, Dictionary<string, string> names,
        IReadOnlyDictionary<long, string>? indexNames = null)
    {
        if (f.PendingJson is null) return [];
        TrsFacilityFormDto? d;
        try { d = System.Text.Json.JsonSerializer.Deserialize<TrsFacilityFormDto>(f.PendingJson); }
        catch (System.Text.Json.JsonException) { return ["The change cannot be read; reject it and save it again."]; }
        if (d is null) return [];
        var list = Changes(f, d, accounts, indexNames ?? new Dictionary<long, string>());
        if (list.Count == 0) list.Add("No visible change (saved again).");
        return list;
    }

    /// <summary>What a save would change on an approved limit, in words, every field (22 Dec 2026); empty when nothing changes.</summary>
    internal static List<string> Changes(TrsCreditFacility f, TrsFacilityFormDto d, List<TrsBankAccount> accounts, IReadOnlyDictionary<long, string> indexNames)
    {
        var list = new List<string>();
        static string Day(DateOnly x) => x.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        string Acc(long? id) => accounts.FirstOrDefault(a => a.AccountId == id) is { } a ? "No. " + a.AccountNo : "—";
        void Add(string what, string from, string to) { if (from != to) list.Add($"{what}: {from} → {to}"); }
        Add("Reference", f.FacilityRef, d.FacilityRef?.Trim() ?? "");
        Add("Type", f.FacilityTypeCode, d.FacilityTypeCode);
        Add("Approved limit", f.ApprovedLimit.ToString("N2", CultureInfo.InvariantCulture), d.ApprovedLimit.ToString("N2", CultureInfo.InvariantCulture));
        Add("Currency", f.CurrencyCode, d.CurrencyCode?.Trim().ToUpperInvariant() ?? "");
        Add("Status", f.FacilityStatus, d.FacilityStatus);
        Add("Start date", Day(f.StartDate), Day(d.StartDate));
        Add("Maturity date", Day(f.MaturityDate), Day(d.MaturityDate));
        Add("Paid from account", Acc(f.PaymentAccountId), Acc(d.PaymentAccountId));
        Add("Limit fee %", f.LimitFeePct?.ToString("0.####", CultureInfo.InvariantCulture) ?? "—", d.LimitFeePct is > 0m ? d.LimitFeePct.Value.ToString("0.####", CultureInfo.InvariantCulture) : "—");
        Add("Revolving", f.IsRevolving ? "Yes" : "No", d.IsRevolving ? "Yes" : "No");
        Add("Rate", Rate(f.IsBankRateUsed, f.InterestRateType, f.RateIndexId, f.MarginPct, f.AllInRatePct, indexNames),
            Rate(d.IsBankRateUsed, d.InterestRateType, d.RateIndexId, d.MarginPct, d.AllInRatePct, indexNames));
        // what the limit fee is worked on: only when there is a fee
        Add("Limit fee on", FeeBase(f.LimitFeePct is null ? null : f.LimitFeeBaseCode), FeeBase(d.LimitFeePct is > 0m ? d.LimitFeeBaseCode : null));
        return list;
    }

    private static string FeeBase(string? code) => code switch { "TOTAL_LIMIT" => "The whole limit", "UNUSED" => "The unused part", _ => "—" };

    /// <summary>The rate in words without today's value: "Bank default", "Fixed 18.00%", "CBE corridor + 2.50%".</summary>
    private static string Rate(bool bank, string? type, long? indexId, decimal? margin, decimal? allIn, IReadOnlyDictionary<long, string> indexNames)
    {
        if (bank) return "Bank default";
        if (type == "FIXED") return allIn is decimal x ? "Fixed " + x.ToString("0.00##", CultureInfo.InvariantCulture) + "%" : "Fixed, rate not set";
        var m = margin ?? 0;
        var index = indexId is long id ? indexNames.GetValueOrDefault(id, "Index " + id.ToString(CultureInfo.InvariantCulture)) : "No index";
        return $"{index} {(m < 0 ? "-" : "+")} {Math.Abs(m).ToString("0.00##", CultureInfo.InvariantCulture)}%";
    }

    /// <summary>"CBE corridor + 2.50% = 23.75% today" or "Fixed 18.00%"; a facility from before rate indexes shows its old base rate text.</summary>
    internal static (string Text, decimal? TodayPct) RateText(string rateType, long? indexId, decimal? marginPct, decimal? fixedPct,
        IReadOnlyDictionary<long, TrsRateIndexOptionDto> indexes, string? legacyBase = null)
    {
        if (rateType == "FIXED")
            return fixedPct is decimal fx ? ($"Fixed {fx:0.00##}%", fx) : ("Fixed, rate not set", null);
        var margin = marginPct ?? 0;
        var sign = margin < 0 ? "-" : "+";
        var marginText = $"{sign} {Math.Abs(margin):0.00##}%";
        if (indexId is long id && indexes.TryGetValue(id, out var ix))
            return ix.TodayPct is decimal today
                ? ($"{ix.Name} {marginText} = {today + margin:0.00##}% today", today + margin)
                : ($"{ix.Name} {marginText} (no base rate for today)", null);
        return legacyBase is not null ? ($"{legacyBase} {marginText}", null) : ("Rate not set", null);
    }

    // ---------------------------------------------------------------- activate a tranche

    /// <summary>
    /// Activate a tranche (agreed with Ahmed, 10 Dec 2026): the bank paid it into our current account. Posts Dr the current account's GL /
    /// Cr the bank's principal GL under the next CAP-TRS transaction set (category TRS_TRANCHE, business line TREASURY), then the tranche is
    /// Active and can no longer be changed. Refused when the bank has no current account. All or nothing.
    /// </summary>
    public Task<string> ActivateTrancheAsync(long trancheId, TrsActivateTrancheDto dto, CancellationToken cancellationToken) =>
        ActivateTrancheAsync(trancheId, dto, false, cancellationToken);

    /// <summary>Returns the GL transaction set, or an empty text when the activation now waits for another user (TRS.TRANCHE_ACTIVATE_SECOND_USER).</summary>
    private async Task<string> ActivateTrancheAsync(long trancheId, TrsActivateTrancheDto dto, bool approving, CancellationToken cancellationToken)
    {
        // inside the approval's own transaction when approved from the Inbox
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var t = await db.Set<TrsFacilityTranche>().SingleOrDefaultAsync(x => x.TrancheId == trancheId, cancellationToken)
            ?? throw new NotFoundException($"Tranche {trancheId} was not found.");
        if (t.StatusCode != "DRAFT") throw new BusinessRuleException("This tranche is already active.");
        if (!approving && t.PendingActionCode is not null) throw new BusinessRuleException("This tranche's activation is already waiting for approval.");
        var f = await db.Set<TrsCreditFacility>().AsNoTracking().SingleAsync(x => x.FacilityId == t.FacilityId, cancellationToken);
        if (f.ApprovalStatusCode != "APPROVED") throw new BusinessRuleException("The limit is waiting for approval; its tranches cannot be received yet.");
        var bank = await db.Set<TrsBank>().AsNoTracking().SingleAsync(x => x.BankId == f.BankId, cancellationToken);
        if (!await db.Set<TrsBankAccount>().AnyAsync(x => x.BankId == bank.BankId && x.IsActive, cancellationToken))
            throw new BusinessRuleException("This bank has no current account. Add one first: a tranche is paid into it.");
        var account = await db.Set<TrsBankAccount>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.AccountId == dto.AccountId && x.BankId == bank.BankId && x.IsActive, cancellationToken)
            ?? throw new BusinessRuleException("Choose an active current account of this bank.");
        if (account.CurrencyCode != f.CurrencyCode)
            throw new BusinessRuleException($"The current account is in {account.CurrencyCode}; the facility is in {f.CurrencyCode}.");
        // a tranche is received into the limit's account (Ahmed, 19 Dec 2026)
        if (f.PaymentAccountId is long pay && pay != account.AccountId)
            throw new BusinessRuleException("A tranche is received into the limit's account. Choose that account.");
        if (string.IsNullOrWhiteSpace(account.ErpAccountCode)) throw new BusinessRuleException("The current account has no GL account. Set it first.");
        if (string.IsNullOrWhiteSpace(bank.PrincipalGlCode)) throw new BusinessRuleException("The bank has no principal GL account. Set it on the bank first.");

        // the activation waits for approval in the Inbox (Ahmed, 19 Dec 2026); the GL posts on approval
        if (!approving && await approvals.IsNeededAsync(ActivateApproval, cancellationToken))
        {
            t.PendingActionCode = "ACTIVATE";
            t.PendingDate = dto.ReceivedDate;
            t.AccountId = account.AccountId;
            t.PendingBy = Me;
            t.PendingAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await approvals.RequestAsync(new(ActivateApproval, t.TrancheId, $"{f.FacilityRef} · {t.TrancheName}",
                $"Activate {t.TrancheName} of {f.FacilityRef}", t.TrancheAmount, bank.BankNameEn, dto.PickedApprover), cancellationToken);
            if (tx is not null) await tx.CommitAsync(cancellationToken);
            return "";
        }
        ClearPending(t);
        var ts = await PostTrancheAsync(t, f, account.ErpAccountCode.Trim(), bank.PrincipalGlCode.Trim(), dto.ReceivedDate, "New tranche",
            $"Tranche {t.TrancheName} received - {f.FacilityRef} - {bank.BankNameEn}", "activated", cancellationToken);

        t.StatusCode = "ACTIVE";
        t.ReleasedDate = dto.ReceivedDate;
        t.AccountId = account.AccountId;
        t.GlTranSetId = ts;
        t.OutstandingAmount = t.TrancheAmount;
        // the GL has the consolidated balance; the current account keeps its own (Ahmed, 11 Dec 2026)
        await TrsAccountBook.MoveAsync(db, account.AccountId, dto.ReceivedDate, t.TrancheAmount, TrsAccountBook.TrancheIn, $"{f.FacilityRef} / {t.TrancheName}",
            $"{t.TrancheName} received - {f.FacilityRef}", ts, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return ts;
    }

    /// <summary>
    /// Reverse an activation (agreed with Ahmed, 10 Dec 2026), only while none of the tranche's money is used (no drawdown, hold or opening
    /// usage on its sublimits): posts the opposite entry, Dr the bank's principal / Cr the current account, under a new CAP-TRS set dated
    /// today, and the tranche is Requested again.
    /// </summary>
    public const string ActivateApproval = "TRS_TRANCHE_ACTIVATE";
    public const string ReverseApproval = "TRS_TRANCHE_REVERSE";

    public Task<string> ReverseTrancheAsync(long trancheId, string? picked, CancellationToken cancellationToken) => ReverseTrancheAsync(trancheId, false, picked, cancellationToken);

    /// <summary>Returns the GL transaction set, or an empty text when the reversal now waits for another user (TRS.TRANCHE_REVERSE_SECOND_USER).</summary>
    private async Task<string> ReverseTrancheAsync(long trancheId, bool approving, string? picked, CancellationToken cancellationToken)
    {
        // inside the approval's own transaction when approved from the Inbox
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var t = await db.Set<TrsFacilityTranche>().SingleOrDefaultAsync(x => x.TrancheId == trancheId, cancellationToken)
            ?? throw new NotFoundException($"Tranche {trancheId} was not found.");
        if (t.StatusCode != "ACTIVE" || t.GlTranSetId is null) throw new BusinessRuleException("Only an active tranche with a GL entry can be reversed.");
        if (await IsUsedAsync(t.TrancheId, cancellationToken)) throw new BusinessRuleException("This tranche's money is already used; it cannot be reversed.");
        if (!approving && t.PendingActionCode is not null) throw new BusinessRuleException("This tranche's reversal is already waiting for approval.");
        if (!approving && await approvals.IsNeededAsync(ReverseApproval, cancellationToken))
        {
            t.PendingActionCode = "REVERSE";
            t.PendingDate = null;
            t.PendingBy = Me;
            t.PendingAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            var rf = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityId == t.FacilityId).Select(x => new { x.FacilityRef, x.BankId }).FirstAsync(cancellationToken);
            var rb = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == rf.BankId).Select(x => x.BankNameEn).FirstAsync(cancellationToken);
            await approvals.RequestAsync(new(ReverseApproval, t.TrancheId, $"{rf.FacilityRef} · {t.TrancheName}", $"Reverse {t.TrancheName} of {rf.FacilityRef}",
                t.TrancheAmount, rb, picked), cancellationToken);
            if (tx is not null) await tx.CommitAsync(cancellationToken);
            return "";
        }
        ClearPending(t);
        var f = await db.Set<TrsCreditFacility>().AsNoTracking().SingleAsync(x => x.FacilityId == t.FacilityId, cancellationToken);
        var bank = await db.Set<TrsBank>().AsNoTracking().SingleAsync(x => x.BankId == f.BankId, cancellationToken);
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == t.AccountId, cancellationToken);
        if (account is null || string.IsNullOrWhiteSpace(account.ErpAccountCode)) throw new BusinessRuleException("The tranche's current account has no GL account.");
        if (string.IsNullOrWhiteSpace(bank.PrincipalGlCode)) throw new BusinessRuleException("The bank has no principal GL account.");

        var ts = await PostTrancheAsync(t, f, bank.PrincipalGlCode.Trim(), account.ErpAccountCode.Trim(), await businessDay.PostingDateAsync(cancellationToken), "Tranche reversed",
            $"Tranche {t.TrancheName} reversed ({t.GlTranSetId}) - {f.FacilityRef} - {bank.BankNameEn}", "reversed", cancellationToken);
        await TrsAccountBook.MoveAsync(db, account.AccountId, await businessDay.PostingDateAsync(cancellationToken), -t.TrancheAmount, TrsAccountBook.TrancheReversed,
            $"{f.FacilityRef} / {t.TrancheName}", $"{t.TrancheName} reversed - {f.FacilityRef}", ts, cancellationToken);
        t.StatusCode = "DRAFT";
        t.ReleasedDate = null;
        t.GlTranSetId = null;
        t.OutstandingAmount = 0;
        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return ts;
    }

    private string Me => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static void ClearPending(TrsFacilityTranche t)
    {
        t.PendingActionCode = null;
        t.PendingDate = null;
        t.PendingBy = null;
        t.PendingAt = null;
    }

    /// <summary>
    /// Approve a tranche's activation or reversal waiting for approval (Ahmed, 19 Dec 2026): another user than the one who asked for it; the GL
    /// posts now. Returns the GL transaction set.
    /// </summary>
    internal async Task<string> ApproveTrancheAsync(long trancheId, CancellationToken cancellationToken)
    {
        var t = await db.Set<TrsFacilityTranche>().AsNoTracking().SingleOrDefaultAsync(x => x.TrancheId == trancheId, cancellationToken)
            ?? throw new NotFoundException($"Tranche {trancheId} was not found.");
        if (t.PendingActionCode is null) throw new BusinessRuleException("Nothing on this tranche is waiting for approval.");
        return t.PendingActionCode == "REVERSE"
            ? await ReverseTrancheAsync(trancheId, true, null, cancellationToken)
            : await ActivateTrancheAsync(trancheId, new TrsActivateTrancheDto(t.PendingDate ?? Today, t.AccountId ?? 0), true, cancellationToken);
    }

    /// <summary>Reject a tranche's activation or reversal waiting for approval: nothing is posted, the tranche stays as it was.</summary>
    internal async Task RejectTrancheAsync(long trancheId, CancellationToken cancellationToken)
    {
        var t = await db.Set<TrsFacilityTranche>().SingleOrDefaultAsync(x => x.TrancheId == trancheId, cancellationToken)
            ?? throw new NotFoundException($"Tranche {trancheId} was not found.");
        if (t.PendingActionCode is null) throw new BusinessRuleException("Nothing on this tranche is waiting for approval.");
        ClearPending(t);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A tranche is used once any of its sublimits has an amount drawn, held or carried from before CAPITRA.</summary>
    private async Task<bool> IsUsedAsync(long trancheId, CancellationToken cancellationToken) =>
        await db.Set<TrsLimitUsage>().AnyAsync(x => x.TrancheId == trancheId && x.StatusCode != "RELEASED", cancellationToken)
        || await IsUsedBySublimitsAsync(trancheId, cancellationToken);

    private Task<bool> IsUsedBySublimitsAsync(long trancheId, CancellationToken cancellationToken) =>
        (from m in db.Set<TrsSublimitMovement>()
         join sl in db.Set<TrsFacilitySublimit>() on m.SublimitId equals sl.SublimitId
         where sl.TrancheId == trancheId && (m.OutstandingChange != 0 || m.ReservedChange != 0)
         select m.MovementId).AnyAsync(cancellationToken);

    /// <summary>Posts one tranche entry (Dr one GL / Cr the other, the tranche's amount) under the next CAP-TRS set, source TREASURY.</summary>
    private Task<string> PostTrancheAsync(TrsFacilityTranche t, TrsCreditFacility f, string drGl, string crGl, DateOnly date, string title,
        string description, string verb, CancellationToken cancellationToken)
    {
        var docNo = $"{f.FacilityRef} / {t.TrancheName}";
        return TrsGl.PostAsync(tranSetIds, gl, "TRS_TRANCHE", date, f.CurrencyCode, title + " - " + docNo, description,
            [new TrsGlJournal(docNo + " - " + title, description, "TRS_TRANCHE", t.TrancheId.ToString(CultureInfo.InvariantCulture), docNo,
                [new TrsGlLine(drGl, t.TrancheAmount, 0, description), new TrsGlLine(crGl, 0, t.TrancheAmount, description)])], verb, cancellationToken);
    }

    // ---------------------------------------------------------------- current account history

    /// <summary>
    /// A current account's own history (Ahmed, 11 Dec 2026), not its GL account's (which other accounts can share): its movements, oldest
    /// first, the last 500, with the balance before them.
    /// </summary>
    public async Task<TrsAccountHistoryDto> AccountHistoryAsync(long bankId, long accountId, CancellationToken cancellationToken)
    {
        var account = await db.Set<TrsBankAccount>().AsNoTracking().SingleOrDefaultAsync(a => a.AccountId == accountId && a.BankId == bankId, cancellationToken)
            ?? throw new NotFoundException($"Account {accountId} was not found.");
        var code = account.ErpAccountCode;
        var name = code is null ? null : await db.Set<GlAccount>().AsNoTracking().Where(x => x.AccountCode == code).OrderBy(x => x.AccountId)
            .Select(x => x.AccountNameEn).FirstOrDefaultAsync(cancellationToken);
        var last = (await db.Set<TrsBankAccountMovement>().AsNoTracking().Where(x => x.AccountId == accountId)
                .OrderByDescending(x => x.MovementDate).ThenByDescending(x => x.MovementId).Take(500).ToListAsync(cancellationToken))
            .OrderBy(x => x.MovementDate).ThenBy(x => x.MovementId).ToList();
        var opening = account.CurrentBalance - last.Sum(x => x.Amount);
        return new TrsAccountHistoryDto(code, name, opening,
            [.. last.Select(x => new TrsAccountMoveDto(x.MovementDate, x.GlTranSetId ?? "", x.Description, x.Amount))]);
    }

    // ---------------------------------------------------------------- GL balances

    /// <summary>Posted debits and credits per account code on the primary ledger, all segments together; from a date when given.</summary>
    private async Task<Dictionary<string, (decimal Dr, decimal Cr)>> GlBalancesAsync(HashSet<string> codes, DateOnly? since,
        CancellationToken cancellationToken)
    {
        if (codes.Count == 0) return new();
        var rows = await (from l in db.Set<GlJournalLine>().AsNoTracking()
                          join h in db.Set<GlJournalHeader>() on l.JournalHeaderId equals h.JournalHeaderId
                          join led in db.Set<GlLedger>() on l.LedgerId equals led.LedgerId
                          join c in db.Set<GlAccountCombination>() on l.AccountCombinationId equals c.AccountCombinationId
                          join a in db.Set<GlAccount>() on c.AccountId equals a.AccountId
                          where h.PostingStatus == "POSTED" && l.IsActive && led.IsPrimaryLedger && codes.Contains(a.AccountCode)
                                && (since == null || h.AccountingDate >= since)
                          group l by a.AccountCode into g
                          select new { g.Key, Dr = g.Sum(x => x.AccountedDr), Cr = g.Sum(x => x.AccountedCr) }).ToListAsync(cancellationToken);
        return rows.ToDictionary(x => x.Key, x => (x.Dr, x.Cr));
    }

    private static decimal Credit(Dictionary<string, (decimal Dr, decimal Cr)> b, string? code) =>
        code is not null && b.TryGetValue(code, out var x) ? x.Cr - x.Dr : 0;

    private static decimal Debit(Dictionary<string, (decimal Dr, decimal Cr)> b, string? code) =>
        code is not null && b.TryGetValue(code, out var x) ? x.Dr - x.Cr : 0;

    // ---------------------------------------------------------------- banks

    public async Task<long> SaveBankAsync(long? bankId, TrsBankFormDto dto, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var code = dto.BankCode?.Trim().ToUpperInvariant() ?? "";
        var nameEn = dto.BankNameEn?.Trim() ?? "";
        var nameAr = dto.BankNameAr?.Trim() ?? "";
        var swift = Blank(dto.SwiftBic)?.ToUpperInvariant();
        if (code.Length == 0) Err("bankCode", "Enter the bank code.");
        if (nameEn.Length == 0) Err("bankNameEn", "Enter the bank name.");
        if (nameAr.Length == 0) Err("bankNameAr", "Enter the bank name in Arabic.");
        if (!KycStatuses.Contains(dto.KycStatus)) Err("kycStatus", "Choose the KYC status.");
        if (dto.KycExpiryDate is DateOnly x && dto.KycReviewDate is DateOnly r && x <= r) Err("kycExpiryDate", "The KYC expiry must be after the review date.");
        if (!RateTypes.Contains(dto.RateTypeCode)) Err("rateTypeCode", "Choose floating or fixed.");
        // a bank we don't work with (25 Dec 2026) is only a name for cheques and refunds: it needs no rate
        if (dto.IsWorkingWith && dto.RateTypeCode == "FLOATING" && dto.RateIndexId is null) Err("rateIndexId", "Choose the base rate.");
        if (dto.IsWorkingWith && dto.RateTypeCode == "FLOATING" && dto.RateIndexId is long ix && !await db.Set<AdmRateIndex>().AnyAsync(i => i.RateIndexId == ix && i.IsActive, cancellationToken))
            Err("rateIndexId", "Choose an active base rate.");
        if (dto.IsWorkingWith && dto.RateTypeCode == "FIXED" && dto.FixedRatePct is not > 0m) Err("fixedRatePct", "Enter the fixed rate.");
        if (dto.MarginPct is < -100m or > 100m) Err("marginPct", "Enter the margin in percent, for example 2.5 or -0.5.");
        if (!DayBases.Contains(dto.InterestDayBasisCode)) Err("interestDayBasisCode", "Choose the day basis.");
        if (dto.InterestPaymentCode is not null && !InterestPayments.Contains(dto.InterestPaymentCode)) Err("interestPaymentCode", "Choose how interest is paid.");
        foreach (var (field, gl) in new[] { ("principalGlCode", dto.PrincipalGlCode), ("interestPayableGlCode", dto.InterestPayableGlCode),
                     ("interestExpenseGlCode", dto.InterestExpenseGlCode), ("feesPayableGlCode", dto.FeesPayableGlCode) })
            if (Blank(gl) is { } g && !await db.Set<GlAccount>().AnyAsync(a => a.AccountCode == g && a.IsActive && a.IsPostingAllowed, cancellationToken))
                Err(field, $"GL account {g} was not found or does not take postings.");
        if (code.Length > 0 && await db.Set<TrsBank>().AnyAsync(b => b.BankCode == code && b.BankId != bankId, cancellationToken))
            Err("bankCode", "Another bank has this code.");
        if (swift is not null && await db.Set<TrsBank>().AnyAsync(b => b.SwiftBic == swift && b.BankId != bankId, cancellationToken))
            Err("swiftBic", "Another bank has this SWIFT code.");
        if (!dto.IsWorkingWith && bankId is long bid && (await db.Set<TrsBankAccount>().AnyAsync(a => a.BankId == bid && a.IsActive, cancellationToken)
                || await db.Set<TrsCreditFacility>().AnyAsync(f => f.BankId == bid && f.FacilityStatus != "CLOSED", cancellationToken)))
            Err("isWorkingWith", "This bank has our active accounts or open facilities: we work with it.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        TrsBank bank;
        if (bankId is long id)
            bank = await db.Set<TrsBank>().SingleOrDefaultAsync(b => b.BankId == id, cancellationToken) ?? throw new NotFoundException($"Bank {id} was not found.");
        else
        {
            bank = new TrsBank { CompanyId = 1 };
            db.Set<TrsBank>().Add(bank);
        }
        bank.BankCode = code;
        bank.BankNameEn = nameEn;
        bank.BankNameAr = nameAr;
        bank.CbeCode = Blank(dto.CbeCode);
        bank.SwiftBic = swift;
        bank.FraRegistrationNo = Blank(dto.FraRegistrationNo);
        bank.RelationshipManagerName = Blank(dto.RelationshipManagerName);
        bank.RelationshipManagerEmail = Blank(dto.RelationshipManagerEmail);
        bank.RelationshipManagerPhone = Blank(dto.RelationshipManagerPhone);
        bank.KycStatus = dto.KycStatus;
        bank.KycReviewDate = dto.KycReviewDate;
        bank.KycExpiryDate = dto.KycExpiryDate;
        bank.IsActive = dto.IsActive;
        bank.IsWorkingWith = dto.IsWorkingWith;
        bank.RateTypeCode = dto.RateTypeCode;
        bank.RateIndexId = dto.RateTypeCode == "FLOATING" ? dto.RateIndexId : null;
        bank.MarginPct = dto.RateTypeCode == "FLOATING" ? dto.MarginPct : null;
        bank.FixedRatePct = dto.RateTypeCode == "FIXED" ? dto.FixedRatePct : null;
        bank.InterestDayBasisCode = dto.InterestDayBasisCode;
        bank.InterestPaymentCode = dto.InterestPaymentCode;
        bank.PrincipalGlCode = Blank(dto.PrincipalGlCode);
        bank.InterestPayableGlCode = Blank(dto.InterestPayableGlCode);
        bank.InterestExpenseGlCode = Blank(dto.InterestExpenseGlCode);
        bank.FeesPayableGlCode = Blank(dto.FeesPayableGlCode);
        await db.SaveChangesAsync(cancellationToken);
        return bank.BankId;
    }

    // ---------------------------------------------------------------- current accounts

    public async Task<long> SaveAccountAsync(long bankId, long? accountId, TrsBankAccountFormDto dto, CancellationToken cancellationToken)
    {
        var bank = await db.Set<TrsBank>().AsNoTracking().SingleOrDefaultAsync(b => b.BankId == bankId, cancellationToken)
            ?? throw new NotFoundException($"Bank {bankId} was not found.");
        if (!bank.IsWorkingWith && accountId is null) throw new BusinessRuleException("We don't work with this bank yet: switch on We work with this bank in Edit Bank first.");
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var no = dto.AccountNo?.Trim() ?? "";
        var currency = dto.CurrencyCode?.Trim().ToUpperInvariant() ?? "";
        var type = dto.AccountTypeCode?.Trim().ToUpperInvariant() ?? "";
        var gl = Blank(dto.ErpAccountCode);
        if (no.Length == 0) Err("accountNo", "Enter the account number.");
        if (currency.Length != 3) Err("currencyCode", "Enter the 3-letter currency code.");
        if (type.Length == 0) Err("accountTypeCode", "Choose the account type.");
        if (gl is null) Err("erpAccountCode", "Choose the GL account of this current account.");
        else if (!await db.Set<GlAccount>().AnyAsync(a => a.AccountCode == gl && a.IsActive && a.IsPostingAllowed, cancellationToken))
            Err("erpAccountCode", $"GL account {gl} was not found or does not take postings.");
        if (no.Length > 0 && await db.Set<TrsBankAccount>().AnyAsync(a => a.BankId == bankId && a.AccountNo == no && a.AccountId != accountId, cancellationToken))
            Err("accountNo", "This bank already has an account with this number.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        TrsBankAccount account;
        if (accountId is long id)
            account = await db.Set<TrsBankAccount>().SingleOrDefaultAsync(a => a.AccountId == id && a.BankId == bankId, cancellationToken)
                ?? throw new NotFoundException($"Account {id} was not found.");
        else
        {
            var reference = $"{bank.BankCode}-{no}";
            if (reference.Length > 50) reference = reference[..50];
            if (await db.Set<TrsBankAccount>().AnyAsync(a => a.AccountRef == reference, cancellationToken))
                throw new BusinessValidationException(new Dictionary<string, string[]> { ["accountNo"] = [$"Account reference {reference} is already used."] });
            account = new TrsBankAccount { CompanyId = bank.CompanyId, BankId = bankId, AccountRef = reference };
            db.Set<TrsBankAccount>().Add(account);
        }
        account.AccountNo = no;
        account.Iban = Blank(dto.Iban)?.Replace(" ", "").ToUpperInvariant();
        account.CurrencyCode = currency;
        account.AccountTypeCode = type;
        account.ErpAccountCode = gl;
        account.PurposeEn = Blank(dto.PurposeEn);
        account.OpeningDate = dto.OpeningDate;
        account.IsActive = dto.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return account.AccountId;
    }

    // ---------------------------------------------------------------- GL accounts of a new bank

    /// <summary>
    /// The four GL accounts of a bank (agreed with Ahmed, 10-11 Dec 2026), each under its parent and copied from an account already there. The
    /// accrued facility fees payable account takes the same two last digits plus 40 (210111 interest payable, 210151 fees payable).
    /// </summary>
    private static readonly (string Parent, string Prefix, int Add, string Field, Func<string, string> En, Func<string, string> Ar)[] BankGl =
    [
        ("220000", "2201", 0, "principal", n => $"Bank Loan - {n} - Principal", n => $"قرض بنكي - {n} - أصل القرض"),
        ("210000", "2101", 0, "payable", n => $"Accrued Interest Payable - {n}", n => $"فوائد مستحقة الدفع - {n}"),
        ("510000", "5101", 0, "expense", n => $"Interest Expense - {n}", n => $"مصروف فوائد - {n}"),
        ("210000", "2101", 40, "fees", n => $"Accrued Facility Fees Payable - {n}", n => $"رسوم تسهيلات مستحقة الدفع - {n}"),
    ];

    private static string GlCode((string Parent, string Prefix, int Add, string Field, Func<string, string> En, Func<string, string> Ar) g, int suffix) =>
        g.Prefix + (suffix + g.Add).ToString("00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Creates the bank's GL accounts with the same two last digits (220111, 210111, 510111, 210151; then 12, 13 and so on, from 11), each
    /// copied from the first account under its parent (type, balance side, statement class and flags), and links them to the bank.
    /// </summary>
    public async Task<IReadOnlyList<string>> CreateGlAccountsAsync(long bankId, TrsCreateBankGlDto dto, CancellationToken cancellationToken)
    {
        var bank = await db.Set<TrsBank>().SingleOrDefaultAsync(b => b.BankId == bankId, cancellationToken)
            ?? throw new NotFoundException($"Bank {bankId} was not found.");
        var name = dto.NameInGl?.Trim() ?? "";
        if (name.Length == 0)
            throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = ["Enter the bank's name as it should appear in the GL accounts."] });
        if (bank.PrincipalGlCode is not null || bank.InterestPayableGlCode is not null || bank.InterestExpenseGlCode is not null)
            throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = ["This bank already has its GL accounts."] });

        var parents = BankGl.Select(x => x.Parent).Distinct().ToList();
        var parentRows = await db.Set<GlAccount>().AsNoTracking().Where(a => parents.Contains(a.AccountCode)).ToListAsync(cancellationToken);
        var templates = new Dictionary<string, GlAccount>();
        foreach (var g in BankGl.DistinctBy(x => x.Parent))
        {
            var parent = parentRows.FirstOrDefault(a => a.AccountCode == g.Parent)
                ?? throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = [$"GL account {g.Parent} was not found."] });
            templates[g.Parent] = await db.Set<GlAccount>().AsNoTracking()
                .Where(a => a.ParentAccountId == parent.AccountId && a.IsPostingAllowed && !a.IsSummary).OrderBy(a => a.AccountCode).FirstOrDefaultAsync(cancellationToken)
                ?? throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = [$"GL account {g.Parent} has no account under it to copy."] });
        }
        var coaId = templates.Values.First().CoaId;
        var coa = await db.Set<GlCoaStructure>().AsNoTracking().SingleAsync(x => x.CoaId == coaId, cancellationToken);
        var segment = await db.Set<GlCoaSegment>().AsNoTracking().SingleAsync(x => x.CoaId == coaId && x.SegmentNum == coa.AccountSegmentNum, cancellationToken);
        var taken = (await db.Set<GlAccount>().AsNoTracking().Where(a => a.CoaId == coaId && a.AccountCode.Length == 6)
            .Select(a => a.AccountCode).ToListAsync(cancellationToken)).ToHashSet();
        var free = Enumerable.Range(11, 39).Where(n => BankGl.All(g => !taken.Contains(GlCode(g, n)))).ToList();
        var suffix = free.Count > 0 ? free[0] : throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = ["No free account codes are left under 2201, 2101 and 5101."] });

        var created = new List<string>();
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var g in BankGl)
            {
                var t = templates[g.Parent];
                // the segment value sits where the copied account's value sits (as setup-bank-gl-accounts.sql does)
                var parentValue = await (from v in db.Set<GlCoaSegmentValue>().AsNoTracking()
                                         join pv in db.Set<GlCoaSegmentValue>() on v.ParentValueId equals pv.SegmentValueId
                                         where v.SegmentValueId == t.AccountSegmentValueId
                                         select pv.ValueCode).FirstOrDefaultAsync(cancellationToken);
                var code = GlCode(g, suffix);
                var en = g.En(name);
                var ar = g.Ar(bank.BankNameAr);
                var start = t.EffectiveStartDate;
                var sort = long.Parse(code[2..], System.Globalization.CultureInfo.InvariantCulture);
                static string Yn(bool b) => b ? "Y" : "N";
                await coaSetup.SaveSegmentValueAsync(new GlCoaSetup.SegmentValueInput(
                    coa.CoaCode, segment.SegmentCode, code, en, ar, null, parentValue, "N", "Y", "Y", start, null, sort, null, null, null, null), cancellationToken);
                await coaSetup.SaveAccountAsync(new GlCoaSetup.AccountInput(
                    coa.CoaCode, code, en, ar, null, g.Parent, code, t.AccountType, t.NormalBalance, t.FinancialStatementClass, t.CashFlowClass, "N", "Y",
                    Yn(t.IsControlAccount), Yn(t.IsReconciliation), Yn(t.IsBranchRequired), Yn(t.IsCostCenterRequired), Yn(t.IsBusinessLineRequired),
                    Yn(t.IsManualJournalAllowed), Yn(t.IsSubledgerPostingAllowed), Yn(t.IsCurrencyRevaluation), "N", "Y", start, null, sort), cancellationToken);
                created.Add($"{code} {en}");
                switch (g.Field)
                {
                    case "principal": bank.PrincipalGlCode = code; break;
                    case "payable": bank.InterestPayableGlCode = code; break;
                    case "fees": bank.FeesPayableGlCode = code; break;
                    default: bank.InterestExpenseGlCode = code; break;
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (ApexProcessException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            db.DiscardChanges();
            throw new BusinessValidationException(new Dictionary<string, string[]> { ["nameInGl"] = [ex.Message] });
        }
        return created;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
