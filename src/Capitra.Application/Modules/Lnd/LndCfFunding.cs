using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The source chosen at Supplier payment: our own funds (OWN_FUNDS, one of our current accounts) or a bank limit (BANK, the limit and what each
/// of its tranches gives; no split: the proposed one, oldest tranche first), and the amount.
/// </summary>
public sealed record LndCfFundingLineDto(string? SourceTypeCode, long? AccountId, decimal Amount, long? FacilityId = null,
    IReadOnlyList<TrsLimitSplitDto>? Splits = null);

/// <summary>One of our active current accounts in the finance's currency: its description (purpose), balance and GL account.</summary>
public sealed record LndCfFundingAccountDto(long AccountId, long BankId, string BankName, string AccountNo, string? Purpose, decimal Balance, string? GlCode,
    string? GlName);

/// <summary>What a tranche gives to the payment.</summary>
public sealed record LndCfFundingSplitDto(long TrancheId, string TrancheName, decimal Amount);

/// <summary>
/// A saved source: our own funds or a bank limit, its amount, the account that pays it, the limit and its tranches, the approval of going above a
/// rule (ApprovalStatus PENDING with ApprovalWith, APPROVED or REJECTED) and, once paid, the GL transaction set.
/// </summary>
public sealed record LndCfFundingPaidDto(string SourceTypeCode, decimal Amount, string StatusCode, long? AccountId, string? BankName, string? AccountNo,
    string? Purpose, string? GlTranSetId, long? FacilityId = null, string? FacilityRef = null, IReadOnlyList<LndCfFundingSplitDto>? Splits = null,
    string? ApprovalStatus = null, string? ApprovalWith = null, string? ApprovalReason = null);

/// <summary>
/// The supplier payment's source of funds: our accounts and the bank limits to choose from, what was chosen, and the default choice (Consumer
/// finance settings). Status NONE, RESERVED (chosen) or EXECUTED (paid).
/// </summary>
public sealed record LndCfFundingDto(string CurrencyCode, IReadOnlyList<LndCfFundingAccountDto> Accounts, IReadOnlyList<LndCfFundingPaidDto> Lines, string Status,
    string DefaultSource = LndCfFundingService.OwnFunds, IReadOnlyList<TrsLimitOptionDto>? Limits = null, string? BusinessLine = null);

/// <summary>
/// Consumer finance Supplier payment funding (agreed with Ahmed, 13 Dec 2026, sof-preview; bank limits 19 Dec 2026): our own funds, paid from one
/// of our current accounts with no limit checks, or a bank limit, paid from the limit's account and taken from its tranches (oldest first unless
/// changed), checked against each tranche, the limit, the business line's share and the account balance (TrsLimitFunding). Above a business-line
/// rule set to Needs approval the source is saved and waits for approval ("Going above a rule"); Accept again once it is approved. Paying the
/// supplier posts CF_SUPPLIER_PAYMENT once: the payable settled and the commission earned, the net credited to the account's GL; the account's own
/// balance goes down and the limit's usage becomes USED.
/// </summary>
public sealed class LndCfFundingService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, ProductActionPosting posting, TrsLimitFunding limits,
    IServiceProvider services, IModuleSettings settings)
{
    // taken when needed: the approvals start workflows, and the workflow engine runs this finance's steps (no circular dependency)
    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public const string OwnFunds = "OWN_FUNDS";
    public const string FromBanks = "BANK";
    private const decimal Tolerance = 0.005m;
    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    public async Task<LndCfFundingDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        return await GetAsync(loan, ct);
    }

    private async Task<string> LineOfAsync(LndLoan loan, CancellationToken ct) =>
        (await TrsFundingProfiles.LoadLoansAsync(db, [loan.LoanId], ct)).GetValueOrDefault(loan.LoanId)?.BusinessLine ?? "CONSUMER_FINANCE";

    public async Task<LndCfFundingDto> GetAsync(LndLoan loan, CancellationToken ct)
    {
        var accounts = await AccountsAsync(loan.CurrencyCode, null, ct);
        var fundings = await db.Set<LndCfFunding>().AsNoTracking()
            .Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).OrderBy(x => x.FundingId).ToListAsync(ct);
        var ids = fundings.Where(x => x.PaidFromAccountId is not null).Select(x => x.PaidFromAccountId!.Value).ToList();
        var used = ids.Count == 0 ? [] : await AccountsAsync(null, ids, ct);
        var usages = await db.Set<TrsLimitUsage>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && x.StatusCode != "RELEASED")
            .OrderBy(x => x.UsageId).ToListAsync(ct);
        var trancheIds = usages.Select(x => x.TrancheId).ToList();
        var trancheNames = await db.Set<TrsFacilityTranche>().AsNoTracking().Where(x => trancheIds.Contains(x.TrancheId))
            .ToDictionaryAsync(x => x.TrancheId, x => x.TrancheName, ct);
        var facilityIds = fundings.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToList();
        var facilityRefs = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId))
            .ToDictionaryAsync(x => x.FacilityId, x => x.FacilityRef, ct);
        var overrides = await db.Set<TrsLimitOverride>().AsNoTracking().Where(x => x.LoanId == loan.LoanId).OrderByDescending(x => x.OverrideId).ToListAsync(ct);
        var lines = new List<LndCfFundingPaidDto>();
        foreach (var f in fundings)
        {
            var a = used.FirstOrDefault(x => x.AccountId == f.PaidFromAccountId);
            var bank = f.SourceTypeCode == FromBanks;
            var ov = bank && f.IsOverrideRequired ? overrides.FirstOrDefault(x => x.FacilityId == f.FacilityId && x.StatusCode != "WITHDRAWN") : null;
            var with = ov?.StatusCode == "PENDING" ? (await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, ov.OverrideId, ct))?.With : null;
            lines.Add(new LndCfFundingPaidDto(bank ? FromBanks : OwnFunds, f.FundedAmount, f.StatusCode, a?.AccountId, a?.BankName, a?.AccountNo, a?.Purpose,
                f.GlTranSetId, f.FacilityId, f.FacilityId is long fid ? facilityRefs.GetValueOrDefault(fid) : null,
                bank ? usages.Select(u => new LndCfFundingSplitDto(u.TrancheId, trancheNames.GetValueOrDefault(u.TrancheId) ?? $"Tranche {u.TrancheId}", u.Amount)).ToList() : null,
                ov?.StatusCode, with, ov is null ? null : $"Limit {ov.ShareAmount:N2}, used {ov.UsedBefore:N2}, this payment {ov.Amount:N2}."));
        }
        var status = fundings.Any(x => x.StatusCode == "EXECUTED") ? "EXECUTED" : fundings.Count > 0 ? "RESERVED" : "NONE";
        var line = await LineOfAsync(loan, ct);
        var limitOptions = status == "EXECUTED" ? new List<TrsLimitOptionDto>() : await limits.OptionsAsync(loan.CurrencyCode, line, loan.LoanId, null, ct);
        var defaultSource = (await settings.TextAsync(ModuleSettingCatalog.Codes.LndCfDefaultSource, ct)) == FromBanks ? FromBanks : OwnFunds;
        return new LndCfFundingDto(loan.CurrencyCode, accounts, lines, status, defaultSource, limitOptions, line);
    }

    private async Task<List<LndCfFundingAccountDto>> AccountsAsync(string? currencyCode, List<long>? ids, CancellationToken ct)
    {
        var q = from a in db.Set<TrsBankAccount>().AsNoTracking()
                join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                select new { a, b.BankNameEn };
        q = ids is null ? q.Where(x => x.a.IsActive && x.a.CurrencyCode == currencyCode) : q.Where(x => ids.Contains(x.a.AccountId));
        var rows = await q.OrderBy(x => x.BankNameEn).ThenBy(x => x.a.AccountNo).ToListAsync(ct);
        var codes = rows.Where(x => x.a.ErpAccountCode != null).Select(x => x.a.ErpAccountCode!.Trim()).Distinct().ToList();
        var names = (await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode)).Select(x => new { x.AccountCode, x.AccountNameEn })
            .ToListAsync(ct)).GroupBy(x => x.AccountCode).ToDictionary(g => g.Key, g => g.First().AccountNameEn);
        return [.. rows.Select(x => new LndCfFundingAccountDto(x.a.AccountId, x.a.BankId, x.BankNameEn, x.a.AccountNo, x.a.PurposeEn, x.a.CurrentBalance,
            x.a.ErpAccountCode?.Trim(), x.a.ErpAccountCode is { } c ? names.GetValueOrDefault(c.Trim()) : null))];
    }

    /// <summary>
    /// Saves the source for the net paid to the supplier (inside Supplier payment's Accept): our own funds from one account within its balance, or a
    /// bank limit with its tranche split, checked. Returns a message when the payment goes above a business-line rule and waits for approval (the
    /// source is saved; the step stays open): Accept again once it is approved.
    /// </summary>
    public async Task<string?> SaveAsync(LndLoan loan, IReadOnlyList<LndCfFundingLineDto>? request, decimal net, CancellationToken ct)
    {
        var lines = (request ?? []).Where(x => x.Amount != 0).ToList();
        if (lines.Count != 1) throw BusinessValidationException.For("sources", "Choose a bank limit or our own funds.");
        var line = lines[0];
        var type = (line.SourceTypeCode ?? "").Trim().ToUpperInvariant();
        if (type is not (OwnFunds or FromBanks)) throw BusinessValidationException.For("sources", "Choose a bank limit or our own funds.");
        if (Math.Abs(Money.Round(line.Amount, 2) - net) > Tolerance)
            throw BusinessValidationException.For("sources", $"The amount must be the net paid to the supplier, {net:N2}.");

        var current = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).ToListAsync(ct);
        if (current.Any(x => x.StatusCode == "EXECUTED")) throw new BusinessRuleException("The supplier is already paid.");

        if (type == OwnFunds)
        {
            if (line.AccountId is not long accountId) throw BusinessValidationException.For("sources", "Choose the current account the supplier is paid from.");
            await CheckAccountAsync(loan, accountId, net, ct);
            await ReleaseAsync(loan.LoanId, current, ct);
            var bankId = await db.Set<TrsBankAccount>().Where(x => x.AccountId == accountId).Select(x => x.BankId).FirstAsync(ct);
            db.Set<LndCfFunding>().Add(new LndCfFunding
            {
                LoanId = loan.LoanId, SourceTypeCode = OwnFunds, BankId = bankId, PaidFromAccountId = accountId, FundedAmount = net, StatusCode = "RESERVED",
            });
            await db.SaveChangesAsync(ct);
            return null;
        }

        if (line.FacilityId is not long facilityId) throw BusinessValidationException.For("sources", "Choose the bank limit.");
        var businessLine = await LineOfAsync(loan, ct);
        var check = await limits.CheckAsync(facilityId, line.Splits, net, loan.CurrencyCode, businessLine, loan.LoanId, null, ct);
        var held = await limits.HeldAsync(loan.LoanId, null, ct);
        var same = current.Count == 1 && current[0].SourceTypeCode == FromBanks && current[0].FacilityId == facilityId
            && Math.Abs(current[0].FundedAmount - net) <= Tolerance && TrsLimitFunding.SameSplit(held, check.Splits);
        var needsApproval = check.NeedsApproval && await Approvals.IsNeededAsync(TrsLimitFunding.OverrideApproval, ct);
        if (same && needsApproval)
        {
            var ov = await db.Set<TrsLimitOverride>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && x.FacilityId == facilityId && x.StatusCode != "WITHDRAWN")
                .OrderByDescending(x => x.OverrideId).FirstOrDefaultAsync(ct);
            if (ov?.StatusCode == "APPROVED" && Math.Abs(ov.Amount - net) <= Tolerance) return null;
            if (ov?.StatusCode == "PENDING")
                return $"Going above the rule is waiting for approval with {(await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, ov.OverrideId, ct))?.With ?? "the approver"}. Accept again once it is approved.";
        }
        else if (same) return null;

        await ReleaseAsync(loan.LoanId, current, ct);
        var funding = new LndCfFunding
        {
            LoanId = loan.LoanId, SourceTypeCode = FromBanks, BankId = check.Limit.BankId, FacilityId = facilityId, PaidFromAccountId = check.Limit.AccountId,
            FundedAmount = net, StatusCode = "RESERVED", IsOverrideRequired = needsApproval, OverrideReason = needsApproval ? Cut(check.ApprovalReason, 500) : null,
        };
        db.Set<LndCfFunding>().Add(funding);
        await db.SaveChangesAsync(ct);
        await limits.ReserveAsync(check, businessLine, loan.LoanId, null, $"Finance {loan.LoanNumber}", ct);
        if (!needsApproval) return null;

        var o = new TrsLimitOverride
        {
            FacilityId = facilityId, BusinessLineCode = businessLine, LoanId = loan.LoanId, Amount = net, ShareAmount = check.ShareAmount,
            UsedBefore = check.UsedBefore, Reference = loan.LoanNumber, StatusCode = "PENDING",
        };
        db.Set<TrsLimitOverride>().Add(o);
        await db.SaveChangesAsync(ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        await Approvals.RequestAsync(new WfeApprovalRequest(TrsLimitFunding.OverrideApproval, o.OverrideId, loan.LoanNumber,
            $"Above the rule of {check.Limit.FacilityRef} · finance {loan.LoanNumber}", net, client), ct);
        var with = (await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, o.OverrideId, ct))?.With ?? "the approver";
        return $"This payment goes above the {check.Limit.LineName} limit of {check.Limit.FacilityRef}. {check.ApprovalReason} It was sent for approval to {with}; Accept again once it is approved.";
    }

    private static string? Cut(string? s, int n) => s is null ? null : s.Length <= n ? s : s[..n];

    private async Task<TrsBankAccount> CheckAccountAsync(LndLoan loan, long accountId, decimal net, CancellationToken ct)
    {
        var a = await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == accountId, ct)
            ?? throw BusinessValidationException.For("sources", "The current account was not found.");
        if (!a.IsActive) throw BusinessValidationException.For("sources", $"Current account {a.AccountNo} is not active.");
        if (!string.Equals(a.CurrencyCode, loan.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw BusinessValidationException.For("sources", $"Current account {a.AccountNo} is in {a.CurrencyCode}; the finance is in {loan.CurrencyCode}.");
        if (string.IsNullOrWhiteSpace(a.ErpAccountCode))
            throw BusinessValidationException.For("sources", $"Current account {a.AccountNo} has no GL account. Set it in Treasury › Banks.");
        if (a.CurrentBalance + Tolerance < net)
            throw BusinessValidationException.For("sources", $"Current account {a.AccountNo} has {a.CurrentBalance:N2}; not enough to pay {net:N2}.");
        return a;
    }

    /// <summary>
    /// Gives back what the finance held: its reserved sources, what it took from a bank limit, and a request to go above a rule still waiting
    /// (WITHDRAWN: the approver rejects it). Old reservations on bank sublimits get a RELEASE movement.
    /// </summary>
    /// <summary>A finance cancelled before its supplier was paid (28 Dec 2026): its funding is released.</summary>
    public async Task ReleaseAllAsync(long loanId, CancellationToken ct) =>
        await ReleaseAsync(loanId, await db.Set<LndCfFunding>().Where(x => x.LoanId == loanId && x.StatusCode == "RESERVED").ToListAsync(ct), ct);

    private async Task ReleaseAsync(long loanId, List<LndCfFunding> fundings, CancellationToken ct)
    {
        await limits.ReleaseAsync(loanId, null, ct);
        foreach (var o in await db.Set<TrsLimitOverride>().Where(x => x.LoanId == loanId && (x.StatusCode == "PENDING" || x.StatusCode == "APPROVED")).ToListAsync(ct))
            o.StatusCode = "WITHDRAWN";
        var reserved = fundings.Where(x => x.StatusCode == "RESERVED").ToList();
        if (reserved.Count == 0)
        {
            await db.SaveChangesAsync(ct);
            return;
        }
        var facilityIds = reserved.Where(x => x.FacilityId is not null && x.SublimitId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, ct);
        var today = LndLoanService.CairoToday(clock);
        foreach (var f in reserved)
        {
            f.StatusCode = "RELEASED";
            if (f.SublimitId is not long sid) continue;
            var held = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.LoanId == loanId && x.SublimitId == sid).SumAsync(x => x.ReservedChange, ct);
            if (held != 0)
                db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
                {
                    SublimitId = sid, MovementTypeCode = "RELEASE", MovementDate = today, ReservedChange = -held, LoanId = loanId, Notes = "Source of funds changed",
                });
            if (f.FacilityId is long fid && facilities.TryGetValue(fid, out var fac))
            {
                fac.ReservedBalance = Math.Max(0, fac.ReservedBalance - f.FundedAmount);
                fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Pays the supplier from the saved source (the Supplier payment step's completion): CF_SUPPLIER_PAYMENT posts once, the net credited to the
    /// account's GL, and the account's own balance goes down. A bank limit is checked again (and its approval, when it went above a rule); its usage
    /// becomes USED. Returns the tran set and the account.
    /// </summary>
    public async Task<(string TranSetId, long MainAccountId)> PayAsync(LndLoan loan, ProductEventPlan plan, decimal payable, decimal commission,
        string module, string businessLine, ProductActionDocument doc, CancellationToken ct)
    {
        var fundings = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && x.StatusCode == "RESERVED").OrderBy(x => x.FundingId).ToListAsync(ct);
        var f = fundings.Count == 1 && fundings[0].PaidFromAccountId is not null ? fundings[0]
            : throw new BusinessRuleException("Choose a bank limit or our own funds, on the finance page first.");
        var net = payable - commission;
        if (Math.Abs(f.FundedAmount - net) > Tolerance)
            throw new BusinessRuleException($"The source is {f.FundedAmount:N2}; it must be the net paid to the supplier, {net:N2}. Choose it again.");
        var bank = f.SourceTypeCode == FromBanks && f.FacilityId is not null;
        if (bank)
        {
            if (f.IsOverrideRequired && !await db.Set<TrsLimitOverride>().AnyAsync(x => x.LoanId == loan.LoanId && x.FacilityId == f.FacilityId && x.StatusCode == "APPROVED", ct))
                throw new BusinessRuleException("Going above the bank limit's rule is waiting for approval.");
            var line = await LineOfAsync(loan, ct);
            var check = await limits.CheckAsync(f.FacilityId!.Value, await limits.HeldAsync(loan.LoanId, null, ct), net, loan.CurrencyCode, line, loan.LoanId, null, ct);
            if (check.NeedsApproval && !f.IsOverrideRequired && await Approvals.IsNeededAsync(TrsLimitFunding.OverrideApproval, ct))
                throw new BusinessRuleException("The business line's limit changed: this payment now goes above it. Accept again to send it for approval.");
            if (check.Limit.AccountId != f.PaidFromAccountId)
                throw new BusinessRuleException("The bank limit's account changed. Accept again.");
        }
        var account = await CheckAccountAsync(loan, f.PaidFromAccountId!.Value, net, ct);

        var gl = account.ErpAccountCode!.Trim();
        var parts = new List<ProductEventPostingLine>();
        parts.AddRange(ProductEventPosting.Build(plan, l => l.AmountCode switch { "PAYABLE_AMOUNT" => payable, "COMMISSION_AMOUNT" => commission, _ => 0 }, null));
        parts.AddRange(ProductEventPosting.Build(plan, l => l.AmountCode == "NET_PAYMENT_AMOUNT" ? net : 0, gl));
        string ts;
        try
        {
            ts = await posting.PostLinesAsync(plan, Merge(parts), module, "Consumer finance supplier payment", "3100", businessLine, doc, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, the supplier was not paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        await TrsAccountBook.MoveAsync(db, account.AccountId, doc.Date, -net, TrsAccountBook.CfSupplierPayment, loan.LoanNumber,
            $"Supplier payment · finance {loan.LoanNumber}", ts, ct);
        if (bank) await limits.UseAsync(loan.LoanId, null, ts, ct);
        f.StatusCode = "EXECUTED";
        f.ExecutedBy = User;
        f.ExecutedAt = clock.UtcNow;
        f.GlTranSetId = ts;
        return (ts, account.AccountId);
    }

    /// <summary>Lines of one journal on the same account and side added together, in the order they first appear.</summary>
    public static List<ProductEventPostingLine> Merge(IEnumerable<ProductEventPostingLine> lines)
    {
        var result = new List<ProductEventPostingLine>();
        foreach (var l in lines.OrderBy(x => x.JournalNo))
        {
            var debit = l.Dr != 0;
            var at = result.FindIndex(x => x.JournalNo == l.JournalNo && x.Account == l.Account && (x.Dr != 0) == debit);
            if (at < 0) result.Add(l);
            else result[at] = result[at] with { Dr = result[at].Dr + l.Dr, Cr = result[at].Cr + l.Cr };
        }
        return result;
    }
}
