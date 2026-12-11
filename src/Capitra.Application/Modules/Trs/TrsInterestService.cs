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
public sealed record TrsAccrualOutcome(int Tranches, int Days, decimal Interest, string? GlTranSetId, int Facilities = 0, decimal Fees = 0);

/// <summary>One day of a tranche's interest, for the Interest window of the Banks page.</summary>
/// <summary>One day of a facility's limit fee, for the Fees window of the Banks page.</summary>
public sealed record TrsFeeAccrualDto(DateOnly Date, string FeeBaseCode, decimal BaseAmount, decimal FeePct, decimal Fee, string? GlTranSetId);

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
    /// <summary>The account every bank's limit fee is charged to (agreed with Ahmed, 10 Dec 2026: bank fees go to 510102 Facility Charges).</summary>
    public const string FacilityChargesGlCode = "510102";

    /// <summary>
    /// Accrues every day not accrued yet up to <paramref name="upTo"/> and posts it on the business day <paramref name="day"/>. The night
    /// batch passes the last day the business day covers (Ahmed, 11 Dec 2026): with the default, Thursday accrues up to Saturday.
    /// </summary>
    public async Task<TrsAccrualOutcome> AccrueAsync(DateOnly day, DateOnly upTo, CancellationToken cancellationToken)
    {
        if (upTo < day) upTo = day;
        var tranches = await db.Set<TrsFacilityTranche>().Where(x => x.StatusCode == "ACTIVE" && x.ReleasedDate != null && x.ReleasedDate <= day)
            .OrderBy(x => x.TrancheId).ToListAsync(cancellationToken);
        // limit fees (11 Dec 2026): every active facility with a fee %, from its start date
        var feeFacilities = await db.Set<TrsCreditFacility>()
            .Where(x => x.FacilityStatus == "ACTIVE" && x.LimitFeePct > 0 && x.StartDate <= upTo).OrderBy(x => x.FacilityId).ToListAsync(cancellationToken);
        if (tranches.Count == 0 && feeFacilities.Count == 0) return new TrsAccrualOutcome(0, 0, 0, null);

        var facilityIds = tranches.Select(x => x.FacilityId).Concat(feeFacilities.Select(x => x.FacilityId)).Distinct().ToList();
        var facilities = await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => facilityIds.Contains(x.FacilityId))
            .ToDictionaryAsync(x => x.FacilityId, cancellationToken);
        var bankIds = facilities.Values.Select(x => x.BankId).Distinct().ToList();
        var banks = await db.Set<TrsBank>().AsNoTracking().Where(x => bankIds.Contains(x.BankId)).ToDictionaryAsync(x => x.BankId, cancellationToken);
        var trancheIds = tranches.Select(x => x.TrancheId).ToList();
        var lastDone = await db.Set<TrsTrancheAccrual>().AsNoTracking().Where(x => trancheIds.Contains(x.TrancheId))
            .GroupBy(x => x.TrancheId).Select(g => new { g.Key, Last = g.Max(x => x.AccrualDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, cancellationToken);
        var feeIds = feeFacilities.Select(x => x.FacilityId).ToList();
        var lastFee = await db.Set<TrsFacilityFeeAccrual>().AsNoTracking().Where(x => feeIds.Contains(x.FacilityId))
            .GroupBy(x => x.FacilityId).Select(g => new { g.Key, Last = g.Max(x => x.AccrualDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, cancellationToken);
        var indexIds = banks.Values.Select(b => b.RateIndexId).Concat(facilities.Values.Select(f => f.RateIndexId)).OfType<long>().Distinct().ToList();
        var values = (await db.Set<AdmRateIndexValue>().AsNoTracking().Where(x => indexIds.Contains(x.RateIndexId) && x.EffectiveFromDate <= day)
            .ToListAsync(cancellationToken)).ToLookup(x => x.RateIndexId);
        static decimal Basis(TrsBank b) => b.InterestDayBasisCode is "ACTUAL_360" or "THIRTY_360" ? 360m : 365m;

        var errors = new List<string>();
        var rows = new List<(TrsFacilityTranche Tranche, TrsCreditFacility Facility, TrsBank Bank, TrsTrancheAccrual Accrual)>();
        foreach (var t in tranches)
        {
            var f = facilities[t.FacilityId];
            var bank = banks[f.BankId];
            var from = lastDone.TryGetValue(t.TrancheId, out var last) ? last.AddDays(1) : t.ReleasedDate!.Value;
            var to = t.MaturityDate is DateOnly m && m.AddDays(-1) < upTo ? m.AddDays(-1) : upTo;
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
                    InterestAmount = Money.Round(t.TrancheAmount * rate.Value / 100m / Basis(bank)),
                }));
            }
        }

        // the limit fee of each day: the whole limit, or the limit less the tranches Active on that day (a Requested one is still unused)
        var fees = new List<(TrsCreditFacility Facility, TrsBank Bank, TrsFacilityFeeAccrual Accrual)>();
        foreach (var f in feeFacilities)
        {
            var bank = banks[f.BankId];
            var from = lastFee.TryGetValue(f.FacilityId, out var last) ? last.AddDays(1) : f.StartDate;
            var to = f.MaturityDate.AddDays(-1) < upTo ? f.MaturityDate.AddDays(-1) : upTo;
            var baseCode = f.LimitFeeBaseCode ?? "TOTAL_LIMIT";
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                var used = tranches.Where(t => t.FacilityId == f.FacilityId && t.ReleasedDate <= d).Sum(t => t.TrancheAmount);
                var amountBase = baseCode == "UNUSED" ? Math.Max(0, f.ApprovedLimit - used) : f.ApprovedLimit;
                fees.Add((f, bank, new TrsFacilityFeeAccrual
                {
                    FacilityId = f.FacilityId, AccrualDate = d, FeeBaseCode = baseCode, BaseAmount = amountBase, FeePct = f.LimitFeePct!.Value,
                    DayBasisCode = bank.InterestDayBasisCode, FeeAmount = Money.Round(amountBase * f.LimitFeePct!.Value / 100m / Basis(bank)),
                }));
            }
        }

        foreach (var b in rows.Where(x => x.Accrual.InterestAmount != 0).Select(x => x.Bank).DistinctBy(x => x.BankId))
            if (string.IsNullOrWhiteSpace(b.InterestExpenseGlCode) || string.IsNullOrWhiteSpace(b.InterestPayableGlCode))
                errors.Add($"Bank {b.BankNameEn} has no interest expense or interest payable GL account. Set them on the bank.");
        foreach (var b in fees.Where(x => x.Accrual.FeeAmount != 0).Select(x => x.Bank).DistinctBy(x => x.BankId))
            if (string.IsNullOrWhiteSpace(b.FeesPayableGlCode))
                errors.Add($"Bank {b.BankNameEn} has no accrued facility fees payable GL account. Set it on the bank.");
        if (errors.Count > 0) throw new BusinessRuleException("Treasury interest and fees were not accrued: " + string.Join(" ", errors));
        if (rows.Count == 0 && fees.Count == 0) return new TrsAccrualOutcome(0, 0, 0, null);

        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var total = rows.Sum(x => x.Accrual.InterestAmount);
        var feeTotal = fees.Sum(x => x.Accrual.FeeAmount);
        string? ts = null;
        if (total != 0 || feeTotal != 0)
        {
            static string When(DateOnly first, DateOnly last, int days) => first == last ? first.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                : $"{first.ToString("dd MMM", CultureInfo.InvariantCulture)} - {last.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} ({days} days)";
            var journals = new List<TrsGlJournal>();
            foreach (var bank in banks.Values.OrderBy(x => x.BankCode))
            {
                var lines = new List<TrsGlLine>();
                foreach (var tg in rows.Where(x => x.Bank.BankId == bank.BankId && x.Accrual.InterestAmount != 0).GroupBy(x => x.Tranche.TrancheId))
                {
                    var amount = tg.Sum(x => x.Accrual.InterestAmount);
                    var text = $"Interest {tg.First().Facility.FacilityRef} / {tg.First().Tranche.TrancheName} · "
                        + When(tg.Min(x => x.Accrual.AccrualDate), tg.Max(x => x.Accrual.AccrualDate), tg.Count());
                    lines.Add(new TrsGlLine(bank.InterestExpenseGlCode!.Trim(), amount, 0, text));
                    lines.Add(new TrsGlLine(bank.InterestPayableGlCode!.Trim(), 0, amount, text));
                }
                foreach (var fg in fees.Where(x => x.Bank.BankId == bank.BankId && x.Accrual.FeeAmount != 0).GroupBy(x => x.Facility.FacilityId))
                {
                    var amount = fg.Sum(x => x.Accrual.FeeAmount);
                    var text = $"Limit fee {fg.First().Facility.FacilityRef} · " + When(fg.Min(x => x.Accrual.AccrualDate), fg.Max(x => x.Accrual.AccrualDate), fg.Count());
                    lines.Add(new TrsGlLine(FacilityChargesGlCode, amount, 0, text));
                    lines.Add(new TrsGlLine(bank.FeesPayableGlCode!.Trim(), 0, amount, text));
                }
                if (lines.Count > 0)
                    journals.Add(new TrsGlJournal($"Interest and fees {bank.BankCode} {day:yyyy-MM-dd}", $"Daily interest and limit fees of {bank.BankNameEn}, {day:dd MMM yyyy}",
                        "TRS_INTEREST", day.ToString("yyyyMMdd", CultureInfo.InvariantCulture), $"INT-{bank.BankCode}-{day:yyyyMMdd}", lines));
            }
            var currency = rows.Count > 0 ? rows[0].Facility.CurrencyCode : fees[0].Facility.CurrencyCode;
            ts = await TrsGl.PostAsync(tranSetIds, gl, "TRS_INTEREST", day, currency, $"Treasury interest and fees {day:yyyy-MM-dd}",
                $"Daily interest and limit fees of the banks, {day:dd MMM yyyy}", journals, "accrued", cancellationToken);
        }
        foreach (var r in rows) r.Accrual.GlTranSetId = r.Accrual.InterestAmount != 0 ? ts : null;
        foreach (var r in fees) r.Accrual.GlTranSetId = r.Accrual.FeeAmount != 0 ? ts : null;
        // the tranche keeps its own interest due and the facility its own limit fee due (Ahmed, 11 Dec 2026), with the GL posting
        foreach (var r in rows) r.Tranche.InterestDueAmount += r.Accrual.InterestAmount;
        foreach (var r in fees) r.Facility.LimitFeeDueAmount += r.Accrual.FeeAmount;
        db.Set<TrsTrancheAccrual>().AddRange(rows.Select(x => x.Accrual));
        db.Set<TrsFacilityFeeAccrual>().AddRange(fees.Select(x => x.Accrual));
        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new TrsAccrualOutcome(rows.Select(x => x.Tranche.TrancheId).Distinct().Count(), rows.Count, total, ts,
            fees.Select(x => x.Facility.FacilityId).Distinct().Count(), feeTotal);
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

    public async Task<IReadOnlyList<TrsFeeAccrualDto>> FacilityFeesAsync(long facilityId, CancellationToken cancellationToken) =>
        await db.Set<TrsFacilityFeeAccrual>().AsNoTracking().Where(x => x.FacilityId == facilityId).OrderBy(x => x.AccrualDate)
            .Select(x => new TrsFeeAccrualDto(x.AccrualDate, x.FeeBaseCode, x.BaseAmount, x.FeePct, x.FeeAmount, x.GlTranSetId))
            .ToListAsync(cancellationToken);
}
