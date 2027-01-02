using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Due dates off weekends and holidays (13 Dec 2026): only the day to pay moves, by the finance's holiday rule.</summary>
public sealed class LndScheduleHolidayTests
{
    // Friday and Saturday are the weekend
    private static readonly BusinessCalendar Calendar = new(new HashSet<DayOfWeek> { DayOfWeek.Friday, DayOfWeek.Saturday }, new HashSet<DateOnly>());

    private static DateOnly Pay(DateOnly d, string rule) => LndSchedule.PayDate(d, rule, Calendar.IsBusinessDay, Calendar.OnOrAfter, Calendar.OnOrBefore);

    [Fact]
    public void A_business_day_stays()
    {
        Assert.Equal(new DateOnly(2026, 4, 30), Pay(new(2026, 4, 30), "MODIFIED_FORWARD"));
    }

    [Fact]
    public void Forward_backward_and_none()
    {
        // Friday 1 May 2026
        Assert.Equal(new DateOnly(2026, 5, 3), Pay(new(2026, 5, 1), "FORWARD"));
        Assert.Equal(new DateOnly(2026, 4, 30), Pay(new(2026, 5, 1), "BACKWARD"));
        Assert.Equal(new DateOnly(2026, 5, 1), Pay(new(2026, 5, 1), "NONE"));
        Assert.Equal(new DateOnly(2026, 5, 3), Pay(new(2026, 5, 1), "MODIFIED_FORWARD"));
    }

    [Fact]
    public void Modified_forward_does_not_cross_into_the_next_month()
    {
        // Friday 30 Jan 2026: the next business day is Sunday 1 Feb, so it goes back to Thursday 29 Jan
        Assert.Equal(new DateOnly(2026, 2, 1), Pay(new(2026, 1, 30), "FORWARD"));
        Assert.Equal(new DateOnly(2026, 1, 29), Pay(new(2026, 1, 30), "MODIFIED_FORWARD"));
    }

    [Fact]
    public void Interest_runs_to_the_interest_date_not_the_moved_due_date()
    {
        var loan = new Capitra.Domain.Modules.Lnd.LndLoan { DisbursementDate = new(2026, 1, 1) };
        var s = new List<Capitra.Domain.Modules.Lnd.LndInstallment>
        {
            new() { InstallmentNo = 1, InterestDate = new(2026, 1, 30), DueDate = new(2026, 1, 29), InterestDueAmount = 29 },
            new() { InstallmentNo = 2, InterestDate = new(2026, 2, 28), DueDate = new(2026, 3, 1), InterestDueAmount = 29 },
        };
        // 29 Jan is the moved due date, but the first period runs to 30 Jan: the 29th is its last day
        Assert.Equal(1, LndEod.DailyInterest(s, loan, new(2026, 1, 29)).Installment!.InstallmentNo);
        Assert.Equal(2, LndEod.DailyInterest(s, loan, new(2026, 1, 30)).Installment!.InstallmentNo);
    }
}
