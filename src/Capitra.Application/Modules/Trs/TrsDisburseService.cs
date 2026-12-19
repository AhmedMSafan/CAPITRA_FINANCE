using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Domain.Modules.Adm;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Trs;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

public sealed record TrsDisburseHeaderDto(
    long DisbursementId, string DisbursementNumber, long ClientId, string ClientName, string? AgreementNumber, string BusinessLine, bool IsReverse,
    string CurrencyCode, decimal NetAmount, int InvoiceCount, int? MaxTenorDays, string FundingStatus, string? ExecutedBy, DateTime? ExecutedAt);

/// <summary>Who the disbursement exposes a bank to. Role is DEBTOR or SELLER; Weight is its share of the amount (0 to 1).</summary>
public sealed record TrsDisbursePartyDto(long? ClientId, string Name, string Role, decimal Weight, string? GroupName, string? TaxNumber = null);

/// <summary>One invoice of a party in this disbursement (the bills to be paid to a supplier in reverse factoring).</summary>
public sealed record TrsPartyInvoiceDto(long InvoiceId, string InvoiceNumber, string? ClientInvoiceNumber, DateTime? InvoiceAt, DateTime? DueAt,
    decimal GrossAmount, decimal Amount, string? StatusCode, string? IneligibleReason);

/// <summary>A bank account of the party; IsPayable when verified and its waiting period has passed.</summary>
public sealed record TrsPartyBankAccountDto(long BankAccountId, string BankName, string? BranchName, string? AccountNumber, string? Iban,
    string AccountHolderName, string CurrencyCode, bool IsPrimary, string StatusCode, bool IsPayable, DateTime PayableFromAt);

/// <summary>
/// The details of one party of the disbursement (the popup on Treasury Disburse): its invoices, its bank accounts and, for the seller
/// (the supplier in reverse factoring, the client in factoring), the amount it receives: its share of the net amount.
/// </summary>
public sealed record TrsDisbursePartyDetailDto(
    long? ClientId, string Name, string Role, string? TaxNumber, string? ClientCode, string CurrencyCode, decimal Weight,
    IReadOnlyList<TrsPartyInvoiceDto> Invoices, decimal InvoiceTotal, decimal EligibleTotal, decimal? AmountToReceive,
    IReadOnlyList<TrsPartyBankAccountDto> BankAccounts, string? PayTo);

/// <summary>
/// One possible source of funds: own funds (no sublimit, no limit) or a bank sublimit. Every open sublimit in the currency is listed:
/// Fit says why it may fund this disbursement, Unavailable why it cannot (facility, tranche or sublimit status, business line, nothing
/// left, or a bank rule that blocks it).
/// </summary>
public sealed record TrsDisburseSourceDto(
    string SourceKey, string SourceTypeCode, long? BankId, string? BankName, long? FacilityId, string? FacilityRef, string? TrancheName,
    long? SublimitId, string? SublimitName, decimal? Available, decimal Amount, bool IsOverrideRequired, IReadOnlyList<long> RuleIds,
    string? Fit = null, string? Unavailable = null, decimal? LimitAmount = null, decimal? UsedAmount = null);

/// <summary>
/// A bank rule as it applies to this disbursement: the most that may come from the lines it covers (the bank's sublimits, or one
/// facility's) before it is breached (LimitAbove) or warns (WarnAbove). Null means the rule cannot be breached by this disbursement.
/// </summary>
public sealed record TrsDisburseRuleDto(
    long RuleId, long BankId, string BankName, long? FacilityId, string RuleTypeCode, string Label, string BreachActionCode, decimal? LimitAbove,
    decimal? WarnAbove, string Detail);

/// <summary>
/// How a source line is paid to the client: from our account at that bank (a bank line) or from the main operating account (own funds).
/// Before Execute it is the account Execute will use; after, the account it used and the GL transaction set it posted.
/// </summary>
public sealed record TrsDisbursePaymentDto(
    string SourceKey, string SourceTypeCode, string? BankName, decimal Amount, long? AccountId, string? AccountRef, string? AccountNo, string? AccountBankName,
    string? GlAccountCode, string? GlTranSetId, string? Problem);

public sealed record TrsDisburseDto(
    TrsDisburseHeaderDto Header, IReadOnlyList<TrsDisbursePartyDto> Parties, IReadOnlyList<TrsDisburseSourceDto> Sources,
    IReadOnlyList<TrsDisburseRuleDto> Rules, bool CanEdit, string? OverrideReason, string? OverrideRequestedBy, string? OverrideApprovedBy,
    bool CanApproveOverride, string? ApproveBlockedReason, IReadOnlyList<TrsDisbursePaymentDto> Payments, string? PaymentStatus,
    DateOnly? ExecutionDate, string SuggestOrder, IReadOnlyList<TrsSupplierTransferDto>? Transfers = null, TrsGlPreviewDto? Gl = null);

/// <summary>One GL line Treasury Disburse posts (or will post), with the account's name.</summary>
public sealed record TrsGlLineDto(int JournalNo, string Account, string? AccountName, decimal Dr, decimal Cr, string Description);

/// <summary>
/// The GL of the disbursement's Treasury step, one transaction set: Status NONE (no source saved yet), PREVIEW (what will post) or
/// POSTED (with its TranSetId). Problem says why it cannot be built (no rule linked, an account without GL code...).
/// </summary>
public sealed record TrsGlPreviewDto(string Status, string? TranSetId, string? Problem, string? PostsWhen, IReadOnlyList<TrsGlLineDto> Lines);

/// <summary>
/// A supplier transfer of a reverse factoring disbursement: PLANNED before Execute (what Execute will send, TransferId 0), then SENT,
/// then CONFIRMED with its GL transaction set. Problem says why Execute cannot send it yet (no payable bank account).
/// </summary>
/// <summary>The transfers ticked as confirmed on Treasury Disburse, with the bank reference of the confirmation (optional).</summary>
public sealed record TrsConfirmTransfersDto(IReadOnlyList<long>? TransferIds, string? BankReference);

public sealed record TrsSupplierTransferDto(
    long TransferId, long? SupplierClientId, string SupplierName, string? TaxNumber, string? SupplierBankName, string? SupplierIban,
    string? SupplierAccountNo, decimal Amount, string CurrencyCode, string? PaidFromAccountRef, string? PaidFromBankName, string StatusCode,
    DateTime? SentAt, string? SentBy, string? BankReference, DateTime? ConfirmedAt, string? ConfirmedBy, string? GlTranSetId, string? Problem);

/// <summary>One of our bank accounts that can pay a disbursement.</summary>
public sealed record TrsPayingAccount(long AccountId, long BankId, string BankName, string AccountRef, string AccountNo, string AccountTypeCode,
    string CurrencyCode, string? ErpAccountCode);

public sealed record TrsDisburseLineFormDto(long? SublimitId, decimal Amount);

public sealed record TrsDisburseFormDto(IReadOnlyList<TrsDisburseLineFormDto> Lines, string? OverrideReason);

/// <summary>
/// Treasury Disburse (agreed with Ahmed, 5 Nov 2026): at the last step of a disbursement Treasury chooses which money pays the net
/// amount: own funds, one bank sublimit or a split. Saving reserves the room on each sublimit (RESERVE movements, split by debtor and
/// seller so bank concentration can be measured); Execute turns the reservations into drawdowns. Every active bank rule is checked
/// against the lines it covers: BLOCK refuses, OVERRIDE needs a second user's approval, WARN only warns. Our own concentration
/// (agreement limit and debtor or supplier share) was checked before this step.
/// </summary>
public sealed class TrsDisburseService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, ProductActionPosting posting, IModuleSettings moduleSettings, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay)
{
    // going above a rule: the approval type TRS_OVERRIDE (Treasury Settings, Approvals; Ahmed, 19 Dec 2026) says whether a second user is needed
    private async Task<bool> OverrideNeedsSecondUserAsync(CancellationToken cancellationToken) =>
        await db.Set<Capitra.Domain.Modules.Wfe.WfeApprovalType>().AsNoTracking().Where(x => x.TypeCode == "TRS_OVERRIDE")
            .Select(x => (bool?)(x.IsRequired || x.IsAlways)).FirstOrDefaultAsync(cancellationToken) ?? true;

    private const decimal Tolerance = 0.001m;
    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private sealed record Pair(long? DebtorClientId, long? SellerClientId, decimal Weight);

    private sealed record Context(
        FctDisbursement Disbursement, TrsDisburseHeaderDto Header, List<TrsDisbursePartyDto> Parties, List<Pair> Pairs,
        List<TrsDisburseSourceDto> Sources, List<TrsDisburseRuleDto> Rules, List<TrsDisbursementFunding> Fundings);

    // ---------------------------------------------------------------- read

    public async Task<TrsDisburseDto> GetAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var c = await LoadAsync(disbursementId, cancellationToken);
        var pending = c.Fundings.Where(x => x.IsOverrideRequired).ToList();
        var requestedBy = pending.Select(x => x.ChangedBy).FirstOrDefault();
        var approvedBy = pending.Select(x => x.OverrideApprovedBy).FirstOrDefault(x => x is not null);
        var waiting = pending.Count > 0 && approvedBy is null && c.Header.FundingStatus != "EXECUTED";
        var secondUser = await OverrideNeedsSecondUserAsync(cancellationToken);
        string? blocked = !waiting || !secondUser ? null
            : string.Equals(requestedBy, User, StringComparison.OrdinalIgnoreCase) ? "You chose these sources; another user must approve the override." : null;
        var accounts = await PayingAccountsAsync(c.Header.CurrencyCode, cancellationToken);
        var banks = c.Sources.Where(x => x.BankId is not null).GroupBy(x => x.BankId!.Value).ToDictionary(g => g.Key, g => g.First().BankName);
        var payments = c.Fundings.Select(f =>
        {
            var key = f.SublimitId is long sid ? "S" + sid.ToString(CultureInfo.InvariantCulture) : "OWN";
            var a = f.PaidFromAccountId is long pid ? accounts.FirstOrDefault(x => x.AccountId == pid) : PickAccount(accounts, f.BankId);
            var problem = a is null ? NoAccountMessage(f.BankId is long b && banks.TryGetValue(b, out var n) ? n : null, c.Header.CurrencyCode)
                : string.IsNullOrWhiteSpace(a.ErpAccountCode) ? $"Bank account {a.AccountRef} has no GL account code. Set it in Treasury (setup-bank-gl-accounts.sql)." : null;
            return new TrsDisbursePaymentDto(key, f.SourceTypeCode, f.BankId is long bid && banks.TryGetValue(bid, out var bn) ? bn : null, f.FundedAmount,
                a?.AccountId, a?.AccountRef, a?.AccountNo, a?.BankName, a?.ErpAccountCode, f.GlTranSetId, f.StatusCode == "EXECUTED" ? null : problem);
        }).ToList();
        return new TrsDisburseDto(c.Header, c.Parties, c.Sources, c.Rules, c.Header.FundingStatus != "EXECUTED",
            pending.Select(x => x.OverrideReason).FirstOrDefault(x => x is not null), requestedBy, approvedBy, waiting && blocked is null, blocked,
            payments, c.Disbursement.PaymentStatus, c.Disbursement.ExecutionDate,
            await moduleSettings.TextAsync(ModuleSettingCatalog.Codes.TrsSuggestOrder, cancellationToken),
            c.Header.IsReverse ? await TransfersAsync(c, accounts, cancellationToken) : null,
            await GlPreviewAsync(c, accounts, cancellationToken));
    }

    // ---------------------------------------------------------------- GL preview

    /// <summary>
    /// The GL the Treasury step posts, from the saved sources: factoring posts it at Execute (the step's rule, else the action's);
    /// reverse factoring posts it when the last supplier transfer is confirmed: journal 1 the bank drawdown, then one journal per supplier.
    /// </summary>
    private async Task<TrsGlPreviewDto> GlPreviewAsync(Context c, List<TrsPayingAccount> accounts, CancellationToken cancellationToken)
    {
        var h = c.Header;
        var postsWhen = h.IsReverse ? "When the last supplier transfer is confirmed" : "At Execute";
        var lines = c.Fundings.Where(x => x.StatusCode is "RESERVED" or "EXECUTED" && x.FundedAmount != 0).ToList();
        if (lines.Count == 0) return new TrsGlPreviewDto("NONE", null, null, postsWhen, []);
        var gl = await db.Set<TrsBankAccount>().AsNoTracking().ToDictionaryAsync(x => x.AccountId, x => x, cancellationToken);
        string? Gl(TrsDisbursementFunding f) =>
            f.PaidFromAccountId is long pid ? gl.GetValueOrDefault(pid)?.ErpAccountCode?.Trim() : PickAccount(accounts, f.BankId)?.ErpAccountCode?.Trim();
        var missing = lines.Where(f => string.IsNullOrWhiteSpace(Gl(f))).ToList();
        if (missing.Count > 0)
            return new TrsGlPreviewDto("NONE", null, "A paying bank account has no GL account code (see Payment). Set it in Treasury (setup-bank-gl-accounts.sql).", postsWhen, []);

        var today = await businessDay.TodayAsync(cancellationToken);
        string? tranSet;
        List<ProductEventPostingLine> posting1;
        try
        {
            if (!h.IsReverse)
            {
                var (def, plan) = await posting.PlanAsync(ProductActions.TreasuryDisburse, today, cancellationToken,
                    await StepRuleCodeAsync(h.DisbursementId, cancellationToken));
                posting1 = ProductActionPosting.Lines(def, plan, PostingParts(lines.Select(f => (f.SourceTypeCode == "BANK", f.FundedAmount, Gl(f)!))));
                tranSet = lines.Select(x => x.GlTranSetId).FirstOrDefault(x => x is not null);
            }
            else
            {
                var saved = await db.Set<TrsSupplierTransfer>().AsNoTracking().Where(x => x.DisbursementId == h.DisbursementId)
                    .OrderBy(x => x.TransferId).ToListAsync(cancellationToken);
                List<(string Supplier, string Gl, decimal Amount)> transfers;
                if (saved.Count > 0)
                    transfers = [.. saved.Select(t => (t.SupplierName, gl.GetValueOrDefault(t.PaidFromAccountId)?.ErpAccountCode?.Trim() ?? "", t.Amount))];
                else
                {
                    var sellers = c.Parties.Where(x => x.Role == "SELLER").ToList();
                    transfers = [.. Split([.. lines.Select(x => x.FundedAmount)], [.. sellers.Select(x => x.Weight)])
                        .Select(x => (sellers[x.Supplier].Name, Gl(lines[x.Line])!, x.Amount))];
                }
                posting1 = (await ReverseLinesAsync(
                    [.. lines.Where(x => x.SourceTypeCode == "BANK").Select(x => (Gl(x)!, x.FundedAmount))], transfers, today, cancellationToken)).Lines;
                tranSet = saved.Count > 0 && saved.All(x => x.GlTranSetId is not null) ? saved[0].GlTranSetId : null;
            }
        }
        catch (ApexProcessException ex)
        {
            return new TrsGlPreviewDto("NONE", null, GlPostingApi.CleanMessage(ex.Message), postsWhen, []);
        }
        var codes = posting1.Select(x => x.Account).Distinct().ToList();
        var names = await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode))
            .GroupBy(x => x.AccountCode).Select(g => new { g.Key, Name = g.Min(x => x.AccountNameEn) }).ToDictionaryAsync(x => x.Key, x => x.Name, cancellationToken);
        return new TrsGlPreviewDto(tranSet is null ? "PREVIEW" : "POSTED", tranSet, null, postsWhen,
            [.. posting1.Select(x => new TrsGlLineDto(x.JournalNo, x.Account, names.GetValueOrDefault(x.Account), x.Dr, x.Cr, x.Description))]);
    }

    /// <summary>
    /// Reverse factoring's GL, one transaction set (Ahmed, 7 Nov 2026): journal 1 the bank drawdown (the rule of the action Reverse factoring
    /// bank drawdown: DR our account at the bank / CR reverse factoring borrowings), then one journal per supplier transfer (the rule of the
    /// action Reverse factoring supplier transfer: DR reverse factoring receivable / CR the paying account), named after the supplier.
    /// </summary>
    private async Task<(ProductActionDefinition Def, ProductEventPlan Plan, List<ProductEventPostingLine> Lines)> ReverseLinesAsync(
        IReadOnlyList<(string Gl, decimal Amount)> drawdowns, IReadOnlyList<(string Supplier, string Gl, decimal Amount)> transfers, DateOnly date,
        CancellationToken cancellationToken)
    {
        var (dDef, dPlan) = await posting.PlanAsync(ProductActions.ReverseDrawdown, date, cancellationToken);
        var (tDef, tPlan) = await posting.PlanAsync(ProductActions.ReverseTransferConfirm, date, cancellationToken);
        var lines = new List<ProductEventPostingLine>();
        var j = 0;
        if (drawdowns.Count > 0)
        {
            var jn = ++j;
            lines.AddRange(ProductActionPosting.Lines(dDef, dPlan, [.. drawdowns.Select(x => ((string?)x.Gl,
                (Func<string, decimal?>)(code => code == "BANK_DRAWDOWN" ? x.Amount : null)))]).Select(l => l with { JournalNo = jn }));
        }
        foreach (var t in transfers.Where(x => x.Amount != 0))
        {
            var jn = ++j;
            lines.AddRange(ProductActionPosting.Lines(tDef, tPlan, [((string?)t.Gl, code => code == "PAYMENT_AMOUNT" ? t.Amount : null)])
                .Select(l => l with { JournalNo = jn, Description = Cut($"{l.Description} - {t.Supplier}", 240) }));
        }
        return (dDef, dPlan, lines);
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    // ---------------------------------------------------------------- reverse factoring: supplier transfers

    /// <summary>A supplier's account the money can go to: verified, its waiting period passed, in the currency (primary first).</summary>
    private sealed record Payee(long BankAccountId, string BankName, string? Iban, string? AccountNo);

    private async Task<Dictionary<long, Payee>> PayeesAsync(IEnumerable<long> clientIds, string currencyCode, CancellationToken cancellationToken)
    {
        var ids = clientIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var waitingDays = await moduleSettings.BankAccountWaitingDaysAsync(cancellationToken);
        var now = clock.UtcNow;
        var rows = await (from a in db.Set<CrmClientBankAccount>().AsNoTracking()
                          join cu in db.Set<CrmLkpCurrency>() on a.CurrencyId equals cu.CurrencyId
                          where ids.Contains(a.ClientId) && a.StatusCode == CrmClientBankAccount.Verified && cu.CurrencyCode == currencyCode
                          select a).ToListAsync(cancellationToken);
        return rows.Where(a => a.ChangedAt.AddDays(waitingDays) <= now)
            .GroupBy(a => a.ClientId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.IsPrimary).ThenBy(a => a.BankAccountId)
                .Select(a => new Payee(a.BankAccountId, a.BankName, a.Iban, a.AccountNumber)).First());
    }

    /// <summary>
    /// Each line's amount split between the suppliers by their share of the eligible invoices; the last supplier of a line takes the rounding,
    /// so the transfers of a line add up to it exactly.
    /// </summary>
    public static List<(int Line, int Supplier, decimal Amount)> Split(IReadOnlyList<decimal> lines, IReadOnlyList<decimal> weights)
    {
        var result = new List<(int, int, decimal)>();
        var total = weights.Sum();
        for (var l = 0; l < lines.Count; l++)
        {
            var left = lines[l];
            for (var s = 0; s < weights.Count; s++)
            {
                var amount = s == weights.Count - 1 ? left : Money.Round(lines[l] * (total > 0 ? weights[s] / total : 1m / weights.Count), 2);
                left -= amount;
                if (amount != 0) result.Add((l, s, amount));
            }
        }
        return result;
    }

    private async Task<List<TrsSupplierTransferDto>> TransfersAsync(Context c, List<TrsPayingAccount> accounts, CancellationToken cancellationToken)
    {
        var saved = await db.Set<TrsSupplierTransfer>().AsNoTracking().Where(x => x.DisbursementId == c.Header.DisbursementId)
            .OrderBy(x => x.TransferId).ToListAsync(cancellationToken);
        var allAccounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                                 join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                                 select new { a.AccountId, a.AccountRef, b.BankNameEn }).ToListAsync(cancellationToken);
        if (saved.Count > 0)
            return [.. saved.Select(t =>
            {
                var a = allAccounts.FirstOrDefault(x => x.AccountId == t.PaidFromAccountId);
                return new TrsSupplierTransferDto(t.TransferId, t.SupplierClientId, t.SupplierName, t.TaxNumber, t.SupplierBankName, t.SupplierIban,
                    t.SupplierAccountNo, t.Amount, t.CurrencyCode, a?.AccountRef, a?.BankNameEn, t.StatusCode, t.SentAt, t.SentBy, t.BankReference,
                    t.ConfirmedAt, t.ConfirmedBy, t.GlTranSetId, null);
            })];

        // before Execute: what it will send, from the saved lines (or one line for the whole net amount when none is saved yet)
        var sellers = c.Parties.Where(x => x.Role == "SELLER").ToList();
        var payees = await PayeesAsync(sellers.Where(x => x.ClientId is not null).Select(x => x.ClientId!.Value), c.Header.CurrencyCode, cancellationToken);
        var lines = c.Fundings.Where(x => x.StatusCode == "RESERVED" && x.FundedAmount != 0).ToList();
        var amounts = lines.Count > 0 ? lines.Select(x => x.FundedAmount).ToList() : [c.Header.NetAmount];
        return [.. Split(amounts, [.. sellers.Select(x => x.Weight)]).Select(x =>
        {
            var p = sellers[x.Supplier];
            var payee = p.ClientId is long id ? payees.GetValueOrDefault(id) : null;
            var from = lines.Count > 0 ? PickAccount(accounts, lines[x.Line].BankId) : null;
            var problem = payee is not null ? null : p.ClientId is null
                ? $"Tax no. {p.TaxNumber} is not a customer yet: add it in Customer 360 with its bank account."
                : $"{p.Name} has no verified {c.Header.CurrencyCode} bank account that can be paid yet (Customer 360).";
            return new TrsSupplierTransferDto(0, p.ClientId, p.Name, p.TaxNumber, payee?.BankName, payee?.Iban, payee?.AccountNo, x.Amount,
                c.Header.CurrencyCode, from?.AccountRef, from?.BankName, "PLANNED", null, null, null, null, null, null, problem);
        })];
    }

    /// <summary>
    /// Confirm transfers (reverse factoring): our bank confirmed the transfers ticked on the page. Each one posts the rule linked to the
    /// action Reverse factoring supplier transfer (DR reverse factoring receivable / CR the paying bank account) under its own GL
    /// transaction set. All or none: if one posting fails nothing is confirmed. When every transfer is confirmed the payment is EXECUTED.
    /// </summary>
    public async Task<TrsDisburseDto> ConfirmTransfersAsync(long disbursementId, IReadOnlyList<long> transferIds, string? bankReference,
        CancellationToken cancellationToken)
    {
        if (transferIds.Count == 0) throw new BusinessRuleException("Tick at least one transfer to confirm.");
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var transfers = await db.Set<TrsSupplierTransfer>().Where(x => x.DisbursementId == disbursementId && transferIds.Contains(x.TransferId))
            .OrderBy(x => x.TransferId).ToListAsync(cancellationToken);
        if (transfers.Count != transferIds.Distinct().Count()) throw new NotFoundException("A ticked transfer was not found on this disbursement.");
        if (transfers.Any(x => x.StatusCode != TrsSupplierTransfer.Sent)) throw new BusinessRuleException("A ticked transfer is already confirmed. Refresh the page.");
        var d = await db.Set<FctDisbursement>().SingleAsync(x => x.DisbursementId == disbursementId, cancellationToken);
        var reference = string.IsNullOrWhiteSpace(bankReference) ? null : bankReference.Trim()[..Math.Min(100, bankReference.Trim().Length)];
        var now = clock.UtcNow;
        foreach (var t in transfers)
        {
            t.StatusCode = TrsSupplierTransfer.Confirmed;
            t.ConfirmedBy = User;
            t.ConfirmedAt = now;
            t.BankReference = reference;
        }
        await db.SaveChangesAsync(cancellationToken);

        // the last one confirmed: the whole GL of the disbursement posts under one transaction set
        if (!await db.Set<TrsSupplierTransfer>().AnyAsync(x => x.DisbursementId == disbursementId && x.StatusCode == TrsSupplierTransfer.Sent, cancellationToken))
        {
            var all = await db.Set<TrsSupplierTransfer>().Where(x => x.DisbursementId == disbursementId).OrderBy(x => x.TransferId).ToListAsync(cancellationToken);
            var fundings = await db.Set<TrsDisbursementFunding>()
                .Where(x => x.DisbursementId == disbursementId && x.StatusCode == "EXECUTED" && x.FundedAmount != 0).OrderBy(x => x.FundingId).ToListAsync(cancellationToken);
            var ids = all.Select(x => x.PaidFromAccountId).Concat(fundings.Where(x => x.PaidFromAccountId is not null).Select(x => x.PaidFromAccountId!.Value)).ToHashSet();
            var gl = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => ids.Contains(x.AccountId)).ToDictionaryAsync(x => x.AccountId, cancellationToken);
            string Gl(long id) => gl.TryGetValue(id, out var a) && !string.IsNullOrWhiteSpace(a.ErpAccountCode) ? a.ErpAccountCode.Trim()
                : throw new BusinessRuleException($"Bank account {(gl.TryGetValue(id, out var b) ? b.AccountRef : id.ToString(CultureInfo.InvariantCulture))} has no GL account code. Set it in Treasury (setup-bank-gl-accounts.sql).");
            var bank = fundings.Where(x => x.SourceTypeCode == "BANK" && x.PaidFromAccountId is not null).ToList();
            var today = await businessDay.PostingDateAsync(cancellationToken);
            var doc = new ProductActionDocument("DISBURSEMENT", disbursementId.ToString(CultureInfo.InvariantCulture), d.DisbursementNumber, today,
                all[0].CurrencyCode, $"Reverse factoring {d.DisbursementNumber}: drawdown and transfers to {all.Select(x => x.SupplierName).Distinct().Count()} suppliers");
            string ts;
            try
            {
                var (def, plan, lines) = await ReverseLinesAsync([.. bank.Select(x => (Gl(x.PaidFromAccountId!.Value), x.FundedAmount))],
                    [.. all.Select(x => (x.SupplierName, Gl(x.PaidFromAccountId), x.Amount))], today, cancellationToken);
                ts = await posting.PostLinesAsync(plan, lines, def.ModuleCode, "Reverse factoring disbursement", def.CostCenter, def.BusinessLine, doc,
                    cancellationToken);
            }
            catch (ApexProcessException ex)
            {
                throw new BusinessRuleException($"GL posting failed, nothing was confirmed: {GlPostingApi.CleanMessage(ex.Message)}");
            }
            foreach (var t in all) t.GlTranSetId = ts;
            foreach (var f in bank) f.GlTranSetId = ts;
            // each current account keeps its own balance with the GL posting (Ahmed, 11 Dec 2026): the bank drawdowns in, the transfers out
            foreach (var f in bank)
                await TrsAccountBook.MoveAsync(db, f.PaidFromAccountId!.Value, today, f.FundedAmount, TrsAccountBook.BankDrawdown, d.DisbursementNumber,
                    $"Bank drawdown for reverse factoring {d.DisbursementNumber}", ts, cancellationToken);
            foreach (var t in all)
                await TrsAccountBook.MoveAsync(db, t.PaidFromAccountId, today, -t.Amount, TrsAccountBook.SupplierTransfer, d.DisbursementNumber,
                    $"Transfer to {t.SupplierName} - {d.DisbursementNumber}", ts, cancellationToken);
            d.PaymentStatus = "EXECUTED";
            await db.SaveChangesAsync(cancellationToken);
        }
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(disbursementId, cancellationToken);
    }

    // ---------------------------------------------------------------- paying accounts

    /// <summary>Our active bank accounts in the currency, by bank; escrow accounts only when Module Settings lets them pay.</summary>
    private async Task<List<TrsPayingAccount>> PayingAccountsAsync(string currencyCode, CancellationToken cancellationToken)
    {
        var accounts = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
               join b in db.Set<TrsBank>() on a.BankId equals b.BankId
               where a.IsActive && a.CurrencyCode == currencyCode
               orderby a.AccountId
               select new TrsPayingAccount(a.AccountId, a.BankId, b.BankNameEn, a.AccountRef, a.AccountNo, a.AccountTypeCode, a.CurrencyCode, a.ErpAccountCode))
            .ToListAsync(cancellationToken);
        // an escrow account never pays (Ahmed, 19 Dec 2026: the setting that allowed it is removed)
        return CanPay(accounts, false);
    }

    /// <summary>The accounts that may pay: all of them, or all but the escrow accounts.</summary>
    public static List<TrsPayingAccount> CanPay(IEnumerable<TrsPayingAccount> accounts, bool allowEscrow) =>
        [.. accounts.Where(x => allowEscrow || x.AccountTypeCode != "ESCROW")];

    /// <summary>
    /// The account a line is paid from (agreed with Ahmed, 5 Nov 2026: the bank puts the drawdown in our account at that bank and we pay
    /// the client from it): for a bank line our account at that bank, for own funds (no bank) the main operating account. An operating
    /// account comes first, then one with a GL account, then the oldest; an escrow account only when the bank has nothing else.
    /// </summary>
    public static TrsPayingAccount? PickAccount(IReadOnlyList<TrsPayingAccount> accounts, long? bankId) =>
        accounts.Where(x => bankId is null || x.BankId == bankId)
            .Where(x => bankId is not null || x.AccountTypeCode == "OPERATIONAL")
            .OrderBy(x => x.AccountTypeCode switch { "OPERATIONAL" => 0, "ESCROW" => 2, _ => 1 })
            .ThenBy(x => string.IsNullOrWhiteSpace(x.ErpAccountCode) ? 1 : 0)
            .ThenBy(x => x.AccountId)
            .FirstOrDefault();

    private static string NoAccountMessage(string? bankName, string currencyCode) => bankName is null
        ? $"There is no active {currencyCode} operating account to pay own funds from. Add one to TRS_BANK_ACCOUNTS (type OPERATIONAL)."
        : $"We have no active {currencyCode} account at {bankName} to receive the drawdown. Add one to TRS_BANK_ACCOUNTS, or fund from another bank.";

    /// <summary>
    /// The figures of each line for the rule of the Treasury disbursement action: BANK_DRAWDOWN (a bank line only) and PAYMENT_AMOUNT
    /// (every line), with the line's paying GL account for the rule's bank-account lines.
    /// </summary>
    public static IReadOnlyList<(string? BankAccount, Func<string, decimal?> AmountOf)> PostingParts(
        IEnumerable<(bool IsBank, decimal Amount, string GlAccountCode)> lines) =>
        [.. lines.Where(x => x.Amount != 0).Select(x => ((string?)x.GlAccountCode, (Func<string, decimal?>)(code => code switch
        {
            "BANK_DRAWDOWN" => x.IsBank ? x.Amount : 0,
            "PAYMENT_AMOUNT" => x.Amount,
            _ => null,
        })))];

    private async Task<Context> LoadAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var d = await db.Set<FctDisbursement>().AsNoTracking().SingleOrDefaultAsync(x => x.DisbursementId == disbursementId, cancellationToken)
            ?? throw new NotFoundException($"Disbursement {disbursementId} was not found.");
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == d.ClientId)
            .Select(x => new { x.ClientId, x.ClientName, x.GroupName, x.TaxNumber }).SingleOrDefaultAsync(cancellationToken);
        var agreement = d.AgreementId is long aid
            ? await db.Set<FctAgreement>().AsNoTracking().Where(x => x.AgreementId == aid).Select(x => new { x.AgreementNumber, x.FactoringType })
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        var profile = (await TrsFundingProfiles.LoadAsync(db, [disbursementId], cancellationToken)).GetValueOrDefault(disbursementId)
            ?? new TrsFundingProfile(TrsFundingProfiles.Factoring, null, null, TrsFundingProfiles.IsReverse(agreement?.FactoringType));
        var businessLine = profile.BusinessLine;
        var reverse = profile.Reverse;
        var currency = await db.Set<CrmLkpCurrency>().AsNoTracking().Where(x => x.CurrencyId == d.CurrencyId).Select(x => x.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken) ?? "EGP";
        var net = d.NetAmount ?? d.GrossAmount;

        // the invoices of the disbursement: their counterparty (tax number → customer) and the share of the advance each one takes
        var batchIds = db.Set<FctInvoiceBatch>().Where(x => x.DisbursementId == disbursementId).Select(x => x.BatchId);
        // a not-eligible invoice is not financed, so it gives no exposure and no share of the payment
        var invoices = await db.Set<FctInvoice>().AsNoTracking()
            .Where(x => x.DisbursementId == disbursementId || (x.BatchId != null && batchIds.Contains(x.BatchId.Value)))
            .Where(x => x.StatusCode == null || x.StatusCode != "NOT_ELIGIBLE")
            .Select(x => new { x.DebtorId, Amount = x.AdvanceAmount ?? x.FundedAmount ?? x.NetAmount ?? x.GrossAmount, x.ClientInvoiceAt, x.DueAt })
            .ToListAsync(cancellationToken);
        var taxNumbers = invoices.Where(x => x.DebtorId is not null).Select(x => x.DebtorId!.Value.ToString(CultureInfo.InvariantCulture)).Distinct().ToList();
        var counterparties = await db.Set<CrmClient>().AsNoTracking().Where(x => x.TaxNumber != null && taxNumbers.Contains(x.TaxNumber))
            .Select(x => new { x.ClientId, x.ClientName, x.GroupName, x.TaxNumber }).ToListAsync(cancellationToken);
        var byTax = counterparties.GroupBy(x => x.TaxNumber!).ToDictionary(g => g.Key, g => g.First());
        var total = invoices.Sum(x => Math.Max(0, x.Amount));
        // one party per customer; a tax number that is not a customer yet is its own party, not merged with the other unknown ones
        long? CustomerOf(string? tax) => tax is not null && byTax.TryGetValue(tax, out var cp) ? cp.ClientId : null;
        var groups = invoices.Select(x => (Invoice: x, Tax: x.DebtorId?.ToString(CultureInfo.InvariantCulture)))
            .GroupBy(x => CustomerOf(x.Tax) is long id ? $"C{id}" : $"T{x.Tax}")
            .Select(g =>
            {
                var tax = g.First().Tax;
                var clientId = CustomerOf(tax);
                var cp = clientId is long cid ? counterparties.First(x => x.ClientId == cid) : null;
                var name = cp?.ClientName ?? (tax is not null ? $"Tax no. {tax}" : "Unknown counterparty");
                var w = total > 0 ? g.Sum(x => Math.Max(0, x.Invoice.Amount)) / total : (decimal)g.Count() / Math.Max(1, invoices.Count);
                return (ClientId: clientId, Name: name, cp?.GroupName, Weight: w, Tax: cp?.TaxNumber ?? tax);
            }).ToList();
        if (groups.Count == 0) groups.Add((null, reverse ? "Supplier not known yet" : "Debtor not known yet", null, 1m, null));

        var clientName = client?.ClientName ?? $"Client {d.ClientId}";
        var parties = new List<TrsDisbursePartyDto>();
        List<Pair> pairs;
        if (reverse)
        {
            parties.Add(new(d.ClientId, clientName, "DEBTOR", 1m, client?.GroupName, client?.TaxNumber));
            parties.AddRange(groups.Select(g => new TrsDisbursePartyDto(g.ClientId, g.Name, "SELLER", g.Weight, g.GroupName, g.Tax)));
            pairs = [.. groups.Select(g => new Pair(d.ClientId, g.ClientId, g.Weight))];
        }
        else
        {
            parties.AddRange(groups.Select(g => new TrsDisbursePartyDto(g.ClientId, g.Name, "DEBTOR", g.Weight, g.GroupName, g.Tax)));
            parties.Add(new(d.ClientId, clientName, "SELLER", 1m, client?.GroupName, client?.TaxNumber));
            pairs = [.. groups.Select(g => new Pair(g.ClientId, d.ClientId, g.Weight))];
        }
        int? maxTenor = invoices.Where(x => x.ClientInvoiceAt is not null && x.DueAt is not null)
            .Select(x => (int?)(x.DueAt!.Value.Date - x.ClientInvoiceAt!.Value.Date).Days).Max();

        var fundings = await db.Set<TrsDisbursementFunding>().AsNoTracking()
            .Where(x => x.DisbursementId == disbursementId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED"))
            .OrderBy(x => x.FundingId).ToListAsync(cancellationToken);
        var executed = fundings.Where(x => x.StatusCode == "EXECUTED").ToList();
        var status = executed.Count > 0 ? "EXECUTED" : fundings.Count > 0 ? "RESERVED" : "NONE";
        var header = new TrsDisburseHeaderDto(d.DisbursementId, d.DisbursementNumber, d.ClientId, clientName, agreement?.AgreementNumber, businessLine,
            reverse, currency, net, invoices.Count, maxTenor, status, executed.Select(x => x.ExecutedBy).FirstOrDefault(), executed.Select(x => x.ExecutedAt).FirstOrDefault());

        // what each sublimit can still take, leaving out what this disbursement holds itself
        var banks = await db.Set<TrsBank>().AsNoTracking().ToDictionaryAsync(x => x.BankId, x => x.BankNameEn, cancellationToken);
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityStatus != "CLOSED").ToListAsync(cancellationToken);
        var tranches = await db.Set<TrsFacilityTranche>().AsNoTracking().OrderBy(x => x.TrancheName).ToListAsync(cancellationToken);
        var sublimits = await db.Set<TrsFacilitySublimit>().AsNoTracking().OrderBy(x => x.SublimitName).ToListAsync(cancellationToken);
        var scopes = (await db.Set<TrsSublimitScope>().AsNoTracking().ToListAsync(cancellationToken)).ToLookup(x => x.SublimitId, x => x.ScopeValue);
        var others = db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.DisbursementId == null || x.DisbursementId != disbursementId);
        var usage = await others.GroupBy(x => x.SublimitId)
            .Select(g => new { g.Key, Out = g.Sum(x => x.OutstandingChange), Res = g.Sum(x => x.ReservedChange) })
            .ToDictionaryAsync(x => x.Key, x => (x.Out, x.Res), cancellationToken);

        var chosen = fundings.Where(x => x.SublimitId is not null).GroupBy(x => x.SublimitId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var own = fundings.Where(x => x.SublimitId is null).ToList();
        var rules = await db.Set<TrsBankRule>().AsNoTracking().Where(x => x.StatusCode == "ACTIVE").OrderBy(x => x.RuleId).ToListAsync(cancellationToken);

        var sources = new List<TrsDisburseSourceDto>
        {
            new("OWN", "OWN_FUNDS", null, null, null, null, null, null, null, null, own.Sum(x => x.FundedAmount), own.Any(x => x.IsOverrideRequired), []),
        };
        foreach (var f in facilities.Where(x => string.Equals(x.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(x => banks.GetValueOrDefault(x.BankId)).ThenBy(x => x.FacilityRef))
        {
            var node = TrsLimitsService.FacilityNode(f, tranches, sublimits, scopes, usage);
            var ruleIds = rules.Where(r => r.BankId == f.BankId && (r.FacilityId is null || r.FacilityId == f.FacilityId)).Select(r => r.RuleId).ToList();
            foreach (var t in node.Tranches.Where(x => x.StatusCode != "CLOSED"))
            foreach (var s in t.Sublimits.Where(x => x.StatusCode != "CLOSED"))
            {
                var mine = chosen.GetValueOrDefault(s.SublimitId) ?? [];
                var (fit, unavailable) = Availability(f.FacilityStatus, t.StatusCode, s.StatusCode, s.BusinessLines, businessLine, s.Available);
                sources.Add(new($"S{s.SublimitId}", "BANK", f.BankId, banks.GetValueOrDefault(f.BankId), f.FacilityId, f.FacilityRef, t.TrancheName,
                    s.SublimitId, s.SublimitName, s.Available, mine.Sum(x => x.FundedAmount), mine.Any(x => x.IsOverrideRequired), ruleIds, fit, unavailable,
                    s.LimitAmount, s.Outstanding + s.Reserved));
            }
        }

        var bankIds = sources.Where(x => x.BankId is not null).Select(x => x.BankId!.Value).ToHashSet();
        var ruleDtos = await RulesAsync([.. rules.Where(r => bankIds.Contains(r.BankId))], banks, facilities, sublimits, parties, maxTenor, profile,
            disbursementId, cancellationToken);

        // a rule that blocks the bank's money outright for this disbursement makes its lines unavailable, with the rule as the reason
        sources = [.. sources.Select(x => x.Unavailable is null && ruleDtos.FirstOrDefault(r => r.BreachActionCode == "BLOCK" && r.LimitAbove <= 0
                && x.RuleIds.Contains(r.RuleId)) is { } block
            ? x with { Unavailable = block.RuleTypeCode == "EXCLUDE" ? $"Bank rule: {block.Label}." : $"Bank rule: {block.Label}. {block.Detail}" }
            : x)];
        return new Context(d, header, parties, pairs, sources, ruleDtos, fundings);
    }

    /// <summary>
    /// Why a sublimit may or may not fund a disbursement of a business line (agreed with Ahmed, 6 Nov 2026: every sublimit is shown with
    /// its reason). Fit is the reason it may; Unavailable the first thing that stops it.
    /// </summary>
    public static (string? Fit, string? Unavailable) Availability(string facilityStatus, string trancheStatus, string sublimitStatus,
        IReadOnlyList<string> businessLines, string businessLine, decimal available)
    {
        string Lines(IEnumerable<string> codes) => string.Join(", ", codes.Select(TrsLimitsService.LineLabel));
        if (facilityStatus != "ACTIVE") return (null, $"The facility is {facilityStatus.Replace('_', ' ').ToLowerInvariant()}.");
        if (trancheStatus != "ACTIVE") return (null, "The bank has not released this tranche yet.");
        if (sublimitStatus != "ACTIVE") return (null, $"The sublimit is {sublimitStatus.ToLowerInvariant()}.");
        if (businessLines.Count > 0 && !businessLines.Contains(businessLine)) return (null, $"It funds {Lines(businessLines)} only.");
        if (available <= 0) return (null, "Nothing is left to draw.");
        return (businessLines.Count == 0 ? "Funds every business line." : $"Funds {Lines(businessLines)}.", null);
    }

    /// <summary>
    /// The bank rules as they apply to one funding: a factoring disbursement (disbursementId) or, at the consumer finance Supplier payment
    /// step (30 Nov 2026), a finance (loanId). What the funding holds itself is left out.
    /// </summary>
    internal async Task<List<TrsDisburseRuleDto>> RulesAsync(
        List<TrsBankRule> rules, Dictionary<long, string> banks, List<TrsCreditFacility> facilities, List<TrsFacilitySublimit> sublimits,
        List<TrsDisbursePartyDto> parties, int? maxTenor, TrsFundingProfile profile, long? disbursementId, CancellationToken cancellationToken,
        long? loanId = null)
    {
        if (rules.Count == 0) return [];
        var subFacility = sublimits.ToDictionary(x => x.SublimitId, x => x.FacilityId);
        var rows = await db.Set<TrsSublimitMovement>().AsNoTracking()
            .Where(x => disbursementId == null || x.DisbursementId == null || x.DisbursementId != disbursementId)
            .Where(x => loanId == null || x.LoanId == null || x.LoanId != loanId)
            .GroupBy(x => new { x.SublimitId, x.DebtorClientId, x.SellerClientId })
            .Select(g => new { g.Key.SublimitId, g.Key.DebtorClientId, g.Key.SellerClientId, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
            .ToListAsync(cancellationToken);
        var debtorIds = rows.Where(x => x.DebtorClientId is not null).Select(x => x.DebtorClientId!.Value).ToHashSet();
        var groupOf = await db.Set<CrmClient>().AsNoTracking().Where(x => debtorIds.Contains(x.ClientId) && x.GroupName != null)
            .ToDictionaryAsync(x => x.ClientId, x => x.GroupName!, cancellationToken);
        var subjectIds = rules.Where(x => x.SubjectClientId is not null).Select(x => x.SubjectClientId!.Value).ToHashSet();
        var subjectNames = await db.Set<CrmClient>().AsNoTracking().Where(x => subjectIds.Contains(x.ClientId))
            .ToDictionaryAsync(x => x.ClientId, x => x.ClientName, cancellationToken);

        // business line, product and client segment rules: what the bank holds of each other disbursement, and what each one is
        var productNames = await db.Set<AdmProduct>().AsNoTracking().ToDictionaryAsync(x => x.ProductCode, x => x.ProductNameEn, cancellationToken);
        var dimensions = rules.Any(x => TrsFundingProfiles.IsDimension(x.SubjectTypeCode));
        var byDisbursement = dimensions
            ? await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.DisbursementId != null && (disbursementId == null || x.DisbursementId != disbursementId))
                .GroupBy(x => new { x.SublimitId, x.DisbursementId })
                .Select(g => new { g.Key.SublimitId, DisbursementId = g.Key.DisbursementId!.Value, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
                .ToListAsync(cancellationToken)
            : [];
        var profiles = await TrsFundingProfiles.LoadAsync(db, byDisbursement.Select(x => x.DisbursementId), cancellationToken);
        // the consumer finances the banks fund (30 Nov 2026): their business line, product and segment come from the finance
        var byLoan = dimensions
            ? await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.LoanId != null && (loanId == null || x.LoanId != loanId))
                .GroupBy(x => new { x.SublimitId, x.LoanId })
                .Select(g => new { g.Key.SublimitId, LoanId = g.Key.LoanId!.Value, Amount = g.Sum(x => x.OutstandingChange + x.ReservedChange) })
                .ToListAsync(cancellationToken)
            : [];
        var loanProfiles = await TrsFundingProfiles.LoadLoansAsync(db, byLoan.Select(x => x.LoanId), cancellationToken);
        var heldBy = byDisbursement.Select(x => (x.SublimitId, Profile: profiles.GetValueOrDefault(x.DisbursementId), x.Amount))
            .Concat(byLoan.Select(x => (x.SublimitId, Profile: loanProfiles.GetValueOrDefault(x.LoanId), x.Amount))).ToList();

        var result = new List<TrsDisburseRuleDto>();
        foreach (var r in rules)
        {
            var bankName = banks.GetValueOrDefault(r.BankId) ?? $"Bank {r.BankId}";
            var inScope = facilities.Where(f => f.BankId == r.BankId && (r.FacilityId is null || f.FacilityId == r.FacilityId)).Select(f => f.FacilityId).ToHashSet();
            var scoped = rows.Where(x => subFacility.TryGetValue(x.SublimitId, out var fid) && inScope.Contains(fid)).ToList();
            var role = r.SubjectTypeCode == "SELLER" ? "SELLER" : "DEBTOR";
            var reverse = profile.Reverse;
            var dimension = TrsFundingProfiles.IsDimension(r.SubjectTypeCode);
            string Who() => r.SubjectTypeCode switch
            {
                "BUSINESS_LINE" or "PRODUCT" or "CLIENT_SEGMENT" => TrsFundingProfiles.Describe(r.SubjectTypeCode, r.SubjectValue, productNames),
                "DEBTOR_GROUP" => r.SubjectValue is null ? "any debtor group" : $"debtor group {r.SubjectValue}",
                // in reverse factoring the debtor is the buyer (our client) and the sellers are its suppliers (Ahmed, 7 Nov 2026)
                _ => r.SubjectClientId is long id ? subjectNames.GetValueOrDefault(id) ?? $"client {id}"
                    : role == "SELLER" ? (reverse ? "any supplier (seller)" : "any seller") : reverse ? "the buyer (debtor)" : "any debtor",
            };

            // the parties this rule looks at, with this disbursement's share (weight) and what they already hold of the bank's money
            var subjects = r.SubjectTypeCode == "DEBTOR_GROUP"
                ? parties.Where(p => p.Role == "DEBTOR" && p.GroupName is not null).GroupBy(p => p.GroupName!)
                    .Select(g => (Key: g.Key, Name: g.Key, Weight: g.Sum(p => p.Weight),
                        Held: scoped.Where(x => x.DebtorClientId is long id && groupOf.GetValueOrDefault(id) == g.Key).Sum(x => x.Amount))).ToList()
                : parties.Where(p => p.Role == role && p.ClientId is not null).GroupBy(p => p.ClientId!.Value)
                    .Select(g => (Key: g.Key.ToString(CultureInfo.InvariantCulture), Name: g.First().Name, Weight: g.Sum(p => p.Weight),
                        Held: scoped.Where(x => (role == "SELLER" ? x.SellerClientId : x.DebtorClientId) == g.Key).Sum(x => x.Amount))).ToList();
            if (r.SubjectClientId is long sid) subjects = [.. subjects.Where(x => x.Key == sid.ToString(CultureInfo.InvariantCulture))];
            if (r.SubjectTypeCode == "DEBTOR_GROUP" && r.SubjectValue is string sv) subjects = [.. subjects.Where(x => x.Key == sv)];
            var mine = dimension ? profile.Member(r.SubjectTypeCode) : null;
            if (dimension)
            {
                // the whole disbursement is the one business line, product or segment: weight 1 when it is the rule's, else not covered
                var held = heldBy.Where(x => subFacility.TryGetValue(x.SublimitId, out var fid) && inScope.Contains(fid)
                    && x.Profile is { } p && p.Member(r.SubjectTypeCode) == r.SubjectValue).Sum(x => x.Amount);
                subjects = r.SubjectValue is not null && mine == r.SubjectValue ? [(r.SubjectValue, Who(), 1m, held)] : [];
            }
            var notThis = !dimension ? null
                : mine is null ? $"This disbursement has no {TrsLimitsService.SubjectTypes.First(x => x.Value == r.SubjectTypeCode).Label.ToLowerInvariant()} set; the rule does not apply."
                : $"This disbursement is {TrsFundingProfiles.Describe(r.SubjectTypeCode, mine, productNames)}, not {Who()}.";

            string label;
            decimal? limit = null, warn = null;
            string detail;
            switch (r.RuleTypeCode)
            {
                case "EXCLUDE":
                    label = $"Exclude {Who()}";
                    var hit = r.SubjectClientId is null && r.SubjectValue is null ? [] : subjects;
                    if (dimension && hit.Count > 0) { limit = 0; detail = $"{bankName} does not fund {Who()}; this disbursement is {Who()}."; }
                    else if (hit.Count > 0) { limit = 0; detail = $"{hit[0].Name} may not be financed with {bankName}'s money."; }
                    else detail = notThis ?? "No excluded party in this disbursement.";
                    break;
                case "MAX_TENOR":
                    label = $"Invoice tenor at most {r.MaxTenorDays} days";
                    if (maxTenor is int t && r.MaxTenorDays is int m && t > m) { limit = 0; detail = $"An invoice runs {t} days, above {m}."; }
                    else detail = maxTenor is int t2 ? $"Longest invoice: {t2} days." : "No invoice dates to check.";
                    break;
                default:
                    var pool = scoped.Sum(x => x.Amount);
                    var facilityLimits = facilities.Where(f => inScope.Contains(f.FacilityId)).Sum(f => f.ApprovedLimit);
                    var denominator = r.BasisCode == "FACILITY_LIMIT" ? facilityLimits : pool;
                    label = r.LimitPct is decimal lp
                        ? $"{Cap(Who())} at most {lp:0.##}% of the {(r.BasisCode == "FACILITY_LIMIT" ? "facility limit" : "funded pool")}"
                        : $"{Cap(Who())} at most {r.LimitAmount:N0}";
                    (decimal Cap, string Name, decimal Held)? tight = null;
                    foreach (var s in subjects)
                    {
                        var c = Min(r.LimitPct is decimal p ? PctCap(p / 100, r.BasisCode, s.Weight, s.Held, pool, facilityLimits) : null,
                            r.LimitAmount is decimal a && s.Weight > 0 ? (a - s.Held) / s.Weight : null);
                        if (c is decimal cv && (tight is null || cv < tight.Value.Cap)) tight = (cv, s.Name, s.Held);
                        if (r.WarningPct is decimal wp && PctCap(wp / 100, r.BasisCode, s.Weight, s.Held, pool, facilityLimits) is decimal wc)
                            warn = Min(warn, Whole(wc));
                    }
                    if (tight is { } tt)
                    {
                        limit = Whole(tt.Cap);
                        var pct = denominator > 0 ? $" ({tt.Held / denominator * 100:0.0}%)" : "";
                        detail = dimension
                            ? $"{Cap(Who())} holds {tt.Held:N0}{pct} of {bankName}'s money now; this disbursement is {Who()} too."
                            : $"{tt.Name} holds {tt.Held:N0}{pct} of {bankName}'s money now.";
                    }
                    else detail = notThis ?? (subjects.Count == 0 ? "No party of this disbursement is covered." : "This disbursement cannot breach it.");
                    break;
            }
            result.Add(new TrsDisburseRuleDto(r.RuleId, r.BankId, bankName, r.FacilityId, r.RuleTypeCode, label, r.BreachActionCode, limit, warn, detail));
        }
        return result;
    }

    /// <summary>
    /// The most x this disbursement may draw before party p (weight w, holding e) passes L of the basis. On the funded pool P the pool
    /// grows with x: e + w·x ≤ L·(P + x), so x ≤ (L·P − e)/(w − L), and there is no cap when w ≤ L. On the facility limit F: x ≤ (L·F − e)/w.
    /// </summary>
    public static decimal? PctCap(decimal limit, string basis, decimal weight, decimal held, decimal pool, decimal facilityLimits)
    {
        if (weight <= 0) return null;
        if (basis == "FACILITY_LIMIT") return (limit * facilityLimits - held) / weight;
        return weight <= limit ? null : (limit * pool - held) / (weight - limit);
    }

    private static decimal? Min(decimal? a, decimal? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);

    private static decimal Whole(decimal x) => Math.Max(0, Math.Floor(x));

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---------------------------------------------------------------- save (reserve)

    /// <summary>
    /// One party's details for the popup: the client by <paramref name="clientId"/>, or a counterparty not yet a customer by its
    /// <paramref name="taxNumber"/>. The client's own popup lists every invoice; a counterparty's lists the invoices on its tax number.
    /// </summary>
    public async Task<TrsDisbursePartyDetailDto> PartyAsync(long disbursementId, long? clientId, string? taxNumber, CancellationToken cancellationToken)
    {
        var c = await LoadAsync(disbursementId, cancellationToken);
        var party = c.Parties.FirstOrDefault(p => clientId is long id ? p.ClientId == id : p.ClientId is null && p.TaxNumber == taxNumber)
            ?? throw new NotFoundException("This party is not on the disbursement.");
        var isClient = party.ClientId == c.Header.ClientId;
        var customer = party.ClientId is long pid
            ? await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == pid).Select(x => new { ClientCode = x.ClientNumber, x.TaxNumber })
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        var tax = customer?.TaxNumber ?? party.TaxNumber;

        var batchIds = db.Set<FctInvoiceBatch>().Where(x => x.DisbursementId == disbursementId).Select(x => x.BatchId);
        var q = db.Set<FctInvoice>().AsNoTracking()
            .Where(x => x.DisbursementId == disbursementId || (x.BatchId != null && batchIds.Contains(x.BatchId.Value)));
        if (!isClient)
        {
            long? t = long.TryParse(tax, NumberStyles.None, CultureInfo.InvariantCulture, out var tn) ? tn : null;
            q = t is null ? q.Where(x => x.DebtorId == null) : q.Where(x => x.DebtorId == t);
        }
        var invoices = await q.OrderBy(x => x.DueAt).ThenBy(x => x.InvoiceId)
            .Select(x => new TrsPartyInvoiceDto(x.InvoiceId, x.InvoiceNumber, x.ClientInvoiceNumber, x.ClientInvoiceAt, x.DueAt, x.GrossAmount,
                x.AdvanceAmount ?? x.FundedAmount ?? x.NetAmount ?? x.GrossAmount, x.StatusCode, x.IneligibleReason))
            .ToListAsync(cancellationToken);

        var accounts = new List<TrsPartyBankAccountDto>();
        if (party.ClientId is long cid)
        {
            var waitingDays = await moduleSettings.BankAccountWaitingDaysAsync(cancellationToken);
            var now = clock.UtcNow;
            var currencies = await db.Set<CrmLkpCurrency>().AsNoTracking().ToDictionaryAsync(x => x.CurrencyId, x => x.CurrencyCode, cancellationToken);
            var rows = await db.Set<CrmClientBankAccount>().AsNoTracking().Where(x => x.ClientId == cid)
                .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.BankAccountId).ToListAsync(cancellationToken);
            accounts.AddRange(rows.Select(a =>
            {
                var from = a.ChangedAt.AddDays(waitingDays);
                return new TrsPartyBankAccountDto(a.BankAccountId, a.BankName, a.BranchName, a.AccountNumber, a.Iban, a.AccountHolderName,
                    currencies.GetValueOrDefault(a.CurrencyId, "?"), a.IsPrimary, a.StatusCode,
                    a.StatusCode == CrmClientBankAccount.Verified && from <= now, from);
            }));
        }
        var payTo = accounts.Where(x => x.IsPayable && x.CurrencyCode == c.Header.CurrencyCode).OrderByDescending(x => x.IsPrimary).FirstOrDefault();

        // the seller receives the money: the supplier in reverse factoring, the client in factoring
        decimal? receive = party.Role == "SELLER" ? Money.Round(c.Header.NetAmount * party.Weight, 2) : null;
        return new TrsDisbursePartyDetailDto(party.ClientId, party.Name, party.Role, tax, customer?.ClientCode, c.Header.CurrencyCode, party.Weight,
            invoices, invoices.Sum(x => x.Amount),
            invoices.Where(x => !string.Equals(x.StatusCode, "NOT_ELIGIBLE", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Amount), receive,
            accounts, payTo is null ? null : payTo.Iban ?? payTo.AccountNumber);
    }

    public async Task<TrsDisburseDto> SaveAsync(long disbursementId, TrsDisburseFormDto dto, CancellationToken cancellationToken)
    {
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var current = await db.Set<TrsDisbursementFunding>()
            .Where(x => x.DisbursementId == disbursementId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).ToListAsync(cancellationToken);
        if (current.Any(x => x.StatusCode == "EXECUTED")) throw new BusinessRuleException("The source of funds is already executed and cannot be changed.");
        await ReleaseAsync(current, cancellationToken);

        var c = await LoadAsync(disbursementId, cancellationToken);
        var lines = (dto.Lines ?? []).GroupBy(x => x.SublimitId).Select(g => (SublimitId: g.Key, Amount: Money.Round(g.Sum(x => x.Amount), 3))).ToList();
        if (lines.Any(x => x.Amount < 0)) throw new BusinessRuleException("An amount cannot be negative.");
        lines = [.. lines.Where(x => x.Amount > 0)];
        var total = lines.Sum(x => x.Amount);
        if (total > c.Header.NetAmount + Tolerance)
            throw new BusinessRuleException($"The sources add up to {total:N2}, above the net amount of {c.Header.NetAmount:N2}.");

        var picked = new List<(TrsDisburseSourceDto Source, decimal Amount)>();
        foreach (var (sublimitId, amount) in lines)
        {
            var s = c.Sources.FirstOrDefault(x => x.SublimitId == sublimitId)
                ?? throw new BusinessRuleException("A chosen sublimit cannot fund this disbursement (another currency, or it is closed).");
            if (s.Unavailable is string why) throw new BusinessRuleException($"{Path(s)} cannot fund this disbursement. {why}");
            if (s.Available is decimal av && amount > av + Tolerance)
                throw new BusinessRuleException($"{Path(s)}: at most {av:N2} is available.");
            picked.Add((s, amount));
        }

        var needsOverride = new HashSet<string>();
        foreach (var r in c.Rules.Where(x => x.LimitAbove is not null))
        {
            var covered = picked.Where(x => x.Source.RuleIds.Contains(r.RuleId)).ToList();
            var sum = covered.Sum(x => x.Amount);
            if (sum <= r.LimitAbove!.Value + Tolerance) continue;
            if (r.BreachActionCode == "BLOCK")
                throw new BusinessRuleException($"{r.BankName}: {r.Label}. At most {r.LimitAbove:N0} can come from this bank for this disbursement. {r.Detail}");
            if (r.BreachActionCode == "OVERRIDE") foreach (var x in covered) needsOverride.Add(x.Source.SourceKey);
        }
        var reason = string.IsNullOrWhiteSpace(dto.OverrideReason) ? null : dto.OverrideReason.Trim();
        if (needsOverride.Count > 0 && reason is null)
            throw BusinessValidationException.For("overrideReason", "A bank rule needs an override. Enter the reason, then a second user approves it.");

        var now = clock.UtcNow;
        var fundings = picked.Select(p => new TrsDisbursementFunding
        {
            DisbursementId = disbursementId, SourceTypeCode = p.Source.SourceTypeCode, SublimitId = p.Source.SublimitId, FacilityId = p.Source.FacilityId,
            BankId = p.Source.BankId, FundedAmount = p.Amount, StatusCode = "RESERVED", IsOverrideRequired = needsOverride.Contains(p.Source.SourceKey),
            OverrideReason = needsOverride.Contains(p.Source.SourceKey) ? reason : null, ChangedBy = User, ChangedAt = now,
        }).ToList();
        db.Set<TrsDisbursementFunding>().AddRange(fundings);
        await db.SaveChangesAsync(cancellationToken);

        var facilityIds = fundings.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, cancellationToken);
        var today = DateOnly.FromDateTime(now);
        foreach (var f in fundings.Where(x => x.SublimitId is not null))
        {
            foreach (var (pair, share) in Split(c.Pairs, f.FundedAmount))
                db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
                {
                    SublimitId = f.SublimitId!.Value, MovementTypeCode = "RESERVE", MovementDate = today, ReservedChange = share, DisbursementId = disbursementId,
                    FundingId = f.FundingId, DebtorClientId = pair.DebtorClientId, SellerClientId = pair.SellerClientId,
                    Notes = $"Treasury Disburse {c.Header.DisbursementNumber}",
                });
            var fac = facilities[f.FacilityId!.Value];
            fac.ReservedBalance += f.FundedAmount;
            fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(disbursementId, cancellationToken);
    }

    /// <summary>Gives back the room the disbursement held: a RELEASE movement for every reservation, and the facility's reserved balance.</summary>
    private async Task ReleaseAsync(List<TrsDisbursementFunding> fundings, CancellationToken cancellationToken)
    {
        var reserved = fundings.Where(x => x.StatusCode == "RESERVED").ToList();
        if (reserved.Count == 0) return;
        var ids = reserved.Select(x => x.FundingId).ToList();
        var held = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.FundingId != null && ids.Contains(x.FundingId.Value))
            .GroupBy(x => new { x.FundingId, x.SublimitId, x.DebtorClientId, x.SellerClientId, x.DisbursementId })
            .Select(g => new { g.Key.FundingId, g.Key.SublimitId, g.Key.DebtorClientId, g.Key.SellerClientId, g.Key.DisbursementId, Res = g.Sum(x => x.ReservedChange) })
            .ToListAsync(cancellationToken);
        var facilityIds = reserved.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow);
        foreach (var h in held.Where(x => x.Res != 0))
            db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
            {
                SublimitId = h.SublimitId, MovementTypeCode = "RELEASE", MovementDate = today, ReservedChange = -h.Res, DisbursementId = h.DisbursementId,
                FundingId = h.FundingId, DebtorClientId = h.DebtorClientId, SellerClientId = h.SellerClientId, Notes = "Source of funds changed",
            });
        foreach (var f in reserved)
        {
            f.StatusCode = "RELEASED";
            f.ChangedBy = User;
            f.ChangedAt = clock.UtcNow;
            if (f.FacilityId is long fid && facilities.TryGetValue(fid, out var fac))
            {
                fac.ReservedBalance = Math.Max(0, fac.ReservedBalance - f.FundedAmount);
                fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Splits an amount over the debtor and seller pairs by weight; the last pair takes the rounding difference.</summary>
    private static IEnumerable<(Pair Pair, decimal Share)> Split(List<Pair> pairs, decimal amount)
    {
        var weight = pairs.Sum(x => x.Weight);
        var left = amount;
        for (var i = 0; i < pairs.Count; i++)
        {
            var share = i == pairs.Count - 1 ? left : Money.Round(amount * (weight > 0 ? pairs[i].Weight / weight : 1m / pairs.Count), 3);
            left -= share;
            if (share != 0) yield return (pairs[i], share);
        }
    }

    private static string Path(TrsDisburseSourceDto s) => s.SublimitId is null ? "Own funds" : $"{s.BankName} › {s.TrancheName} › {s.SublimitName}";

    // ---------------------------------------------------------------- override and execute

    public async Task<TrsDisburseDto> ApproveOverrideAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var pending = await db.Set<TrsDisbursementFunding>()
            .Where(x => x.DisbursementId == disbursementId && x.StatusCode == "RESERVED" && x.IsOverrideRequired && x.OverrideApprovedBy == null)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) throw new BusinessRuleException("No override is waiting for approval.");
        if (await OverrideNeedsSecondUserAsync(cancellationToken) && pending.Any(x => string.Equals(x.ChangedBy, User, StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException("You chose these sources; another user must approve the override.");
        foreach (var f in pending)
        {
            f.OverrideApprovedBy = User;
            f.OverrideApprovedAt = clock.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(disbursementId, cancellationToken);
    }

    public async Task<TrsDisburseDto> ExecuteAsync(long disbursementId, CancellationToken cancellationToken)
    {
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var c = await LoadAsync(disbursementId, cancellationToken);
        if (c.Header.FundingStatus == "EXECUTED") throw new BusinessRuleException("The source of funds is already executed.");
        var fundings = await db.Set<TrsDisbursementFunding>().Where(x => x.DisbursementId == disbursementId && x.StatusCode == "RESERVED")
            .ToListAsync(cancellationToken);
        if (fundings.Count == 0) throw new BusinessRuleException("Choose and save the source of funds first.");
        var total = fundings.Sum(x => x.FundedAmount);
        if (Math.Abs(total - c.Header.NetAmount) > Tolerance)
            throw new BusinessRuleException($"The sources add up to {total:N2}; they must equal the net amount of {c.Header.NetAmount:N2}.");
        if (fundings.Any(x => x.IsOverrideRequired && x.OverrideApprovedBy is null))
            throw new BusinessRuleException("A bank rule override is waiting for a second user's approval.");

        var ids = fundings.Select(x => x.FundingId).ToList();
        var held = await db.Set<TrsSublimitMovement>().AsNoTracking().Where(x => x.FundingId != null && ids.Contains(x.FundingId.Value))
            .GroupBy(x => new { x.FundingId, x.SublimitId, x.DebtorClientId, x.SellerClientId })
            .Select(g => new { g.Key.FundingId, g.Key.SublimitId, g.Key.DebtorClientId, g.Key.SellerClientId, Res = g.Sum(x => x.ReservedChange) })
            .ToListAsync(cancellationToken);
        var facilityIds = fundings.Where(x => x.FacilityId is not null).Select(x => x.FacilityId!.Value).ToHashSet();
        var facilities = await db.Set<TrsCreditFacility>().Where(x => facilityIds.Contains(x.FacilityId)).ToDictionaryAsync(x => x.FacilityId, cancellationToken);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        foreach (var h in held.Where(x => x.Res != 0))
            db.Set<TrsSublimitMovement>().Add(new TrsSublimitMovement
            {
                SublimitId = h.SublimitId, MovementTypeCode = "DRAWDOWN", MovementDate = today, ReservedChange = -h.Res, OutstandingChange = h.Res,
                DisbursementId = disbursementId, FundingId = h.FundingId, DebtorClientId = h.DebtorClientId, SellerClientId = h.SellerClientId,
                Notes = $"Treasury Disburse {c.Header.DisbursementNumber}",
            });
        foreach (var f in fundings)
        {
            f.StatusCode = "EXECUTED";
            f.ExecutedBy = User;
            f.ExecutedAt = now;
            if (f.FacilityId is long fid && facilities.TryGetValue(fid, out var fac))
            {
                fac.ReservedBalance = Math.Max(0, fac.ReservedBalance - f.FundedAmount);
                fac.OutstandingBalance += f.FundedAmount;
                fac.AvailableBalance = Math.Max(0, fac.ApprovedLimit - fac.OutstandingBalance - fac.ReservedBalance);
            }
        }
        await PayAsync(c, fundings, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(disbursementId, cancellationToken);
    }

    /// <summary>
    /// Execute's payment (Treasury step 3, agreed with Ahmed, 5 Nov 2026): each line is paid from its account; the GL entries come from the
    /// rule linked to the action Treasury disbursement (the drawdown into our account at the bank, and the payment to the client); the
    /// invoices become FUNDED and the disbursement DISBURSED. It runs in Execute's transaction: no rule or a GL error saves nothing.
    /// </summary>
    private async Task PayAsync(Context c, List<TrsDisbursementFunding> fundings, DateTime now, CancellationToken cancellationToken)
    {
        if (c.Header.IsReverse)
        {
            await SendTransfersAsync(c, fundings, now, cancellationToken);
            return;
        }
        var h = c.Header;
        var accounts = await PayingAccountsAsync(h.CurrencyCode, cancellationToken);
        var bankNames = c.Sources.Where(x => x.BankId is not null).GroupBy(x => x.BankId!.Value).ToDictionary(g => g.Key, g => g.First().BankName);
        var paid = new List<(TrsDisbursementFunding Funding, TrsPayingAccount Account)>();
        foreach (var f in fundings.Where(x => x.FundedAmount != 0))
        {
            var a = PickAccount(accounts, f.BankId)
                ?? throw new BusinessRuleException(NoAccountMessage(f.BankId is long b && bankNames.TryGetValue(b, out var n) ? n : null, h.CurrencyCode));
            if (string.IsNullOrWhiteSpace(a.ErpAccountCode))
                throw new BusinessRuleException($"Bank account {a.AccountRef} has no GL account code. Set it in Treasury (setup-bank-gl-accounts.sql).");
            paid.Add((f, a));
        }

        var today = await businessDay.PostingDateAsync(cancellationToken);
        var doc = new ProductActionDocument("DISBURSEMENT", h.DisbursementId.ToString(CultureInfo.InvariantCulture), h.DisbursementNumber, today,
            h.CurrencyCode, $"Treasury disbursement {h.DisbursementNumber} to {h.ClientName}");
        string ts;
        try
        {
            // the rule the Treasury Disburse step names in the workflow (finova:ruleCode), else the rule linked to the action
            ts = await posting.PostAsync(ProductActions.TreasuryDisburse, doc,
                PostingParts(paid.Select(x => (x.Funding.SourceTypeCode == "BANK", x.Funding.FundedAmount, x.Account.ErpAccountCode!.Trim()))), cancellationToken,
                await StepRuleCodeAsync(h.DisbursementId, cancellationToken));
        }
        catch (ApexProcessException ex)
        {
            // no rule, a closed period, an unknown account...: shown as it is; nothing of Execute is kept
            throw new BusinessRuleException($"GL posting failed, nothing was executed: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        foreach (var (f, a) in paid)
        {
            f.PaidFromAccountId = a.AccountId;
            f.GlTranSetId = ts;
            // each current account keeps its own balance with the GL posting (Ahmed, 11 Dec 2026): a bank line is drawn into it, then paid out
            if (f.SourceTypeCode == "BANK")
                await TrsAccountBook.MoveAsync(db, a.AccountId, today, f.FundedAmount, TrsAccountBook.BankDrawdown, h.DisbursementNumber,
                    $"Bank drawdown for disbursement {h.DisbursementNumber}", ts, cancellationToken);
            await TrsAccountBook.MoveAsync(db, a.AccountId, today, -f.FundedAmount, TrsAccountBook.FactoringPayment, h.DisbursementNumber,
                $"Paid to {h.ClientName} - disbursement {h.DisbursementNumber}", ts, cancellationToken);
        }

        await DisbursedAsync(h, paid, "EXECUTED", now, cancellationToken);
    }

    /// <summary>The disbursement is paid (or, in reverse factoring, its transfers are sent) and its invoices are funded.</summary>
    private async Task DisbursedAsync(TrsDisburseHeaderDto h, List<(TrsDisbursementFunding Funding, TrsPayingAccount Account)> paid, string paymentStatus,
        DateTime now, CancellationToken cancellationToken)
    {
        var today = await businessDay.PostingDateAsync(cancellationToken);
        // the account that pays most is the remitting account
        var d = await db.Set<FctDisbursement>().SingleAsync(x => x.DisbursementId == h.DisbursementId, cancellationToken);
        var main = paid.OrderByDescending(x => x.Funding.FundedAmount).Select(x => x.Account).FirstOrDefault();
        d.StatusCode = "DISBURSED";
        d.PaymentStatus = paymentStatus;
        d.ValueDate ??= today;
        d.ExecutionDate = today;
        d.ExecutionTimeAt = now;
        if (main is not null)
        {
            d.RemittingBank = string.Join(", ", paid.Select(x => x.Account.BankName).Distinct());
            d.RemittingAccount = main.AccountNo.Length > 50 ? main.AccountNo[..50] : main.AccountNo;
        }

        // the invoices the disbursement finances (all but the rejected ones) are funded with their advance
        var batchIds = db.Set<FctInvoiceBatch>().Where(x => x.DisbursementId == h.DisbursementId).Select(x => x.BatchId);
        var invoices = await db.Set<FctInvoice>()
            .Where(x => x.DisbursementId == h.DisbursementId || (x.BatchId != null && batchIds.Contains(x.BatchId.Value)))
            .ToListAsync(cancellationToken);
        foreach (var i in invoices.Where(x => CrmRepaymentSchedule.Normalize(x.StatusCode) != "NOT_ELIGIBLE"))
        {
            var funded = i.AdvanceAmount ?? i.FundedAmount ?? i.NetAmount ?? i.GrossAmount;
            i.StatusCode = "FUNDED";
            i.FundedAmount = funded;
            i.UnfundedAmount = Math.Max(0, i.GrossAmount - funded);
            i.FundingDate = today;
        }
    }

    /// <summary>
    /// Execute in reverse factoring (agreed with Ahmed, 7 Nov 2026): each line is sent to the suppliers by their share, one SENT transfer
    /// per supplier and line, to the supplier's payable bank account. No GL posts yet: the drawdown and every supplier's payment post
    /// together, under one transaction set, when the last transfer is confirmed.
    /// </summary>
    private async Task SendTransfersAsync(Context c, List<TrsDisbursementFunding> fundings, DateTime now, CancellationToken cancellationToken)
    {
        var h = c.Header;
        var accounts = await PayingAccountsAsync(h.CurrencyCode, cancellationToken);
        var bankNames = c.Sources.Where(x => x.BankId is not null).GroupBy(x => x.BankId!.Value).ToDictionary(g => g.Key, g => g.First().BankName);
        var paid = new List<(TrsDisbursementFunding Funding, TrsPayingAccount Account)>();
        foreach (var f in fundings.Where(x => x.FundedAmount != 0))
        {
            var a = PickAccount(accounts, f.BankId)
                ?? throw new BusinessRuleException(NoAccountMessage(f.BankId is long b && bankNames.TryGetValue(b, out var n) ? n : null, h.CurrencyCode));
            if (string.IsNullOrWhiteSpace(a.ErpAccountCode))
                throw new BusinessRuleException($"Bank account {a.AccountRef} has no GL account code. Set it in Treasury (setup-bank-gl-accounts.sql).");
            paid.Add((f, a));
        }

        // every supplier needs an account the money can go to
        var sellers = c.Parties.Where(x => x.Role == "SELLER").ToList();
        var payees = await PayeesAsync(sellers.Where(x => x.ClientId is not null).Select(x => x.ClientId!.Value), h.CurrencyCode, cancellationToken);
        var missing = sellers.Where(x => x.ClientId is not long id || !payees.ContainsKey(id)).Select(x => x.Name).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException($"No verified {h.CurrencyCode} bank account that can be paid for: {string.Join(", ", missing)}. "
                + "Add and verify it in Customer 360, then Execute again.");

        // nothing posts yet; the GL must be ready for the last confirmation, so a missing rule stops Execute now
        try
        {
            var split = Split([.. paid.Select(p => p.Funding.FundedAmount)], [.. sellers.Select(p => p.Weight)]);
            await ReverseLinesAsync([.. paid.Where(x => x.Funding.SourceTypeCode == "BANK").Select(x => (x.Account.ErpAccountCode!.Trim(), x.Funding.FundedAmount))],
                [.. split.Select(x => (sellers[x.Supplier].Name, paid[x.Line].Account.ErpAccountCode!.Trim(), x.Amount))], await businessDay.PostingDateAsync(cancellationToken), cancellationToken);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"The GL of reverse factoring is not ready, nothing was executed: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        foreach (var (f, a) in paid) f.PaidFromAccountId = a.AccountId;

        foreach (var x in Split([.. paid.Select(p => p.Funding.FundedAmount)], [.. sellers.Select(p => p.Weight)]))
        {
            var (f, a) = paid[x.Line];
            var p = sellers[x.Supplier];
            var payee = payees[p.ClientId!.Value];
            db.Set<TrsSupplierTransfer>().Add(new TrsSupplierTransfer
            {
                DisbursementId = h.DisbursementId, FundingId = f.FundingId, SupplierClientId = p.ClientId, SupplierName = p.Name, TaxNumber = p.TaxNumber,
                SupplierBankAccountId = payee.BankAccountId, SupplierBankName = payee.BankName, SupplierIban = payee.Iban, SupplierAccountNo = payee.AccountNo,
                PaidFromAccountId = a.AccountId, Amount = x.Amount, CurrencyCode = h.CurrencyCode, StatusCode = TrsSupplierTransfer.Sent,
                SentBy = User, SentAt = now,
            });
        }
        await DisbursedAsync(h, paid, "SENT", now, cancellationToken);
    }

    /// <summary>The product event rule the Treasury Disburse step of the request's workflow names (finova:ruleCode), null when none.</summary>
    private async Task<string?> StepRuleCodeAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var reference = $"DISB-{disbursementId.ToString(CultureInfo.InvariantCulture)}";
        var instanceId = await (from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
                                join w in db.Set<WfeWorkflowDefinition>() on i.WorkflowDefinitionId equals w.WorkflowDefinitionId
                                where w.WorkflowCode == CrmDisbursementProcessService.WorkflowCode && i.BusinessReference == reference
                                orderby i.WorkflowInstanceId descending
                                select (long?)i.WorkflowInstanceId).FirstOrDefaultAsync(cancellationToken);
        // the version the instance runs on
        var xml = (instanceId is { } id ? await WfeVersions.XmlOfInstanceAsync(db, id, cancellationToken) : null)
            ?? await db.Set<WfeWorkflowDefinition>().AsNoTracking().Where(x => x.WorkflowCode == CrmDisbursementProcessService.WorkflowCode)
                .Select(x => x.BpmnXml).FirstOrDefaultAsync(cancellationToken);
        var code = xml is null ? null : BpmnModel.StepByCode(xml, TrsDisburseCompletionHandler.TreasuryDisburseStep)?.RuleCode?.Trim();
        return string.IsNullOrEmpty(code) ? null : code;
    }

    /// <summary>True when the disbursement's source of funds is executed (the Treasury Disburse step may be completed).</summary>
    public Task<bool> IsExecutedAsync(long disbursementId, CancellationToken cancellationToken) =>
        db.Set<TrsDisbursementFunding>().AnyAsync(x => x.DisbursementId == disbursementId && x.StatusCode == "EXECUTED", cancellationToken);

    /// <summary>The suppliers whose transfer is sent but not confirmed yet (reverse factoring: the step waits for all of them).</summary>
    public Task<List<string>> UnconfirmedTransfersAsync(long disbursementId, CancellationToken cancellationToken) =>
        db.Set<TrsSupplierTransfer>().AsNoTracking().Where(x => x.DisbursementId == disbursementId && x.StatusCode == TrsSupplierTransfer.Sent)
            .OrderBy(x => x.TransferId).Select(x => x.SupplierName).ToListAsync(cancellationToken);
}
