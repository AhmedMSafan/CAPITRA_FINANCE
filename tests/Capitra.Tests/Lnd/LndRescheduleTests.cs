using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Pay &amp; reschedule and Pay off from Pay Customer Dues (15 Dec 2026).</summary>
public sealed class LndRescheduleTests
{
    private static readonly DateOnly Day = new(2026, 2, 16);
    private static readonly BusinessCalendar Open = new(new HashSet<DayOfWeek>(), new HashSet<DateOnly>());

    private static LndLoan Loan() => new()
    {
        LoanId = 1, StatusCode = "ACTIVE", DisbursementDate = new(2026, 1, 1), RepaymentFrequencyCode = "1_MONTH", InterestMethodCode = "DECLINING",
        AnnualRatePct = 12, InstallmentAmount = 1020.07m, IsPrepaymentAllowed = true, PrepaymentFeePct = 1, EarlySettlementFeePct = 2,
        PaymentOrder = "LATE_FEE,CHARGES,INSURANCE,INTEREST,PRINCIPAL", HolidayRuleCode = "NONE", MaturityDate = new(2026, 4, 1),
    };

    // 3,000 over 3 months at 12%; instalment 1 paid; instalment 2 (due 1 Mar) paid in full early, so its interest is paid in advance
    private static List<LndInstallment> Schedule()
    {
        var list = LndSchedule.Build(3000, 3, "1_MONTH", "DECLINING", 12, new(2026, 2, 1)).Select(l => new LndInstallment
        {
            InstallmentId = 100 + l.InstallmentNo, InstallmentNo = l.InstallmentNo, DueDate = l.DueDate, InterestDate = l.DueDate,
            OpeningPrincipalAmount = l.OpeningPrincipal, PrincipalDueAmount = l.Principal, InterestDueAmount = l.Interest, ClosingPrincipalAmount = l.ClosingPrincipal,
            StatusCode = "DUE",
        }).ToList();
        foreach (var i in list.Take(2))
        {
            i.PrincipalPaidAmount = i.PrincipalDueAmount;
            i.InterestPaidAmount = i.InterestDueAmount;
            i.StatusCode = "PAID";
        }
        return list;
    }

    [Fact]
    public void Pay_and_reschedule_moves_the_interest_credit_to_principal_and_starts_a_new_schedule()
    {
        var s = Schedule();
        var notDue = s.Skip(1).Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount);
        var advance = s[1].InterestPaidAmount;
        var (dto, lines, fresh) = LndDuesPaymentService.Plan(Loan(), s, LndDuesPaymentService.Reschedule,
            new LndDuesPaymentService.Shape(2, "1_MONTH", "DECLINING", new DateOnly(2026, 3, 16), "NONE"), 1000, Day, Open);
        Assert.Null(dto.Problem);
        // earned 10.77 of the advance: the rest is a credit
        Assert.Equal(advance - 10.77m, dto.InterestCredit);
        Assert.Equal(990.09m, dto.PrincipalReduced - dto.InterestCredit); // 1,000 / 1.01
        Assert.Equal(9.90m, dto.FeeAmount);
        Assert.Equal(999.99m, dto.Used);
        Assert.Equal(dto.Used, lines.Sum(l => l.Amount) + dto.FeeAmount);
        Assert.Equal(notDue - dto.PrincipalReduced, dto.PrincipalAfter);
        Assert.Equal(2, fresh.Count);
        Assert.Equal(dto.PrincipalAfter, fresh.Sum(i => i.PrincipalDueAmount));
        Assert.Equal(new[] { 4, 5 }, fresh.Select(i => i.InstallmentNo));
        Assert.Equal(new DateOnly(2026, 3, 16), fresh[0].DueDate);
        // the old instalments left are closed at what was paid and kept as Rescheduled
        Assert.All(s.Skip(1), i =>
        {
            Assert.Equal(LndEod.Rescheduled, i.StatusCode);
            Assert.Equal(0m, LndReceiptService.Owed(i).Values.Sum());
        });
        Assert.Equal(10.77m, s[1].InterestPaidAmount);
    }

    [Fact]
    public void Pay_and_reschedule_needs_more_than_the_dues_and_less_than_the_payoff()
    {
        var shape = new LndDuesPaymentService.Shape(null, null, null, null, null);
        Assert.NotNull(LndDuesPaymentService.Plan(Loan(), Schedule(), LndDuesPaymentService.Reschedule, shape, 5000, Day, Open).Dto.Problem);
        var off = Loan();
        off.IsPrepaymentAllowed = false;
        Assert.NotNull(LndDuesPaymentService.Plan(off, Schedule(), LndDuesPaymentService.Reschedule, shape, 500, Day, Open).Dto.Problem);
    }

    [Fact]
    public void Pay_off_takes_the_payoff_and_is_allowed_without_pay_and_reschedule()
    {
        var loan = Loan();
        loan.IsPrepaymentAllowed = false;
        var shape = new LndDuesPaymentService.Shape(null, null, null, null, null);
        var probe = LndDuesPaymentService.Plan(loan, Schedule(), LndDuesPaymentService.Payoff, shape, 0, Day, Open).Dto;
        Assert.NotNull(probe.Problem);
        Assert.True(probe.PayoffTotal > 0);
        var s = Schedule();
        var (dto, lines, _) = LndDuesPaymentService.Plan(loan, s, LndDuesPaymentService.Payoff, shape, probe.PayoffTotal, Day, Open);
        Assert.Null(dto.Problem);
        Assert.Equal(probe.PayoffTotal, dto.Used);
        Assert.Equal(dto.Used, lines.Sum(l => l.Amount) + dto.FeeAmount);
        Assert.All(s, i => Assert.Equal("PAID", i.StatusCode));
    }

    [Fact]
    public void Pay_bills_takes_any_amount_below_the_payoff_and_sends_the_payoff_to_pay_off()
    {
        var shape = new LndDuesPaymentService.Shape(null, null, null, null, null);
        var payoff = LndDuesPaymentService.Plan(Loan(), Schedule(), LndDuesPaymentService.Payoff, shape, 0, Day, Open).Dto.PayoffTotal;
        var at = LndDuesPaymentService.Plan(Loan(), Schedule(), LndDuesPaymentService.Bills, shape, payoff, Day, Open).Dto;
        Assert.Contains("Use Pay off", at.Problem);
        var below = LndDuesPaymentService.Plan(Loan(), Schedule(), LndDuesPaymentService.Bills, shape, 100m, Day, Open).Dto;
        Assert.Null(below.Problem);
        Assert.Equal(100m, below.Used);
    }

    [Fact]
    public void What_a_payment_changed_is_kept_for_its_reversal()
    {
        var s = Schedule();
        var undo = new LndDuesPaymentService.Shape(null, null, null, null, null);
        Assert.NotNull(undo);
        var data = new LndPaymentUndo(LndDuesPaymentService.Reschedule, [new LndPaymentUndo.Src(5, 7, 1000m)], [11, 12], [104, 105],
            [.. s.Select(LndPaymentUndo.Of)], new LndPaymentUndo.LoanFields(null, 3, new DateOnly(2026, 4, 1), 1020.07m, 60m, "1_MONTH", "DECLINING", "NONE", "ACTIVE"));
        var back = System.Text.Json.JsonSerializer.Deserialize<LndPaymentUndo>(System.Text.Json.JsonSerializer.Serialize(data))!;
        Assert.Equal(LndDuesPaymentService.Reschedule, back.Mode);
        Assert.Equal(1000m, back.Sources[0].Amount);
        Assert.Equal(new long[] { 104, 105 }, back.NewInstallmentIds);
        Assert.Equal(s[1].InterestPaidAmount, back.Before[1].InterestPaid);
        Assert.Equal("PAID", back.Before[0].StatusCode);
        Assert.Equal(new DateOnly(2026, 4, 1), back.Loan.MaturityDate);
    }
}
