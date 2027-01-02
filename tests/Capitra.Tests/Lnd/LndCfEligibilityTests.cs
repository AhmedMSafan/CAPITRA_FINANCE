using Capitra.Application.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Eligibility before a consumer finance is entered (Ahmed, 9 Dec 2026).</summary>
public sealed class LndCfEligibilityTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly (string, int)[] None = [];

    [Fact]
    public void The_birth_date_comes_from_the_national_id()
    {
        Assert.Equal(new DateOnly(1985, 3, 14), LndCfEligibility.BirthDate("28503140101234"));
        Assert.Equal(new DateOnly(2004, 11, 2), LndCfEligibility.BirthDate("30411020101234"));
        Assert.Null(LndCfEligibility.BirthDate("2850314010123"));   // 13 digits
        Assert.Null(LndCfEligibility.BirthDate("18503140101234"));  // no such century
        Assert.Null(LndCfEligibility.BirthDate("28502300101234"));  // 30 February
        Assert.Null(LndCfEligibility.BirthDate(null));
        Assert.Equal(40, LndCfEligibility.Age(new DateOnly(1985, 12, 10), Today));
        Assert.Equal(41, LndCfEligibility.Age(new DateOnly(1985, 12, 9), Today));
    }

    [Fact]
    public void An_active_customer_of_age_with_nothing_overdue_is_eligible() =>
        Assert.Empty(LndCfEligibility.Check(true, "28503140101234", Today, Today.AddMonths(36), 21, 65, true, None));

    [Fact]
    public void Each_reason_is_told()
    {
        // 20 today, and 66 at the end of a long term for an older customer
        Assert.Single(LndCfEligibility.Check(true, "30605010101234", Today, Today.AddMonths(12), 21, 65, true, None));
        Assert.Single(LndCfEligibility.Check(true, "26203010101234", Today, Today.AddMonths(24), 21, 65, true, None));
        Assert.Single(LndCfEligibility.Check(true, null, Today, Today.AddMonths(12), 21, 65, true, None));
        var p = LndCfEligibility.Check(false, "28503140101234", Today, Today.AddMonths(12), 21, 65, true, [("CF-0007", 12)]);
        Assert.Equal(2, p.Count);
        Assert.Contains(p, x => x.Contains("CF-0007", StringComparison.Ordinal));
        // the overdue rule can be switched off
        Assert.Empty(LndCfEligibility.Check(true, "28503140101234", Today, Today.AddMonths(12), 21, 65, false, [("CF-0007", 12)]));
    }
}
