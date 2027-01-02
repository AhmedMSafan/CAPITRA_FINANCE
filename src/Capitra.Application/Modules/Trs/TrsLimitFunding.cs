using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>A tranche of a limit a payment can take from: received money not used yet.</summary>
public sealed record TrsLimitTrancheOptionDto(long TrancheId, string TrancheName, DateOnly? ReceivedDate, decimal Amount, decimal Available);

/// <summary>
/// A bank limit a payment can come from (agreed with Ahmed, 19 Dec 2026): its account (every payment goes out of it), what is left on its tranches,
/// and the business line's share. LineText is the share in words ("Consumer Finance 20% · 5,000,000 left"); LineAvailable is null when the limit
/// has no business-line rules (open to every product). LineBreachCode: BLOCK or OVERRIDE (Needs approval) when the payment goes above the share.
/// Unavailable says why the limit cannot pay at all.
/// </summary>
public sealed record TrsLimitOptionDto(
    long FacilityId, string FacilityRef, long BankId, string BankName, long? AccountId, string? AccountNo, string? AccountName, decimal AccountBalance,
    string? AccountGlCode, decimal Available, string? LineText, decimal? LineAvailable, string? LineBreachCode, string? Unavailable,
    IReadOnlyList<TrsLimitTrancheOptionDto> Tranches, string? LineName = null, decimal ApprovedLimit = 0, decimal LimitUsed = 0,
    IReadOnlyList<TrsLimitLineShareDto>? Shares = null);

/// <summary>
/// A business line's share of a limit, as the payment screen shows it (Ahmed, 28 Dec 2026): its percent of the approved limit, what that allows,
/// what the line used and what is available. IsThis marks the payment's own line; OTHER is what the rules leave for the other lines.
/// </summary>
public sealed record TrsLimitLineShareDto(string BusinessLineCode, string BusinessLineName, decimal Pct, decimal Allowed, decimal Used, decimal Available,
    bool IsThis, decimal AboveShare = 0, bool IsCappedByLimit = false, decimal UsedByOthers = 0, string? UsedByOthersNames = null);

/// <summary>What a payment takes from one tranche of the limit.</summary>
public sealed record TrsLimitSplitDto(long TrancheId, decimal Amount);

/// <summary>The checks passed: the limit, the split, and whether the payment goes above a business-line rule set to Needs approval.</summary>
public sealed record TrsLimitCheckResult(TrsLimitOptionDto Limit, IReadOnlyList<TrsLimitSplitDto> Splits, bool NeedsApproval, decimal ShareAmount,
    decimal UsedBefore, string? ApprovalReason);

/// <summary>
/// Payments from bank limits (agreed with Ahmed, 19 Dec 2026), shared by Consumer Finance and Factoring. A payment from a limit goes out of the
/// limit's account and takes from its tranches, oldest first unless the user changes the split. It is checked against each tranche, the limit, the
/// business line's share and the account balance. The share: a limit with no business-line rules is open to every product; on a limit with rules a
/// product with its own rule gets that percent of the approved limit, and a product without one gets what the rules leave (100% less their sum),
/// blocked above it. Above a rule set to Block the payment is refused; above one set to Needs approval it waits for approval ("Going above a rule").
/// What each payment takes is kept in TRS_LIMIT_USAGES: RESERVED when chosen, USED when paid, RELEASED when the source changes. Own capital is not
/// checked here.
/// </summary>
public sealed class TrsLimitFunding(ICapitraDbContext db, IClock clock)
{
    public const string OverrideApproval = "TRS_OVERRIDE";
    private const decimal Tolerance = 0.005m;

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>
    /// The limits in the currency, for a payment of a business line: approved and active limits with an account, what is left on each tranche
    /// and the line's share. What the payment itself holds (its loan or disbursement) is left out.
    /// </summary>
    public async Task<List<TrsLimitOptionDto>> OptionsAsync(string currencyCode, string businessLine, long? loanId, long? disbursementId,
        CancellationToken ct, long? onlyFacilityId = null, long? portfolioId = null)
    {
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking()
            .Where(x => x.FacilityStatus != "CLOSED" && x.CurrencyCode == currencyCode && (onlyFacilityId == null || x.FacilityId == onlyFacilityId))
            .OrderBy(x => x.FacilityRef).ToListAsync(ct);
        if (facilities.Count == 0) return [];
        var ids = facilities.Select(x => x.FacilityId).ToList();
        var banks = await db.Set<TrsBank>().AsNoTracking().ToDictionaryAsync(x => x.BankId, x => x.BankNameEn, ct);
        var accountIds = facilities.Where(x => x.PaymentAccountId is not null).Select(x => x.PaymentAccountId!.Value).ToList();
        var accounts = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => accountIds.Contains(x.AccountId)).ToDictionaryAsync(x => x.AccountId, ct);
        var tranches = await db.Set<TrsFacilityTranche>().AsNoTracking().Where(x => ids.Contains(x.FacilityId) && x.StatusCode == "ACTIVE")
            .OrderBy(x => x.ReleasedDate).ThenBy(x => x.TrancheId).ToListAsync(ct);
        var usages = await db.Set<TrsLimitUsage>().AsNoTracking()
            .Where(x => ids.Contains(x.FacilityId) && x.StatusCode != "RELEASED")
            .Where(x => loanId == null || x.LoanId == null || x.LoanId != loanId)
            .Where(x => disbursementId == null || x.DisbursementId == null || x.DisbursementId != disbursementId)
            .Where(x => portfolioId == null || x.PortfolioId == null || x.PortfolioId != portfolioId)
            .Select(x => new { x.FacilityId, x.TrancheId, x.BusinessLineCode, x.Amount }).ToListAsync(ct);
        var rules = await db.Set<TrsBankRule>().AsNoTracking()
            .Where(x => x.FacilityId != null && ids.Contains(x.FacilityId.Value) && x.StatusCode == "ACTIVE").ToListAsync(ct);
        var lineNames = await db.Set<AdmLkpBusinessLine>().AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.NameEn, ct);
        var lineName = lineNames.GetValueOrDefault(businessLine) ?? TrsLimitsService.LineLabel(businessLine);

        var result = new List<TrsLimitOptionDto>();
        foreach (var f in facilities)
        {
            var rows = tranches.Where(t => t.FacilityId == f.FacilityId).Select(t => new TrsLimitTrancheOptionDto(t.TrancheId, t.TrancheName, t.ReleasedDate,
                t.TrancheAmount, Math.Max(0, t.TrancheAmount - usages.Where(u => u.TrancheId == t.TrancheId).Sum(u => u.Amount)))).ToList();
            var available = rows.Sum(x => x.Available);
            var account = f.PaymentAccountId is long aid ? accounts.GetValueOrDefault(aid) : null;
            var (pct, breach) = LineShare(TrsLimitsService.LineRulesOf(rules, f.FacilityId), businessLine);
            string? lineText = null;
            decimal? lineAvailable = null;
            if (pct is decimal p)
            {
                var share = Money.Round(f.ApprovedLimit * p / 100, 2);
                var used = usages.Where(u => u.FacilityId == f.FacilityId && u.BusinessLineCode == businessLine).Sum(u => u.Amount);
                lineAvailable = Math.Max(0, share - used);
                // in our terms (Ahmed, 20 Dec 2026): the business line's limit, a percent of the bank limit, and what is left of it
                lineText = p == 0 ? $"Not for {lineName}" : $"{p.ToString("0.##", CultureInfo.InvariantCulture)}% of the limit = {N(share)} · {N(lineAvailable.Value)} left";
            }
            string? unavailable = f.FacilityStatus != "ACTIVE" ? $"The limit is {f.FacilityStatus.Replace('_', ' ').ToLowerInvariant()}."
                : f.ApprovalStatusCode != "APPROVED" ? "The limit is waiting for approval."
                : account is null ? "The limit has no account to pay from. Set it in Treasury › Banks."
                : !account.IsActive ? $"Its account {account.AccountNo} is not active."
                : rows.Count == 0 ? "No tranche is received yet."
                : available <= 0 ? "Nothing is left on its tranches."
                : pct == 0 ? $"This limit is not for {lineName}."
                : lineAvailable == 0 && breach == "BLOCK" ? $"Nothing is left of the {lineName} limit."
                : null;
            result.Add(new TrsLimitOptionDto(f.FacilityId, f.FacilityRef, f.BankId, banks.GetValueOrDefault(f.BankId) ?? $"Bank {f.BankId}", account?.AccountId,
                account?.AccountNo, account?.PurposeEn, account?.CurrentBalance ?? 0, account?.ErpAccountCode?.Trim(), available, lineText, lineAvailable,
                pct is null ? null : breach, unavailable, rows, lineName, f.ApprovedLimit,
                usages.Where(u => u.FacilityId == f.FacilityId).Sum(u => u.Amount), Shares(f, TrsLimitsService.LineRulesOf(rules, f.FacilityId))));
        }
        return result;

        // every business line's share of the limit (28 Dec 2026): the rules' lines, then what they leave for the others
        List<TrsLimitLineShareDto> Shares(TrsCreditFacility f, IReadOnlyList<TrsLineRuleFormDto> lineRules)
        {
            var list = new List<TrsLimitLineShareDto>();
            if (lineRules.Count == 0) return list;
            var mine = usages.Where(u => u.FacilityId == f.FacilityId).ToList();
            // what a line used above its share is shown as used on the other lines' shares (Ahmed, 29 Dec 2026), so the lines add up to the limit's
            // used; no line has more available than the limit has left
            var limitLeft = Math.Max(0, f.ApprovedLimit - mine.Sum(u => u.Amount));
            var lines = lineRules.Select(r => (Code: r.BusinessLineCode, Name: lineNames.GetValueOrDefault(r.BusinessLineCode) ?? TrsLimitsService.LineLabel(r.BusinessLineCode),
                r.Pct, IsThis: r.BusinessLineCode == businessLine, Used: mine.Where(u => u.BusinessLineCode == r.BusinessLineCode).Sum(u => u.Amount))).ToList();
            var rest = Math.Max(0, 100 - lineRules.Sum(r => r.Pct));
            if (rest > 0)
                lines.Add(("OTHER", "Other business lines", rest, lineRules.All(r => r.BusinessLineCode != businessLine),
                    mine.Where(u => !lineRules.Any(r => r.BusinessLineCode == u.BusinessLineCode)).Sum(u => u.Amount)));
            var allowed = lines.Select(l => Money.Round(f.ApprovedLimit * l.Pct / 100, 2)).ToList();
            var own = lines.Select((l, k) => Math.Min(l.Used, allowed[k])).ToList();
            var lent = new decimal[lines.Count];
            var lentTo = lines.Select(_ => new List<string>()).ToList();
            for (var k = 0; k < lines.Count; k++)
            {
                var excess = lines[k].Used - allowed[k];
                for (var m = 0; m < lines.Count && excess > 0; m++)
                {
                    if (m == k) continue;
                    var room = allowed[m] - own[m] - lent[m];
                    if (room <= 0) continue;
                    var take = Math.Min(room, excess);
                    lent[m] += take;
                    lentTo[m].Add(lines[k].Name);
                    excess -= take;
                }
            }
            for (var k = 0; k < lines.Count; k++)
            {
                var shown = own[k] + lent[k];
                var free = Math.Max(0, allowed[k] - shown);
                list.Add(new(lines[k].Code, lines[k].Name, lines[k].Pct, allowed[k], shown, Math.Min(free, limitLeft), lines[k].IsThis,
                    Math.Max(0, lines[k].Used - allowed[k]), free > limitLeft, lent[k], lent[k] > 0 ? string.Join(", ", lentTo[k].Distinct()) : null));
            }
            return list;
        }
    }

    /// <summary>
    /// A business line's share of a limit: null when the limit has no business-line rules (open to every product); its own rule's percent and
    /// breach action; else what the rules leave, blocked above it.
    /// </summary>
    public static (decimal? Pct, string? Breach) LineShare(IReadOnlyList<TrsLineRuleFormDto> rules, string businessLine)
    {
        if (rules.Count == 0) return (null, null);
        var own = rules.FirstOrDefault(r => r.BusinessLineCode == businessLine);
        return own is not null ? (own.Pct, own.BreachActionCode) : (Math.Max(0, 100 - rules.Sum(r => r.Pct)), "BLOCK");
    }

    /// <summary>The split the screen proposes: the oldest tranche first, then the next, until the amount is covered.</summary>
    public static List<TrsLimitSplitDto> Propose(TrsLimitOptionDto limit, decimal amount)
    {
        var left = amount;
        var result = new List<TrsLimitSplitDto>();
        foreach (var t in limit.Tranches.Where(x => x.Available > 0))
        {
            if (left <= 0) break;
            var take = Math.Min(t.Available, left);
            result.Add(new TrsLimitSplitDto(t.TrancheId, take));
            left -= take;
        }
        return result;
    }

    /// <summary>
    /// Checks a payment from a limit: the limit can pay, the split adds up to the amount and stays within each tranche, the account has the money,
    /// and the business line's share. Refuses a Block breach; reports a Needs approval breach. No split: the proposed one.
    /// </summary>
    public async Task<TrsLimitCheckResult> CheckAsync(long facilityId, IReadOnlyList<TrsLimitSplitDto>? splits, decimal amount, string currencyCode,
        string businessLine, long? loanId, long? disbursementId, CancellationToken ct, long? portfolioId = null)
    {
        var limit = (await OptionsAsync(currencyCode, businessLine, loanId, disbursementId, ct, facilityId, portfolioId)).FirstOrDefault()
            ?? throw BusinessValidationException.For("sources", "The bank limit was not found in this currency.");
        if (limit.Unavailable is { } why) throw BusinessValidationException.For("sources", $"{limit.FacilityRef} cannot pay. {why}");
        var lines = (splits is null || splits.Count == 0 ? Propose(limit, amount) : splits.ToList())
            .GroupBy(x => x.TrancheId).Select(g => new TrsLimitSplitDto(g.Key, Money.Round(g.Sum(x => x.Amount), 3))).Where(x => x.Amount != 0).ToList();
        if (lines.Any(x => x.Amount < 0)) throw BusinessValidationException.For("sources", "A tranche amount cannot be negative.");
        var total = lines.Sum(x => x.Amount);
        if (Math.Abs(total - amount) > Tolerance)
            throw BusinessValidationException.For("sources", total < amount && limit.Available + Tolerance < amount
                ? $"{limit.FacilityRef} has {N(limit.Available)} left on its tranches; not enough to pay {N(amount)}."
                : $"The tranches add up to {N(total)}; they must add up to {N(amount)}.");
        foreach (var l in lines)
        {
            var t = limit.Tranches.FirstOrDefault(x => x.TrancheId == l.TrancheId)
                ?? throw BusinessValidationException.For("sources", "A chosen tranche is not an active tranche of this limit.");
            if (l.Amount > t.Available + Tolerance)
                throw BusinessValidationException.For("sources", $"{t.TrancheName} has {N(t.Available)} left; not {N(l.Amount)}.");
        }
        if (limit.AccountBalance + Tolerance < amount)
            throw BusinessValidationException.For("sources", $"The limit's account {limit.AccountNo} has {N(limit.AccountBalance)}; not enough to pay {N(amount)}.");

        if (limit.LineAvailable is not decimal left || amount <= left + Tolerance)
            return new TrsLimitCheckResult(limit, lines, false, 0, 0, null);
        var f = await db.Set<TrsCreditFacility>().AsNoTracking().FirstAsync(x => x.FacilityId == facilityId, ct);
        var rules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.FacilityId == facilityId && x.StatusCode == "ACTIVE").ToListAsync(ct);
        var (pct, _) = LineShare(TrsLimitsService.LineRulesOf(rules, facilityId), businessLine);
        var share = Money.Round(f.ApprovedLimit * (pct ?? 100) / 100, 2);
        var usedBefore = Math.Max(0, share - left);
        var text = $"{limit.LineName} limit {N(share)}, used {N(usedBefore)}; this payment {N(amount)} takes it to {N(usedBefore + amount)}.";
        if (limit.LineBreachCode != "OVERRIDE")
            throw BusinessValidationException.For("sources", pct == 0 ? $"{limit.FacilityRef} is not for {limit.LineName}."
                : $"This payment goes above the {limit.LineName} limit of {limit.FacilityRef}; the rule does not allow it. {text}");
        return new TrsLimitCheckResult(limit, lines, true, share, usedBefore, text);
    }

    /// <summary>Holds what the payment takes: one RESERVED usage per tranche.</summary>
    public async Task ReserveAsync(TrsLimitCheckResult check, string businessLine, long? loanId, long? disbursementId, string reference, CancellationToken ct,
        long? portfolioId = null)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow);
        foreach (var s in check.Splits)
            db.Set<TrsLimitUsage>().Add(new TrsLimitUsage
            {
                FacilityId = check.Limit.FacilityId, TrancheId = s.TrancheId, BusinessLineCode = businessLine, Amount = s.Amount, StatusCode = "RESERVED",
                UsageDate = today, LoanId = loanId, DisbursementId = disbursementId, PortfolioId = portfolioId, Reference = reference.Length > 60 ? reference[..60] : reference,
            });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Gives back what a payment held: its RESERVED usages become RELEASED.</summary>
    public async Task ReleaseAsync(long? loanId, long? disbursementId, CancellationToken ct, long? portfolioId = null)
    {
        foreach (var u in await db.Set<TrsLimitUsage>().Where(x => x.StatusCode == "RESERVED"
                     && ((loanId != null && x.LoanId == loanId) || (disbursementId != null && x.DisbursementId == disbursementId)
                         || (portfolioId != null && x.PortfolioId == portfolioId))).ToListAsync(ct))
            u.StatusCode = "RELEASED";
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The payment is made: its RESERVED usages become USED, with the GL transaction set.</summary>
    public async Task UseAsync(long? loanId, long? disbursementId, string glTranSetId, CancellationToken ct, long? portfolioId = null)
    {
        foreach (var u in await db.Set<TrsLimitUsage>().Where(x => x.StatusCode == "RESERVED"
                     && ((loanId != null && x.LoanId == loanId) || (disbursementId != null && x.DisbursementId == disbursementId)
                         || (portfolioId != null && x.PortfolioId == portfolioId))).ToListAsync(ct))
        {
            u.StatusCode = "USED";
            u.GlTranSetId = glTranSetId;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>What a payment holds now, by tranche (its RESERVED usages).</summary>
    public async Task<List<TrsLimitSplitDto>> HeldAsync(long? loanId, long? disbursementId, CancellationToken ct, long? portfolioId = null) =>
        await db.Set<TrsLimitUsage>().AsNoTracking().Where(x => x.StatusCode == "RESERVED"
                && ((loanId != null && x.LoanId == loanId) || (disbursementId != null && x.DisbursementId == disbursementId)
                    || (portfolioId != null && x.PortfolioId == portfolioId)))
            .OrderBy(x => x.UsageId).Select(x => new TrsLimitSplitDto(x.TrancheId, x.Amount)).ToListAsync(ct);

    /// <summary>The same split: the same tranches and amounts.</summary>
    public static bool SameSplit(IReadOnlyList<TrsLimitSplitDto> a, IReadOnlyList<TrsLimitSplitDto> b) =>
        a.Count == b.Count && a.All(x => b.Any(y => y.TrancheId == x.TrancheId && Math.Abs(y.Amount - x.Amount) <= Tolerance));
}
