using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Domain.Modules.Gl;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Gl.Balances;

public sealed record GlBalanceLedgerDto(long LedgerId, string LedgerCode, string LedgerName, string CurrencyCode);

public sealed record GlBalancePeriodDto(long LedgerPeriodId, long LedgerId, string PeriodCode, string PeriodName, DateOnly StartDate, DateOnly EndDate);

/// <summary>One account combination's balance in the period: Dr - Cr amounts (debit positive), with the account's normal balance (DR or CR).</summary>
public sealed record GlBalanceRowDto(
    long AccountCombinationId, long AccountId, string AccountCode, string AccountName, string AccountType, string NormalBalance, string? BusinessLineCode,
    string Combination, decimal Opening, decimal Debit, decimal Credit, decimal Closing);

public sealed record GlAccountBalancesDto(
    IReadOnlyList<GlBalanceLedgerDto> Ledgers, IReadOnlyList<GlBalancePeriodDto> Periods, long? LedgerPeriodId, IReadOnlyList<GlBalanceRowDto> Rows);

/// <summary>
/// GL › Accounts Balance (CAPITRA page, 17 Dec 2026, Preview 16): the balances of every account combination of a ledger period, as kept by
/// the posting engine in GL_ACCOUNT_BALANCES. Without a period: the period of the business date of the primary ledger (else its latest).
/// </summary>
public sealed class GlAccountBalancesService(ICapitraDbContext db, BusinessDay businessDay)
{
    public async Task<GlAccountBalancesDto> GetAsync(long? ledgerPeriodId, CancellationToken ct)
    {
        var ledgers = await db.Set<GlLedger>().AsNoTracking().OrderByDescending(x => x.IsPrimaryLedger).ThenBy(x => x.LedgerCode)
            .Select(x => new GlBalanceLedgerDto(x.LedgerId, x.LedgerCode, x.LedgerNameEn, x.LedgerCurrencyCode)).ToListAsync(ct);
        var periods = await (from lp in db.Set<GlLedgerPeriod>().AsNoTracking()
                             join p in db.Set<GlAccountingPeriod>().AsNoTracking() on lp.PeriodId equals p.PeriodId
                             where !p.IsAdjustmentPeriod
                             orderby p.StartDate descending
                             select new GlBalancePeriodDto(lp.LedgerPeriodId, lp.LedgerId, p.PeriodCode, p.PeriodNameEn, p.StartDate, p.EndDate)).ToListAsync(ct);
        if (ledgerPeriodId is null && ledgers.Count > 0)
        {
            var today = await businessDay.TodayAsync(ct);
            var mine = periods.Where(x => x.LedgerId == ledgers[0].LedgerId).ToList();
            ledgerPeriodId = (mine.FirstOrDefault(x => x.StartDate <= today && x.EndDate >= today) ?? mine.FirstOrDefault(x => x.StartDate <= today)
                ?? (mine.Count == 0 ? null : mine[0]))?.LedgerPeriodId;
        }

        List<GlBalanceRowDto> rows = ledgerPeriodId is null ? []
            : await (from b in db.Set<GlAccountBalance>().AsNoTracking()
                     join c in db.Set<GlAccountCombination>().AsNoTracking() on b.AccountCombinationId equals c.AccountCombinationId
                     join a in db.Set<GlAccount>().AsNoTracking() on c.AccountId equals a.AccountId
                     where b.LedgerPeriodId == ledgerPeriodId
                     orderby a.AccountCode, c.ConcatenatedAccount
                     select new GlBalanceRowDto(c.AccountCombinationId, a.AccountId, a.AccountCode, a.AccountNameEn, a.AccountType, a.NormalBalance,
                         c.BusinessLineCode, c.DisplayAccount ?? c.ConcatenatedAccount, b.OpeningDr - b.OpeningCr, b.PeriodDr, b.PeriodCr,
                         b.ClosingDr - b.ClosingCr)).ToListAsync(ct);
        return new GlAccountBalancesDto(ledgers, periods, ledgerPeriodId, rows);
    }
}
