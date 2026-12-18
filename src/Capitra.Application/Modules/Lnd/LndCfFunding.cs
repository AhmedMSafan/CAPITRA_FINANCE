using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Trs;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>The source chosen at Supplier payment: own capital (OWN_FUNDS) or from banks (BANK), our current account and the amount.</summary>
public sealed record LndCfFundingLineDto(string? SourceTypeCode, long? AccountId, decimal Amount);

/// <summary>One of our active current accounts in the finance's currency: its description (purpose), balance and GL account.</summary>
public sealed record LndCfFundingAccountDto(long AccountId, long BankId, string BankName, string AccountNo, string? Purpose, decimal Balance, string? GlCode,
    string? GlName);

/// <summary>A saved source: own capital or from banks, its amount, the account that pays it and, once paid, the GL transaction set.</summary>
public sealed record LndCfFundingPaidDto(string SourceTypeCode, decimal Amount, string StatusCode, long? AccountId, string? BankName, string? AccountNo,
    string? Purpose, string? GlTranSetId);

/// <summary>The supplier payment's source of funds: our accounts to choose from and what was chosen. Status NONE, RESERVED (chosen) or EXECUTED (paid).</summary>
public sealed record LndCfFundingDto(string CurrencyCode, IReadOnlyList<LndCfFundingAccountDto> Accounts, IReadOnlyList<LndCfFundingPaidDto> Lines, string Status);

/// <summary>
/// Consumer finance Supplier payment funding (agreed with Ahmed, 13 Dec 2026, sof-preview): own capital or from banks, both paid from one of
/// our current accounts, where the money already is (a tranche is received into a current account in Treasury and booked there). No
/// tranches, sublimits or bank rules here. Paying the supplier posts CF_SUPPLIER_PAYMENT once: the payable settled and the commission
/// earned, the net credited to the account's GL; the account's own balance goes down. The amount cannot be more than its balance.
/// </summary>
public sealed class LndCfFundingService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, ProductActionPosting posting)
{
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

    public async Task<LndCfFundingDto> GetAsync(LndLoan loan, CancellationToken ct)
    {
        var accounts = await AccountsAsync(loan.CurrencyCode, null, ct);
        var fundings = await db.Set<LndCfFunding>().AsNoTracking()
            .Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).OrderBy(x => x.FundingId).ToListAsync(ct);
        var ids = fundings.Where(x => x.PaidFromAccountId is not null).Select(x => x.PaidFromAccountId!.Value).ToList();
        var used = ids.Count == 0 ? [] : await AccountsAsync(null, ids, ct);
        var lines = fundings.Select(f =>
        {
            var a = used.FirstOrDefault(x => x.AccountId == f.PaidFromAccountId);
            return new LndCfFundingPaidDto(f.SourceTypeCode == FromBanks ? FromBanks : OwnFunds, f.FundedAmount, f.StatusCode, a?.AccountId, a?.BankName,
                a?.AccountNo, a?.Purpose, f.GlTranSetId);
        }).ToList();
        var status = fundings.Any(x => x.StatusCode == "EXECUTED") ? "EXECUTED" : fundings.Count > 0 ? "RESERVED" : "NONE";
        return new LndCfFundingDto(loan.CurrencyCode, accounts, lines, status);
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

    /// <summary>Saves the source for the net paid to the supplier (inside Supplier payment's Accept): one account, the whole net, within its balance.</summary>
    public async Task SaveAsync(LndLoan loan, IReadOnlyList<LndCfFundingLineDto>? request, decimal net, CancellationToken ct)
    {
        var lines = (request ?? []).Where(x => x.Amount != 0).ToList();
        if (lines.Count != 1 || lines[0].AccountId is not long accountId)
            throw BusinessValidationException.For("sources", "Choose own capital or from banks, then the current account the supplier is paid from.");
        var line = lines[0];
        var type = (line.SourceTypeCode ?? "").Trim().ToUpperInvariant();
        if (type is not (OwnFunds or FromBanks)) throw BusinessValidationException.For("sources", "Choose own capital or from banks.");
        if (Math.Abs(Money.Round(line.Amount, 2) - net) > Tolerance)
            throw BusinessValidationException.For("sources", $"The amount must be the net paid to the supplier, {net:N2}.");
        await CheckAccountAsync(loan, accountId, net, ct);

        var current = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && (x.StatusCode == "RESERVED" || x.StatusCode == "EXECUTED")).ToListAsync(ct);
        if (current.Any(x => x.StatusCode == "EXECUTED")) throw new BusinessRuleException("The supplier is already paid.");
        await ReleaseAsync(current, ct);
        var bankId = await db.Set<TrsBankAccount>().Where(x => x.AccountId == accountId).Select(x => x.BankId).FirstAsync(ct);
        db.Set<LndCfFunding>().Add(new LndCfFunding
        {
            LoanId = loan.LoanId, SourceTypeCode = type, BankId = bankId, PaidFromAccountId = accountId, FundedAmount = net, StatusCode = "RESERVED",
        });
        await db.SaveChangesAsync(ct);
    }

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

    /// <summary>
    /// Pays the supplier from the saved source (the Supplier payment step's completion): CF_SUPPLIER_PAYMENT posts once, the net credited to the
    /// account's GL, and the account's own balance goes down. Returns the tran set and the account.
    /// </summary>
    public async Task<(string TranSetId, long MainAccountId)> PayAsync(LndLoan loan, ProductEventPlan plan, decimal payable, decimal commission,
        string module, string businessLine, ProductActionDocument doc, CancellationToken ct)
    {
        var fundings = await db.Set<LndCfFunding>().Where(x => x.LoanId == loan.LoanId && x.StatusCode == "RESERVED").OrderBy(x => x.FundingId).ToListAsync(ct);
        var f = fundings.Count == 1 && fundings[0].PaidFromAccountId is not null ? fundings[0]
            : throw new BusinessRuleException("Choose own capital or from banks, and the current account, on the finance page first.");
        var net = payable - commission;
        if (Math.Abs(f.FundedAmount - net) > Tolerance)
            throw new BusinessRuleException($"The source is {f.FundedAmount:N2}; it must be the net paid to the supplier, {net:N2}. Choose it again.");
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
