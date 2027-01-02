using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Insurance spread over the bills is collected on Pay off, not waived (16 Dec 2026).</summary>
public sealed class LndPayoffInsuranceTests
{
    private static readonly DateOnly Day = new(2026, 2, 16);

    private static LndLoan Loan() => new()
    {
        LoanId = 1, StatusCode = "ACTIVE", DisbursementDate = new(2026, 1, 1), RepaymentFrequencyCode = "1_MONTH", InterestMethodCode = "DECLINING",
        AnnualRatePct = 12, PrincipalAmount = 3000, TermMonths = 3, IsPrepaymentAllowed = true, EarlySettlementFeePct = 0,
        PaymentOrder = "LATE_FEE,CHARGES,INSURANCE,INTEREST,PRINCIPAL", HolidayRuleCode = "NONE", MaturityDate = new(2026, 4, 1),
        IsInsuranceRequired = true, InsurancePremiumAmount = 300, InsuranceTimingCode = LndCfFinanceRules.InsuranceSpread,
    };

    // 3,000 over 3 months with 100 insurance on each bill; the first bill is paid in full
    private static List<LndInstallment> Schedule()
    {
        var list = LndSchedule.Build(3000, 3, "1_MONTH", "DECLINING", 12, new(2026, 2, 1)).Select(l => new LndInstallment
        {
            InstallmentId = 100 + l.InstallmentNo, InstallmentNo = l.InstallmentNo, DueDate = l.DueDate, InterestDate = l.DueDate,
            OpeningPrincipalAmount = l.OpeningPrincipal, PrincipalDueAmount = l.Principal, InterestDueAmount = l.Interest, ClosingPrincipalAmount = l.ClosingPrincipal,
            InsuranceDueAmount = 100, StatusCode = "DUE",
        }).ToList();
        var first = list[0];
        first.PrincipalPaidAmount = first.PrincipalDueAmount;
        first.InterestPaidAmount = first.InterestDueAmount;
        first.InsurancePaidAmount = first.InsuranceDueAmount;
        first.StatusCode = "PAID";
        return list;
    }

    [Fact]
    public void The_payoff_includes_the_insurance_of_the_bills_not_yet_due()
    {
        var q = LndPrepayment.Make(Loan(), Schedule(), LndPrepayment.Settle, null, Day);
        Assert.Null(q.Problem);
        Assert.Equal(200m, q.InsuranceNotDue);
        Assert.Equal(q.DuesAmount + q.InterestToDate + q.PrincipalAmount + q.FeeAmount + 200m, q.TotalAmount);
    }

    [Fact]
    public void Settling_pays_the_insurance_and_leaves_nothing_owed()
    {
        var schedule = Schedule();
        var q = LndPrepayment.Make(Loan(), schedule, LndPrepayment.Settle, null, Day);
        var lines = LndReceiptService.Settle(Loan(), schedule, q, Day);
        Assert.Equal(200m, lines.Where(l => l.PartCode == "INSURANCE").Sum(l => l.Amount));
        Assert.All(schedule, i => Assert.Equal(i.InsuranceDueAmount, i.InsurancePaidAmount));
        Assert.Equal(300m, schedule.Sum(i => i.InsuranceDueAmount));
    }

    [Fact]
    public void The_indicative_instalment_carries_its_insurance_part()
    {
        var loan = Loan();
        var plain = LndIncomeCheck.IndicativeInstalment(new LndLoan
        {
            PrincipalAmount = 3000, TermMonths = 3, RepaymentFrequencyCode = "1_MONTH", InterestMethodCode = "DECLINING", AnnualRatePct = 12,
        }, Day);
        Assert.Equal(plain + 100m, LndIncomeCheck.IndicativeInstalment(loan, Day));
    }
}
