using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The cost of a finance as the customer is told it (Ahmed, 9 Dec 2026; APH Consumer Finance RFP 4.B.6, 4.F.1): what is financed, the
/// fees paid upfront or added to the schedule, the interest, the total to pay, the flat rate and the effective annual rate. From the
/// schedule once it is built, before that from the schedule the terms would give from today (IsIndicative).
/// </summary>
public sealed record LndDisclosureDto(
    string LoanNumber, string ClientName, string CurrencyCode, string? ItemDescription, string? SupplierName,
    decimal PriceAmount, decimal DownPaymentAmount, decimal FinancedAmount, decimal UpfrontFeesAmount, decimal AddedFeesAmount, decimal LoanAmount,
    decimal TotalInterestAmount, decimal TotalFeesAmount, decimal InstalmentsTotalAmount, decimal TotalPayableAmount, decimal CostOfCreditAmount,
    int TermMonths, int InstalmentCount, decimal InstalmentAmount, DateOnly FirstDueDate, DateOnly LastDueDate, string InterestMethodCode,
    decimal AnnualRatePct, decimal FlatRatePct, decimal EffectiveAnnualRatePct, string LateFeeText, bool IsPrepaymentAllowed, decimal PrepaymentFeePct,
    decimal EarlySettlementFeePct, bool IsIndicative, IReadOnlyList<LndDisclosureLineDto> Schedule);

public sealed record LndDisclosureLineDto(int No, DateOnly DueDate, decimal Principal, decimal Interest, decimal Total, decimal Balance);

public static class LndDisclosure
{
    /// <summary>The cost figures from the amounts and the schedule (pure, tested).</summary>
    public static (decimal TotalInterest, decimal TotalFees, decimal InstalmentsTotal, decimal TotalPayable, decimal CostOfCredit, decimal FlatRatePct, decimal EffectiveAnnualRatePct)
        Figures(decimal financed, decimal upfrontFees, decimal loanAmount, int termMonths, DateOnly start, IReadOnlyList<(DateOnly Due, decimal Principal, decimal Interest)> lines)
    {
        var interest = lines.Sum(x => x.Interest);
        var instalments = lines.Sum(x => x.Principal + x.Interest);
        var added = Math.Max(0, loanAmount - financed);
        var payable = instalments + upfrontFees;
        var years = termMonths / 12m;
        var flat = loanAmount > 0 && years > 0 ? Money.Round(interest / loanAmount / years * 100m, 2) : 0;
        var flows = new List<(DateOnly, decimal)> { (start, financed - upfrontFees) };
        flows.AddRange(lines.Select(x => (x.Due, -(x.Principal + x.Interest))));
        return (Money.Round(interest, 2), Money.Round(upfrontFees + added, 2), Money.Round(instalments, 2), Money.Round(payable, 2),
            Money.Round(payable - financed, 2), flat, Money.Round(AnnualRate(flows) * 100m, 2));
    }

    /// <summary>
    /// The effective annual rate of dated cash flows (the customer receives the first, pays the others): the rate r where
    /// Σ amount / (1 + r)^(days / 365) = 0, by bisection. 0 when the flows have no cost.
    /// </summary>
    public static decimal AnnualRate(IReadOnlyList<(DateOnly Date, decimal Amount)> flows)
    {
        if (flows.Count < 2 || flows.Sum(x => x.Amount) >= 0) return 0;
        var t0 = flows[0].Date;
        double Npv(double r) => flows.Sum(f => (double)f.Amount / Math.Pow(1 + r, (f.Date.DayNumber - t0.DayNumber) / 365.0));
        double lo = 0, hi = 1;
        while (Npv(hi) < 0 && hi < 1e6) hi *= 2; // a positive NPV at hi brackets the root
        for (var i = 0; i < 200; i++)
        {
            var mid = (lo + hi) / 2;
            if (Npv(mid) < 0) lo = mid; else hi = mid; // the customer still pays more than they got: the rate is higher
        }
        return (decimal)Math.Round((lo + hi) / 2, 6);
    }
}

/// <summary>Builds the disclosure of a finance (see <see cref="LndDisclosure"/>).</summary>
public sealed class LndDisclosureService(ICapitraDbContext db, IClock clock)
{
    public async Task<LndDisclosureDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var client = await db.Set<Capitra.Domain.Modules.Crm.CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct) ?? "";
        var saved = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var charges = await db.Set<LndLoanCharge>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);

        var indicative = saved.Count == 0;
        DateOnly start;
        List<LndDisclosureLineDto> lines;
        if (indicative)
        {
            start = LndLoanService.CairoToday(clock);
            var built = LndSchedule.Build(loan.PrincipalAmount, loan.TermMonths, loan.RepaymentFrequencyCode, loan.InterestMethodCode, loan.AnnualRatePct,
                LndSchedule.DefaultFirstDueDate(start, loan.RepaymentFrequencyCode));
            lines = [.. built.Select(x => new LndDisclosureLineDto(x.InstallmentNo, x.DueDate, x.Principal, x.Interest, x.Principal + x.Interest, x.ClosingPrincipal))];
        }
        else
        {
            start = loan.DeliveryDate ?? loan.DisbursementDate;
            var balance = loan.PrincipalAmount;
            lines = [];
            foreach (var i in saved)
            {
                balance -= i.PrincipalDueAmount;
                // the instalment the customer pays: with its insurance part when Credit spread the premium over the bills (15 Dec 2026)
                lines.Add(new LndDisclosureLineDto(i.InstallmentNo, i.DueDate, i.PrincipalDueAmount, i.InterestDueAmount,
                    i.PrincipalDueAmount + i.InterestDueAmount + i.InsuranceDueAmount, Money.Round(balance, 2)));
            }
        }

        var price = loan.GoodsPriceAmount ?? loan.PrincipalAmount;
        var down = loan.GoodsPriceAmount is null ? 0 : loan.DownPaymentAmount ?? 0;
        var financed = Money.Round(price - down, 2);
        var upfront = charges.Where(x => x.TimingCode == LndCfCharges.Upfront).Sum(x => x.ChargeAmount + x.TaxAmount);
        var f = LndDisclosure.Figures(financed, upfront, loan.PrincipalAmount, loan.TermMonths, start, [.. lines.Select(x => (x.DueDate, x.Principal, x.Interest))]);
        var lateFee = loan.LateFeeTypeCode switch
        {
            "NONE" => "None",
            "FLAT" => $"{loan.LateFeeFlatAmount:#,0.00} {loan.CurrencyCode} per late instalment, after {loan.LateFeeGraceDays} grace days",
            "PCT_DAILY" => $"{loan.LateFeeRatePct:0.##}% a day on the overdue amount, after {loan.LateFeeGraceDays} grace days",
            _ => $"{loan.LateFeeRatePct:0.##}% of the overdue amount, after {loan.LateFeeGraceDays} grace days",
        };
        // the insurance premium (16 Dec 2026): the customer pays it too, upfront or spread over the bills; it is owed to the insurer, so it is
        // in what the customer pays but not in the cost of credit or the rates
        var premium = loan.IsInsuranceRequired ? Money.Round(loan.InsurancePremiumAmount ?? 0, 2) : 0;
        var spread = loan.InsuranceTimingCode == LndCfFinanceRules.InsuranceSpread ? premium : 0;
        return new LndDisclosureDto(loan.LoanNumber, client, loan.CurrencyCode, loan.GoodsDescription, loan.MerchantName,
            Money.Round(price, 2), Money.Round(down, 2), financed, Money.Round(upfront, 2), Money.Round(Math.Max(0, loan.PrincipalAmount - financed), 2),
            loan.PrincipalAmount, f.TotalInterest, f.TotalFees, f.InstalmentsTotal + spread, f.TotalPayable + premium, f.CostOfCredit, loan.TermMonths, lines.Count,
            lines.Count > 0 ? lines[0].Total : 0, lines.Count > 0 ? lines[0].DueDate : start, lines.Count > 0 ? lines[^1].DueDate : start,
            loan.InterestMethodCode, loan.AnnualRatePct, f.FlatRatePct, f.EffectiveAnnualRatePct, lateFee, loan.IsPrepaymentAllowed,
            loan.PrepaymentFeePct, loan.EarlySettlementFeePct, indicative, lines);
    }
}
