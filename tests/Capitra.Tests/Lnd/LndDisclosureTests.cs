using Capitra.Application.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>The cost of a finance as the customer is told it (Ahmed, 9 Dec 2026).</summary>
public sealed class LndDisclosureTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    [Fact]
    public void One_payment_a_year_later_gives_its_own_rate()
    {
        Assert.Equal(0.10m, LndDisclosure.AnnualRate([(Start, 1000m), (Start.AddDays(365), -1100m)]));
        Assert.Equal(0m, LndDisclosure.AnnualRate([(Start, 1000m), (Start.AddDays(365), -1000m)])); // no cost
    }

    [Fact]
    public void A_flat_finance_shows_its_flat_rate_and_a_higher_effective_rate()
    {
        // 12,000 over 12 months at 10% flat: 1,200 interest, 1,100 a month
        var lines = Enumerable.Range(1, 12).Select(i => (Start.AddMonths(i), 1000m, 100m)).ToList();
        var f = LndDisclosure.Figures(financed: 12000m, upfrontFees: 0m, loanAmount: 12000m, termMonths: 12, Start, lines);
        Assert.Equal(1200m, f.TotalInterest);
        Assert.Equal(13200m, f.TotalPayable);
        Assert.Equal(1200m, f.CostOfCredit);
        Assert.Equal(10m, f.FlatRatePct);
        Assert.InRange(f.EffectiveAnnualRatePct, 19m, 21m); // a flat 10% costs about twice as much on the declining balance
    }

    [Fact]
    public void Fees_count_in_the_cost_and_raise_the_effective_rate()
    {
        var lines = Enumerable.Range(1, 12).Select(i => (Start.AddMonths(i), 1000m, 100m)).ToList();
        var plain = LndDisclosure.Figures(12000m, 0m, 12000m, 12, Start, lines);
        // 300 paid upfront and 200 added to the finance (the loan amount is 12,200 on 12,000 financed)
        var withFees = LndDisclosure.Figures(12000m, 300m, 12200m, 12, Start, lines);
        Assert.Equal(500m, withFees.TotalFees);
        Assert.Equal(13500m, withFees.TotalPayable);
        Assert.Equal(1500m, withFees.CostOfCredit);
        Assert.True(withFees.EffectiveAnnualRatePct > plain.EffectiveAnnualRatePct);
    }
}
