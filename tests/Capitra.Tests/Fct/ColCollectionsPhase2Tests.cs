using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Fct;

/// <summary>Collections Phase 2 (17 Dec 2026): the settlement's figures and waiver, and when an automatic reminder is due.</summary>
public sealed class ColCollectionsPhase2Tests
{
    private static readonly DateOnly Day = new(2026, 12, 17);

    // two bills overdue (1 Nov, 1 Dec) with late fees and charges, one not due (1 Jan): 3,000 principal left
    private static List<LndInstallment> Schedule() =>
    [
        new()
        {
            InstallmentId = 1, InstallmentNo = 1, DueDate = new(2026, 11, 1), PrincipalDueAmount = 1000, InterestDueAmount = 100, InterestAccruedAmount = 100,
            ChargesDueAmount = 20, InsuranceDueAmount = 10, LateFeeDueAmount = 50, StatusCode = "DUE",
        },
        new()
        {
            InstallmentId = 2, InstallmentNo = 2, DueDate = new(2026, 12, 1), PrincipalDueAmount = 1000, InterestDueAmount = 80, InterestAccruedAmount = 80,
            ChargesDueAmount = 20, InsuranceDueAmount = 10, LateFeeDueAmount = 20, StatusCode = "DUE",
        },
        new()
        {
            InstallmentId = 3, InstallmentNo = 3, DueDate = new(2027, 1, 1), PrincipalDueAmount = 1000, InterestDueAmount = 60, InterestAccruedAmount = 30,
            ChargesDueAmount = 20, InsuranceDueAmount = 10, StatusCode = "DUE",
        },
    ];

    private static LndLoan Loan(decimal interestSuspense = 0) => new() { LoanId = 1, StatusCode = "ACTIVE", InterestSuspenseAmount = interestSuspense };

    [Fact]
    public void Outstanding_is_what_is_on_the_books()
    {
        var p = LndSettlement.Outstanding(Schedule(), Day);
        Assert.Equal(3000m, p.Principal);
        Assert.Equal(210m, p.Interest); // accrued, not the interest of the period not over
        Assert.Equal(70m, p.LateFee);
        Assert.Equal(40m, p.Charges); // the bills due only
        Assert.Equal(20m, p.Insurance);
        Assert.Equal(3340m, p.Total);
    }

    [Fact]
    public void A_payment_pays_what_is_not_waived_and_the_rest_is_waived()
    {
        var s = Schedule();
        // waive 100 interest and all late fees: to pay 3,340 - 170 = 3,170
        var r = LndSettlement.Plan(Loan(), s, new(0, 100, 70, 0), 3170, Day);
        Assert.Equal(3170m, r.Used);
        Assert.Equal(0m, r.Waived.Principal);
        Assert.Equal(100m, r.Waived.Interest);
        Assert.Equal(70m, r.Waived.LateFee);
        Assert.Equal(0m, r.Waived.Charges + r.Waived.Insurance);
        Assert.Equal(3000m, r.Paid.Where(l => l.PartCode == "PRINCIPAL").Sum(l => l.Amount));

        LndSettlement.Close(Loan(), s, r, Day);
        Assert.All(s, i => Assert.Equal("PAID", i.StatusCode));
        Assert.All(s, i => Assert.Equal(0m, LndEod.Owed(i)));
        // the charges and insurance of the bill not due are no longer owed
        Assert.Equal(0m, s[2].ChargesDueAmount);
    }

    [Fact]
    public void Payments_already_made_leave_less_to_pay_and_end_of_day_waives_the_rest()
    {
        var s = Schedule();
        var r = LndSettlement.Plan(Loan(), s, new(0, 100, 70, 0), 0, Day);
        Assert.Equal(0m, r.Used);
        Assert.Equal(3340m, r.Waived.Total);
    }

    [Fact]
    public void Waived_interest_comes_first_out_of_suspense()
    {
        var r = LndSettlement.Plan(Loan(interestSuspense: 150), Schedule(), new(0, 210, 0, 0), 3130, Day);
        Assert.Equal(210m, r.Waived.Interest);
        Assert.Equal(150m, r.InterestSuspenseWaived);
        var amounts = LndSettlement.Amounts(r);
        Assert.Equal(60m, amounts["INTEREST_WAIVED"]);
        Assert.Equal(150m, amounts["INTEREST_SUSPENSE_WAIVED"]);
    }

    [Fact]
    public void A_payment_is_never_more_than_is_on_the_books()
    {
        var r = LndSettlement.Plan(Loan(), Schedule(), new(0, 0, 0, 0), 9999, Day);
        Assert.Equal(3340m, r.Used);
        Assert.Equal(0m, r.Waived.Total);
    }

    private static readonly ColCollectionsService.ReminderSettings On = new(true, true, 7, 60, 3);

    [Fact]
    public void Overdue_reminder_the_day_after_the_due_date_then_every_seven_days()
    {
        var due = new DateOnly(2026, 12, 16);
        Assert.Equal(ColCollectionsService.OverdueReminder, ColCollectionsService.ReminderDue(On, Day, 1, due, null, null, null));
        Assert.Null(ColCollectionsService.ReminderDue(On, Day.AddDays(3), 4, due, null, null, Day));
        Assert.Equal(ColCollectionsService.OverdueReminder, ColCollectionsService.ReminderDue(On, Day.AddDays(7), 8, due, null, null, Day));
        // 0: once only
        Assert.Null(ColCollectionsService.ReminderDue(On with { RepeatDays = 0 }, Day.AddDays(30), 31, due, null, null, Day));
    }

    [Fact]
    public void No_reminder_after_the_stop_days_or_when_switched_off()
    {
        var due = new DateOnly(2026, 10, 1);
        Assert.Null(ColCollectionsService.ReminderDue(On, Day, 77, due, null, null, null));
        Assert.Null(ColCollectionsService.ReminderDue(On with { Overdue = false }, Day, 5, Day.AddDays(-5), null, null, null));
    }

    [Fact]
    public void Due_soon_reminder_once_per_bill()
    {
        var next = Day.AddDays(3);
        Assert.Equal(ColCollectionsService.DueSoonReminder, ColCollectionsService.ReminderDue(On, Day, 0, null, next, null, null));
        Assert.Null(ColCollectionsService.ReminderDue(On, Day.AddDays(1), 0, null, next, Day, null));
        // too far ahead, or switched off
        Assert.Null(ColCollectionsService.ReminderDue(On, Day, 0, null, Day.AddDays(4), null, null));
        Assert.Null(ColCollectionsService.ReminderDue(On with { DueSoon = false }, Day, 0, null, next, null, null));
    }
}
