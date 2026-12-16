using Capitra.Application.Modules.Fct;
using Capitra.Domain.Modules.Col;
using Xunit;

namespace Capitra.Tests.Fct;

/// <summary>Collections Phase 1 (16 Dec 2026): promises to pay kept or broken, and the contact rules.</summary>
public sealed class ColCollectionsTests
{
    private static readonly DateOnly Made = new(2026, 12, 10);

    private static ColPromiseToPay Promise() => new() { LoanId = 1, ClientId = 1, MadeDate = Made, PayByDate = new(2026, 12, 15), Amount = 5000 };

    private static ColContactRulesDto Rules(int callsToday = 0, int contactsWeek = 0) => new(9, 21, 3, callsToday, 10, contactsWeek);

    [Fact]
    public void Kept_on_the_day_the_payments_reach_the_amount()
    {
        var p = Promise();
        ColCollectionsService.Settle(p, [(new DateOnly(2026, 12, 11), 2000m), (new DateOnly(2026, 12, 14), 3000m)], new(2026, 12, 16));
        Assert.Equal("KEPT", p.StatusCode);
        Assert.Equal(new DateOnly(2026, 12, 14), p.ClosedDate);
        Assert.Equal(5000m, p.PaidAmount);
    }

    [Fact]
    public void Payments_before_the_promise_do_not_count()
    {
        var p = Promise();
        ColCollectionsService.Settle(p, [(new DateOnly(2026, 12, 9), 5000m)], new(2026, 12, 12));
        Assert.Equal("OPEN", p.StatusCode);
        Assert.Equal(0m, p.PaidAmount);
    }

    [Fact]
    public void Broken_the_day_after_the_pay_by_date()
    {
        var p = Promise();
        ColCollectionsService.Settle(p, [(new DateOnly(2026, 12, 12), 1000m)], new(2026, 12, 15));
        Assert.Equal("OPEN", p.StatusCode);
        ColCollectionsService.Settle(p, [(new DateOnly(2026, 12, 12), 1000m)], new(2026, 12, 16));
        Assert.Equal("BROKEN", p.StatusCode);
        Assert.Equal(new DateOnly(2026, 12, 16), p.ClosedDate);
        Assert.Equal(1000m, p.PaidAmount);
    }

    [Fact]
    public void Calls_only_within_the_hours()
    {
        Assert.NotNull(ColCollectionsService.RuleProblem("CALL", 8, Rules()));
        Assert.NotNull(ColCollectionsService.RuleProblem("VISIT", 21, Rules()));
        Assert.Null(ColCollectionsService.RuleProblem("CALL", 9, Rules()));
        Assert.Null(ColCollectionsService.RuleProblem("WHATSAPP", 23, Rules()));
    }

    [Fact]
    public void Calls_a_day_and_contacts_a_week_are_limited_but_letters_are_not()
    {
        Assert.NotNull(ColCollectionsService.RuleProblem("CALL", 10, Rules(callsToday: 3)));
        Assert.Null(ColCollectionsService.RuleProblem("SMS", 10, Rules(callsToday: 3)));
        Assert.NotNull(ColCollectionsService.RuleProblem("SMS", 10, Rules(contactsWeek: 10)));
        Assert.Null(ColCollectionsService.RuleProblem("LETTER", 10, Rules(callsToday: 3, contactsWeek: 10)));
    }
}
