using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Insurance paid upfront or spread over the bills (15 Dec 2026).</summary>
public sealed class LndInsuranceSpreadTests
{
    [Fact]
    public void Spread_parts_are_equal_and_add_up_to_the_premium()
    {
        var parts = LndCfFinanceRules.SpreadInsurance(1000m, 12);
        Assert.Equal(12, parts.Length);
        Assert.All(parts[..^1], p => Assert.Equal(83.33m, p));
        Assert.Equal(83.37m, parts[^1]);
        Assert.Equal(1000m, parts.Sum());
    }

    [Fact]
    public void Nothing_to_spread_gives_zero_parts() => Assert.All(LndCfFinanceRules.SpreadInsurance(0, 6), p => Assert.Equal(0m, p));

    [Theory]
    [InlineData(null, 1200)]
    [InlineData("UPFRONT", 1200)]
    [InlineData("SPREAD", 0)]
    public void The_claim_takes_the_premium_only_when_upfront(string? timing, decimal claimed)
    {
        var loan = new LndLoan { IsInsuranceRequired = true, InsurancePremiumAmount = 1200, InsuranceTimingCode = timing };
        Assert.Equal(claimed, LndCfFinanceRules.ClaimInsurance(loan));
    }
}
