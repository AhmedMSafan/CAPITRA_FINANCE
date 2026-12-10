using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>What one day's Treasury interest accrual did.</summary>
public sealed record TrsAccrualOutcome(int Tranches, int Days, decimal Interest, string? GlTranSetId);

/// <summary>One day of a tranche's interest, for the Interest window of the Banks page.</summary>
public sealed record TrsTrancheAccrualDto(DateOnly Date, decimal Outstanding, decimal RatePct, string DayBasisCode, decimal Interest, string? GlTranSetId);

/// <summary>
/// Treasury daily interest (agreed with Ahmed, 11 Dec 2026). For a business day, every Active tranche accrues each day from the day after its
/// last accrued day (or the day it was received) up to that business day, and up to the day before its maturity: outstanding × the all-in
/// rate of that day ÷ the bank's day basis (365, or 360 for Actual/360 and 30/360), rounded to 2 decimals. The rate is the facility's own
/// or else its bank's default: a floating rate is the Admin rate index value in force that day plus the margin; a fixed rate is as set.
/// One CAP-TRS transaction set per business day (category TRS_INTEREST), one journal per bank, a Dr interest expense / Cr accrued interest
/// payable pair per tranche. Each tranche-day is saved once (TRS_TRANCHE_ACCRUALS), so a day is never accrued twice and a missed day is
/// caught up. Any tranche that cannot be accrued stops the day with the reason; nothing is posted.
/// </summary>
public sealed class TrsInterestService(ICapitraDbContext db, GlTranSetIds tranSetIds, GlPostingApi gl)
{
    public async Task<TrsAccrualOutcome> AccrueAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var tranches = await db.Set<TrsFacilityTranche>().Where(x => x.StatusCode == "ACTIVE" && x.ReleasedDate != null && x.ReleasedDate <= day)
            .OrderBy(x => x.TrancheId).ToListAsync(cancellationToken);
        if (tranches.Count == 0) return new TrsAccrualOutcome(0, 0, 0, null);

        var facilityIds = tranches.Select(x => x.FacilityId).Distinct().ToList();
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId))
            .ToDictionaryAsync(x => x.FacilityId, cancellationToken);
        var bankIds = facilities.Values.Select(x => x.BankId).Distinct().ToList();
        var banks = await db.Set<TrsBank>().AsNoTracking().Where(x => bankIds.Contains(x.BankId)).ToDictionaryAsync(x => x.BankId, cancellationToken);
        var trancheIds = tranches.Select(x => x.TrancheId).ToList();
        var lastDone = await db.Set<TrsTrancheAccrual>().AsNoTracking().Where(x => trancheIds.Contains(x.TrancheId))
            .GroupBy(x => x.TrancheId).Select(g => new { g.Key, Last = g.Max(x => x.AccrualDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, cancellationToken);
        var indexIds = banks.Values.Select(b => b.RateIndexId).Concat(facilities.Values.Select(f => f.RateIndexId)).OfType<long>().Distinct().ToList();
        var values = (await db.Set<AdmRateIndexValue>().AsNoTracking().Where(x => indexIds.Contains(x.RateIndexId) && x.EffectiveFromDate <= day)
            .ToListAsync(cancellationToken)).ToLookup(x => x.RateIndexId);

        var errors = new List<string>();
        var rows = new List<(TrsFacilityTranche Tranche, TrsCreditFacility Facility, TrsBank Bank, TrsTrancheAccrual Accrual)>();
        foreach (var t in tranches)
        {
            var f = facilities[t.FacilityId];
            var bank = banks[f.BankId];
            var from = lastDone.TryGetValue(t.TrancheId, out var last) ? last.AddDays(1) : t.ReleasedDate!.Value;
            var to = t.MaturityDate is DateOnly m && m.AddDays(-1) < day ? m.AddDays(-1) : day;
            var basis = bank.InterestDayBasisCode is "ACTUAL_360" or "THIRTY_360" ? 360m : 365m;
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                var rate = RateOn(d, f, bank, values);
                if (rate is null)
                {
                    errors.Add($"{f.FacilityRef} / {t.TrancheName}: no rate on {d:dd MMM yyyy} (set the base rate or its value for that day).");
                    break;
                }
                rows.Add((t, f, bank, new TrsTrancheAccrual
                {
                    TrancheId = t.TrancheId, AccrualDate = d, OutstandingAmount = t.TrancheAmount, RatePct = rate.Value, DayBasisCode = bank.InterestDayBasisCode,
                    InterestAmount = Money.Round(t.TrancheAmount * rate.Value / 100m / basis),
                }));
            }
        }
        foreach (var b in rows.Where(x => x.Accrual.InterestAmount != 0).Select(x => x.Bank).DistinctBy(x => x.BankId))
            if (string.IsNullOrWhiteSpace(b.InterestExpenseGlCode) || string.IsNullOrWhiteSpace(b.InterestPayableGlCode))
                errors.Add($"Bank {b.BankNameEn} has no interest expense or interest payable GL account. Set them on the bank.");
        if (errors.Count > 0) throw new BusinessRuleException("Treasury interest was not accrued: " + string.Join(" ", errors));
        if (rows.Count == 0) return new TrsAccrualOutcome(0, 0, 0, null);

        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var total = rows.Sum(x => x.Accrual.InterestAmount);
        string? ts = null;
        if (total != 0)
        {
            var journals = rows.Where(x => x.Accrual.InterestAmount != 0).GroupBy(x => x.Bank.BankId).Select(g =>
            {
                var bank = g.First().Bank;
                var lines = g.GroupBy(x => x.Tranche.TrancheId).SelectMany(tg =>
                {
                    var first = tg.Min(x => x.Accrual.AccrualDate);
                    var lastDay = tg.Max(x => x.Accrual.AccrualDate);
                    var amount = tg.Sum(x => x.Accrual.InterestAmount);
                    var when = first == lastDay ? first.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                        : $"{first.ToString("dd MMM", CultureInfo.InvariantCulture)} - {lastDay.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} ({tg.Count()} days)";
                    var text = $"Interest {tg.First().Facility.FacilityRef} / {tg.First().Tranche.TrancheName} · {when}";
                    return new[] { new TrsGlLine(bank.InterestExpenseGlCode!.Trim(), amount, 0, text), new TrsGlLine(bank.InterestPayableGlCode!.Trim(), 0, amount, text) };
                }).ToList();
                return new TrsGlJournal($"Interest {bank.BankCode} {day:yyyy-MM-dd}", $"Daily interest of {bank.BankNameEn}'s tranches, {day:dd MMM yyyy}",
                    "TRS_INTEREST", day.ToString("yyyyMMdd", CultureInfo.InvariantCulture), $"INT-{bank.BankCode}-{day:yyyyMMdd}", lines);
            }).ToList();
            ts = await TrsGl.PostAsync(tranSetIds, gl, "TRS_INTEREST", day, rows[0].Facility.CurrencyCode, $"Treasury interest {day:yyyy-MM-dd}",
                $"Daily interest of the bank tranches, {day:dd MMM yyyy}", journals, "accrued", cancellationToken);
        }
        foreach (var r in rows) r.Accrual.GlTranSetId = r.Accrual.InterestAmount != 0 ? ts : null;
        db.Set<TrsTrancheAccrual>().AddRange(rows.Select(x => x.Accrual));
        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new TrsAccrualOutcome(rows.Select(x => x.Tranche.TrancheId).Distinct().Count(), rows.Count, total, ts);
    }

    /// <summary>The all-in rate of a day: the facility's own, else its bank's default; null when it cannot be worked out.</summary>
    private static decimal? RateOn(DateOnly d, TrsCreditFacility f, TrsBank bank, ILookup<long, AdmRateIndexValue> values)
    {
        var (type, indexId, margin, fixedPct) = f.IsBankRateUsed
            ? (bank.RateTypeCode, bank.RateIndexId, bank.MarginPct, bank.FixedRatePct)
            : (f.InterestRateType, f.RateIndexId, f.MarginPct, f.AllInRatePct);
        if (type == "FIXED") return fixedPct;
        if (indexId is not long id) return null;
        var v = values[id].Where(x => x.EffectiveFromDate <= d && (x.EffectiveToDate == null || x.EffectiveToDate >= d))
            .OrderByDescending(x => x.EffectiveFromDate).FirstOrDefault();
        return v is null ? null : v.AnnualRatePct + (margin ?? 0);
    }

    public async Task<IReadOnlyList<TrsTrancheAccrualDto>> TrancheAccrualsAsync(long trancheId, CancellationToken cancellationToken) =>
        await db.Set<TrsTrancheAccrual>().AsNoTracking().Where(x => x.TrancheId == trancheId).OrderBy(x => x.AccrualDate)
            .Select(x => new TrsTrancheAccrualDto(x.AccrualDate, x.OutstandingAmount, x.RatePct, x.DayBasisCode, x.InterestAmount, x.GlTranSetId))
            .ToListAsync(cancellationToken);
}
