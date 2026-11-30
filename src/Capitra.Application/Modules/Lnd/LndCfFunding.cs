using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Trs;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>One source line chosen at Supplier payment: a bank sublimit, or own capital when SublimitId is null.</summary>
public sealed record LndCfFundingLineDto(long? SublimitId, decimal Amount);

/// <summary>
/// A saved line of the source of funds: where it came from, its amount, our account that pays it and, once paid, the GL transaction set.
/// Problem says why it cannot be paid yet (no account at that bank, an account without GL code).
/// </summary>
public sealed record LndCfFundingPaidDto(
    string SourceKey, string SourceTypeCode, string? BankName, string? FacilityRef, string? TrancheName, string? SublimitName, decimal Amount,
    string StatusCode, bool IsOverrideRequired, string? AccountRef, string? AccountNo, string? AccountBankName, string? GlTranSetId, string? Problem);

/// <summary>
/// The source of funds of a consumer finance's supplier payment (Ahmed, 30 Nov 2026), factoring's Treasury Disburse on one screen: own
/// capital and every bank sublimit in the currency (with why it fits or cannot be used), the bank rules as they apply to this finance
/// (the customer is the debtor, the supplier the seller), what was chosen and, when an override waits, who may approve it.
/// Status: NONE, RESERVED (an override waits) or EXECUTED (the supplier is paid).
/// </summary>
public sealed record LndCfFundingDto(
    string CurrencyCode, string BusinessLine, IReadOnlyList<TrsDisbursePartyDto> Parties, IReadOnlyList<TrsDisburseSourceDto> Sources,
    IReadOnlyList<TrsDisburseRuleDto> Rules, IReadOnlyList<LndCfFundingPaidDto> Lines, string Status, string? OverrideReason,
    string? OverrideRequestedBy, string? OverrideApprovedBy, bool CanApproveOverride, string? ApproveBlockedReason, string SuggestOrder);

/// <summary>
/// Consumer finance Supplier payment funding (agreed with Ahmed, 30 Nov 2026): the treasury limits and bank rules of factoring, used for
/// the money paid to the supplier. Own capital or one or more bank sublimits; BLOCK refuses, WARN warns, OVERRIDE needs a reason and,
/// when the setting asks for it, a second user's approval (the lines are then RESERVED until approved). Paying the supplier draws each
/// bank line (RESERVE then DRAWDOWN movements on its sublimit, the facility's balances) and posts the rule CF_SUPPLIER_PAYMENT: the bank
/// drawdown into our account at that bank, then the supplier paid from each source's account. Repaying the bank stays in Treasury.
/// </summary>
public sealed class LndCfFundingService(
    ICapitraDbContext db, TrsDisburseService treasury, IModuleSettings moduleSettings, ICurrentUser currentUser, IClock clock,
    ProductActionPosting posting)
{
    private const decimal Tolerance = 0.005m;
    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private sealed record Context(
        LndLoan Loan, string BusinessLine, List<TrsDisbursePartyDto> Parties, long? CustomerId, long? SupplierId,
        List<TrsDisburseSourceDto> Sources, List<TrsDisburseRuleDto> Rules, List<LndCfFunding> Fundings);

    // ---------------------------------------------------------------- read

    public async Task<LndCfFundingDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        return await GetAsync(loan, ct);
    }

    public async Task<LndCfFundingDto> GetAsync(LndLoan loan, CancellationToken ct)
    {
        var c = await LoadAsync(loan, ct);
        var accounts = await PayingAccountsAsync(loan.CurrencyCode, ct);
        var byId = await db.Set<TrsBankAccount>().AsNoTracking().ToDictionaryAsync(x => x.AccountId, ct);
        var lines = c.Fundings.Select(f =>
        {
            var s = c.Sources.FirstOrDefault(x => x.SublimitId == f.SublimitId);
            var paid = f.PaidFromAccountId is long pid && byId.TryGetValue(pid, out var acc)
                ? accounts.FirstOrDefault(x => x.AccountId == pid) ?? new TrsPayingAccount(acc.AccountId, acc.BankId, "", acc.AccountRef, acc.AccountNo, acc.AccountTypeCode,
                    acc.CurrencyCode, acc.ErpAccountCode)
                : null;
            var a = paid ?? TrsDisburseService.PickAccount(accounts, f.BankId);
            var problem = f.StatusCode == "EXECUTED" ? null
                : a is null ? (f.BankId is null ? $"There is no active {loan.CurrencyCode} operating account to pay own capital from."
                    : $"We have no active {loan.CurrencyCode} account at {s?.BankName ?? "this bank"} to receive the drawdown.")
                : string.IsNullOrWhiteSpace(a.ErpAccountCode) ? $"Bank account {a.AccountRef} has no GL account code. Set it in Treasury." : null;
            return new LndCfFundingPaidDto(Key(f.SublimitId), f.SourceTypeCode, s?.BankName, s?.FacilityRef, s?.TrancheName, s?.SublimitName, f.FundedAmount,
                f.StatusCode, f.IsOverrideRequired, a?.AccountRef, a?.AccountNo, a?.BankName, f.GlTranSetId, problem);
        }).ToList();
        var status = c.Fundings.Any(x => x.StatusCode == "EXECUTED") ? "EXECUTED" : c.Fundings.Count > 0 ? "RESERVED" : "NONE";
        var pending = c.Fundings.Where(x => x.StatusCode == "RESERVED" && x.IsOverrideRequired).ToList();
        var requestedBy = pending.Select(x => x.CreatedBy).FirstOrDefault();
        var approvedBy = pending.Select(x => x.OverrideApprovedBy).FirstOrDefault(x => x is not null);
        var waiting = pending.Count > 0 && approvedBy is null;
        string? blocked = waiting && string.Equals(requestedBy, User, StringComparison.OrdinalIgnoreCase)
            ? "You chose these sources; another user must approve the override." : null;
        return new LndCfFundingDto(loan.CurrencyCode, c.BusinessLine, c.Parties, c.Sources, c.Rules, lines, status,
            pending.Select(x => x.OverrideReason).FirstOrDefault(x => x is not null), requestedBy, approvedBy, waiting && blocked is null, blocked,
            await moduleSettings.TextAsync(ModuleSettingCatalog.Codes.TrsSuggestOrder, ct));
    }

    private static string Key(long? sublimitId) => sublimitId is long s ? "S" + s.ToString(CultureInfo.InvariantCulture) : "OWN";

    private async Task<Context> LoadAsync(LndLoan loan, CancellationToken ct)
    {
        var profile = (await TrsFundingProfiles.LoadLoansAsync(db, [loan.LoanId], ct)).GetValueOrDefault(loan.LoanId)
            ?? new TrsFundingProfile("CONSUMER_FINANCE", null, null);
        var customer = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId)
            .Select(x => new { x.ClientId, x.ClientName, x.GroupName, x.TaxNumber }).FirstOrDefaultAsync(ct);
        var supplierClientId = loan.SupplierApplicationId is long appId
            ? await db.Set<CrmCfSupplierApplication>().AsNoTracking().Where(x => x.ApplicationId == appId).Select(x => (long?)x.ClientId).FirstOrDefaultAsync(ct)
            : null;
        var supplier = supplierClientId is long sid
            ? await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == sid).Select(x => new { x.ClientId, x.ClientName, x.GroupName, x.TaxNumber }).FirstOrDefaultAsync(ct)
            : null;
        // the customer owes the finance (the debtor); the supplier is paid (the seller), as a bank sees the exposure
        var parties = new List<TrsDisbursePartyDto>
        {
            new(loan.ClientId, customer?.ClientName ?? $"Customer {loan.ClientId}", "DEBTOR", 1m, customer?.GroupName, customer?.TaxNumber),
            new(supplier?.ClientId, supplier?.ClientName ?? loan.MerchantName ?? "Supplier", "SELLER", 1m, supplier?.GroupName, supplier?.TaxNumber),
        };

        var fundings = await db.Set<LndCfFunding>().AsNoTracking()
            .Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).OrderBy(x => x.FundingId).ToListAsync(ct);
        var banks = await db.Set<TrsBank>().AsNoTracking().ToDictionaryAsync(x => x.BankId, x => x.BankNameEn, ct);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityStatus != "CLOSED").ToListAsync(ct);
        var tranches = await db.Set<TrsFacilityTranche>().AsNoTracking().OrderBy(x => x.TrancheName).ToListAsync(ct);
        var sublimits = await db.Set<TrsFacilitySublimit>().AsNoTracking().OrderBy(x => x.SublimitName).ToListAsync(ct);
        var scopes = (await db.Set<TrsSublimitScope>().AsNoTracking().ToListAsync(ct)).ToLookup(x => x.SublimitId, x => x.ScopeValue);
        // what each sublimit can still take, leaving out what this finance holds itself
        var usage = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.LoanId == null || x.LoanId != loan.LoanId)
            .GroupBy(x => x.SublimitId)
            .Select(g => new { g.Key, Out = g.Sum(x => x.OutstandingChange), Res = g.Sum(x => x.ReservedChange) })
            .ToDictionaryAsync(x => x.Key, x => (x.Out, x.Res), ct);
        var chosen = fundings.Where(x => x.SublimitId is not null).GroupBy(x => x.SublimitId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var own = fundings.Where(x => x.SublimitId is null).ToList();
        var rules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.StatusCode == "ACTIVE").OrderBy(x => x.RuleId).ToListAsync(ct);

        var sources = new List<TrsDisburseSourceDto>
        {
            new("OWN", "OWN_FUNDS", null, null, null, null, null, null, null, null, own.Sum(x => x.FundedAmount), own.Any(x => x.IsOverrideRequired), []),
        };
        foreach (var f in facilities.Where(x => string.Equals(x.CurrencyCode, loan.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(x => banks.GetValueOrDefault(x.BankId)).ThenBy(x => x.FacilityRef))
        {
            var node = TrsLimitsService.FacilityNode(f, tranches, sublimits, scopes, usage);
            var ruleIds = rules.Where(r => r.BankId == f.BankId && (r.FacilityId is null || r.FacilityId == f.FacilityId)).Select(r => r.RuleId).ToList();
            foreach (var t in node.Tranches.Where(x => x.StatusCode != "CLOSED"))
            foreach (var s in t.Sublimits.Where(x => x.StatusCode != "CLOSED"))
            {
                var mine = chosen.GetValueOrDefault(s.SublimitId) ?? [];
                var (fit, unavailable) = TrsDisburseService.Availability(f.FacilityStatus, t.StatusCode, s.StatusCode, s.BusinessLines, profile.BusinessLine, s.Available);
                sources.Add(new($"S{s.SublimitId}", "BANK", f.BankId, banks.GetValueOrDefault(f.BankId), f.FacilityId, f.FacilityRef, t.TrancheName,
                    s.SublimitId, s.SublimitName, s.Available, mine.Sum(x => x.FundedAmount), mine.Any(x => x.IsOverrideRequired), ruleIds, fit, unavailable));
            }
        }
        var bankIds = sources.Where(x => x.BankId is not null).Select(x => x.BankId!.Value).ToHashSet();
        var ruleDtos = await treasury.RulesAsync([.. rules.Where(r => bankIds.Contains(r.BankId))], banks, facilities, sublimits, parties, null, profile,
            null, ct, loan.LoanId);
        // a rule that blocks the bank's money outright for this finance makes its lines unavailable, with the rule as the reason
        sources = [.. sources.Select(x => x.Unavailable is null && ruleDtos.FirstOrDefault(r => r.BreachActionCode == "BLOCK" && r.LimitAbove <= 0
                && x.RuleIds.Contains(r.RuleId)) is { } block
            ? x with { Unavailable = block.RuleTypeCode == "EXCLUDE" ? $"Bank rule: {block.Label}." : $"Bank rule: {block.Label}. {block.Detail}" }
            : x)];
        return new Context(loan, profile.BusinessLine, parties, loan.ClientId, supplier?.ClientId, sources, ruleDtos, fundings);
    }

    private async Task<List<TrsPayingAccount>> PayingAccountsAsync(string currencyCode, CancellationToken ct)
    {
        var accounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                              join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                              where a.IsActive && a.CurrencyCode == currencyCode
                              orderby a.AccountId
                              select new TrsPayingAccount(a.AccountId, a.BankId, b.BankNameEn, a.AccountRef, a.AccountNo, a.AccountTypeCode, a.CurrencyCode, a.ErpAccountCode))
            .ToListAsync(ct);
        return TrsDisburseService.CanPay(accounts, await moduleSettings.BoolAsync(ModuleSettingCatalog.Codes.TrsAllowEscrowPayment, ct));
    }

    private static string Path(TrsDisburseSourceDto s) => s.SublimitId is null ? "Own capital" : $"{s.BankName} › {s.TrancheName} › {s.SublimitName}";

    // ---------------------------------------------------------------- choose

    /// <summary>
    /// Saves the sources for the net amount paid to the supplier (inside Supplier payment's Accept). True when the supplier can be paid
    /// now; false when a bank rule override waits for a second user (the lines stay RESERVED, holding the room on their sublimits).
    /// The same lines saved again keep their reservation and approval.
    /// </summary>
    public async Task<bool> SaveAsync(LndLoan loan, IReadOnlyList<LndCfFundingLineDto>? request, string? overrideReason, decimal net, CancellationToken ct)
    {
        var lines = (request ?? []).GroupBy(x => x.SublimitId).Select(g => (SublimitId: g.Key, Amount: Money.Round(g.Sum(x => x.Amount), 2))).ToList();
        if (lines.Any(x => x.Amount < 0)) throw BusinessValidationException.For("sources", "An amount cannot be negative.");
        lines = [.. lines.Where(x => x.Amount > 0)];
        if (lines.Count == 0) throw BusinessValidationException.For("sources", "Choose where the money comes from: own capital or a bank line.");
        var total = lines.Sum(x => x.Amount);
        if (Math.Abs(total - net) > Tolerance)
            throw BusinessValidationException.For("sources", $"The sources add up to {total:N2}; they must equal the net paid to the supplier, {net:N2}.");

        var current = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).ToListAsync(ct);
        if (current.Any(x => x.StatusCode == "EXECUTED")) throw new BusinessRuleException("The supplier is already paid.");
        var same = current.Count == lines.Count && lines.All(l => current.Any(c => c.SublimitId == l.SublimitId && Math.Abs(c.FundedAmount - l.Amount) <= Tolerance));
        if (same)
        {
            var waiting = current.Where(x => x.IsOverrideRequired && x.OverrideApprovedBy is null).ToList();
            if (waiting.Count == 0) return true;
            if (!await SecondUserAsync(ct))
            {
                foreach (var f in waiting) { f.OverrideApprovedBy = User; f.OverrideApprovedAt = clock.UtcNow; }
                await db.SaveChangesAsync(ct);
                return true;
            }
            return false;
        }
        await ReleaseAsync(current, ct);

        var c = await LoadAsync(loan, ct);
        var picked = new List<(TrsDisburseSourceDto Source, decimal Amount)>();
        foreach (var (sublimitId, amount) in lines)
        {
            var s = c.Sources.FirstOrDefault(x => x.SublimitId == sublimitId)
                ?? throw BusinessValidationException.For("sources", "A chosen bank line cannot fund this finance (another currency, or it is closed).");
            if (s.Unavailable is string why) throw BusinessValidationException.For("sources", $"{Path(s)} cannot fund this finance. {why}");
            if (s.Available is decimal av && amount > av + Tolerance) throw BusinessValidationException.For("sources", $"{Path(s)}: at most {av:N2} is available.");
            picked.Add((s, amount));
        }
        var needsOverride = new HashSet<string>();
        foreach (var r in c.Rules.Where(x => x.LimitAbove is not null))
        {
            var covered = picked.Where(x => x.Source.RuleIds.Contains(r.RuleId)).ToList();
            if (covered.Sum(x => x.Amount) <= r.LimitAbove!.Value + Tolerance) continue;
            if (r.BreachActionCode == "BLOCK")
                throw BusinessValidationException.For("sources", $"{r.BankName}: {r.Label}. At most {r.LimitAbove:N0} can come from this bank for this finance. {r.Detail}");
            if (r.BreachActionCode == "OVERRIDE") foreach (var x in covered) needsOverride.Add(x.Source.SourceKey);
        }
        var reason = string.IsNullOrWhiteSpace(overrideReason) ? null : overrideReason.Trim();
        if (needsOverride.Count > 0 && reason is null)
            throw BusinessValidationException.For("overrideReason", "A bank rule needs an override. Enter the reason.");
        if (reason is { Length: > 500 }) throw BusinessValidationException.For("overrideReason", "The reason is longer than 500 characters.");
        var secondUser = needsOverride.Count > 0 && await SecondUserAsync(ct);

        var now = clock.UtcNow;
        var fundings = picked.Select(p => new LndCfFunding
        {
            LoanId = loan.LoanId, SourceTypeCode = p.Source.SourceTypeCode, SublimitId = p.Source.SublimitId, FacilityId = p.Source.FacilityId,
            BankId = p.Source.BankId, FundedAmount = p.Amount, StatusCode = "RESERVED", IsOverrideRequired = needsOverride.Contains(p.Source.SourceKey),
            OverrideReason = needsOverride.Contains(p.Source.SourceKey) ? reason : null,
            OverrideApprovedBy = needsOverride.Contains(p.Source.SourceKey) && !secondUser ? User : null,
            OverrideApprovedAt = needsOverride.Contains(p.Source.SourceKey) && !secondUser ? now : null,
        }).ToList();
        db.Set<LndCfFunding>().AddRange(fundings);
        await db.SaveChangesAsync(ct);

        // each bank line holds its room until the supplier is paid
        var facilityIds = fundings.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, ct);
        var today = LndLoanService.CairoToday(clock);
        foreach (var f in fundings.Where(x => x.SublimitId is not null))
        {
            db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
            {
                SublimitId = f.SublimitId!.Value, MovementTypeCode = "RESERVE", MovementDate = today, ReservedChange = f.FundedAmount, LoanId = loan.LoanId,
                DebtorClientId = c.CustomerId, SellerClientId = c.SupplierId, Notes = $"Supplier payment of finance {loan.LoanNumber}",
            });
            var fac = facilities[f.FacilityId!.Value];
            fac.ReservedBalance += f.FundedAmount;
            fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
        }
        await db.SaveChangesAsync(ct);
        return !secondUser;
    }

    private Task<bool> SecondUserAsync(CancellationToken ct) => moduleSettings.BoolAsync(ModuleSettingCatalog.Codes.TrsOverrideSecondUser, ct);

    /// <summary>Gives back the room the finance held: a RELEASE movement per reserved bank line, and the facility's reserved balance.</summary>
    private async Task ReleaseAsync(List<LndCfFunding> fundings, CancellationToken ct)
    {
        var reserved = fundings.Where(x => x.StatusCode == "RESERVED").ToList();
        if (reserved.Count == 0) return;
        var facilityIds = reserved.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, ct);
        var today = LndLoanService.CairoToday(clock);
        foreach (var f in reserved)
        {
            f.StatusCode = "RELEASED";
            if (f.SublimitId is not long sid) continue;
            var loanId = f.LoanId;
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

    /// <summary>A second user approves the bank rule override waiting on the finance's supplier payment.</summary>
    public async Task ApproveOverrideAsync(long loanId, CancellationToken ct)
    {
        var pending = await db.Set<LndCfFunding>()
            .Where(x => x.LoanId == loanId && x.StatusCode == "RESERVED" && x.IsOverrideRequired && x.OverrideApprovedBy == null).ToListAsync(ct);
        if (pending.Count == 0) throw new BusinessRuleException("No override is waiting for approval.");
        if (await SecondUserAsync(ct) && pending.Any(x => string.Equals(x.CreatedBy, User, StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException("You chose these sources; another user must approve the override.");
        foreach (var f in pending)
        {
            f.OverrideApprovedBy = User;
            f.OverrideApprovedAt = clock.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    // ---------------------------------------------------------------- pay

    /// <summary>
    /// Pays the supplier from the saved sources (the Supplier payment step's completion): each bank line is drawn (DRAWDOWN movement, the
    /// facility's outstanding), and the rule posts one transaction set: the payable settled and the commission earned (journal 1, the net
    /// paid from each source's account) and the bank drawdown into our account at that bank (journal 2). Returns the tran set and the
    /// account that paid most.
    /// </summary>
    public async Task<(string TranSetId, long MainAccountId)> PayAsync(LndLoan loan, ProductEventPlan plan, decimal payable, decimal commission,
        string module, string businessLine, ProductActionDocument doc, CancellationToken ct)
    {
        var fundings = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && x.StatusCode == "RESERVED").OrderBy(x => x.FundingId).ToListAsync(ct);
        if (fundings.Count == 0) throw new BusinessRuleException("Choose where the money comes from first: own capital or a bank line.");
        var net = payable - commission;
        if (Math.Abs(fundings.Sum(x => x.FundedAmount) - net) > Tolerance)
            throw new BusinessRuleException($"The sources add up to {fundings.Sum(x => x.FundedAmount):N2}; they must equal the net paid to the supplier, {net:N2}.");
        if (fundings.Any(x => x.IsOverrideRequired && x.OverrideApprovedBy is null))
            throw new BusinessRuleException("A bank rule override is waiting for a second user's approval.");
        if (fundings.Any(x => x.SourceTypeCode == "BANK") && !plan.Lines.Any(x => x.AmountCode == "BANK_DRAWDOWN"))
            throw new BusinessRuleException($"Rule {plan.RuleCode} has no BANK_DRAWDOWN lines for a bank line. Add them in Admin Setup, or pay from own capital.");

        var accounts = await PayingAccountsAsync(loan.CurrencyCode, ct);
        var banks = await db.Set<TrsBank>().AsNoTracking().ToDictionaryAsync(x => x.BankId, x => x.BankNameEn, ct);
        var paid = new List<(LndCfFunding Funding, TrsPayingAccount Account)>();
        foreach (var f in fundings)
        {
            var a = TrsDisburseService.PickAccount(accounts, f.BankId)
                ?? throw new BusinessRuleException(f.BankId is long b
                    ? $"We have no active {loan.CurrencyCode} account at {banks.GetValueOrDefault(b) ?? "this bank"} to receive the drawdown. Add one in Treasury, or fund from another source."
                    : $"There is no active {loan.CurrencyCode} operating account to pay own capital from. Add one in Treasury (type OPERATIONAL).");
            if (string.IsNullOrWhiteSpace(a.ErpAccountCode)) throw new BusinessRuleException($"Bank account {a.AccountRef} has no GL account code. Set it in Treasury.");
            paid.Add((f, a));
        }

        // the rule's lines: the payable and the commission once, then each source's net payment and, for a bank line, its drawdown
        var parts = new List<ProductEventPostingLine>();
        parts.AddRange(ProductEventPosting.Build(plan, l => l.AmountCode switch { "PAYABLE_AMOUNT" => payable, "COMMISSION_AMOUNT" => commission, _ => 0 }, null));
        foreach (var (f, a) in paid)
            parts.AddRange(ProductEventPosting.Build(plan, l => l.AmountCode switch
            {
                "NET_PAYMENT_AMOUNT" => f.FundedAmount,
                "BANK_DRAWDOWN" => f.SourceTypeCode == "BANK" ? f.FundedAmount : 0,
                _ => 0,
            }, a.ErpAccountCode!.Trim()));
        var lines = Merge(parts);
        string ts;
        try
        {
            ts = await posting.PostLinesAsync(plan, lines, module, "Consumer finance supplier payment", "3100", businessLine, doc, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, the supplier was not paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        // the reservations become drawdowns
        var now = clock.UtcNow;
        var today = LndLoanService.CairoToday(clock);
        var facilityIds = fundings.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, ct);
        var parties = await LoadPartiesAsync(loan, ct);
        foreach (var (f, a) in paid)
        {
            f.StatusCode = "EXECUTED";
            f.ExecutedBy = User;
            f.ExecutedAt = now;
            f.PaidFromAccountId = a.AccountId;
            f.GlTranSetId = ts;
            if (f.SublimitId is not long sid) continue;
            var held = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && x.SublimitId == sid).SumAsync(x => x.ReservedChange, ct);
            db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
            {
                SublimitId = sid, MovementTypeCode = "DRAWDOWN", MovementDate = today, ReservedChange = -held, OutstandingChange = f.FundedAmount,
                LoanId = loan.LoanId, DebtorClientId = parties.Customer, SellerClientId = parties.Supplier,
                Notes = $"Supplier payment of finance {loan.LoanNumber}",
            });
            if (f.FacilityId is long fid && facilities.TryGetValue(fid, out var fac))
            {
                fac.ReservedBalance = Math.Max(0, fac.ReservedBalance - held);
                fac.OutstandingBalance += f.FundedAmount;
                fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
            }
        }
        return (ts, paid.OrderByDescending(x => x.Funding.FundedAmount).First().Account.AccountId);
    }

    private async Task<(long? Customer, long? Supplier)> LoadPartiesAsync(LndLoan loan, CancellationToken ct)
    {
        var supplier = loan.SupplierApplicationId is long appId
            ? await db.Set<CrmCfSupplierApplication>().AsNoTracking().Where(x => x.ApplicationId == appId).Select(x => (long?)x.ClientId).FirstOrDefaultAsync(ct)
            : null;
        return (loan.ClientId, supplier);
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
