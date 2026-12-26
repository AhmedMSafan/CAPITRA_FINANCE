using Capitra.Application.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>FRA income check (15 Dec 2026): all monthly instalments against the verified income.</summary>
public sealed class LndIncomeCheckTests
{
    [Fact]
    public void Within_the_limit_has_no_problem() => Assert.Null(LndIncomeCheck.Problem(1820, 1250, 1500, 10000, 50));

    [Fact]
    public void Exactly_the_limit_is_allowed() => Assert.Null(LndIncomeCheck.Problem(2000, 2000, 1000, 10000, 50));

    [Fact]
    public void Over_the_limit_is_a_problem()
    {
        var p = LndIncomeCheck.Problem(3000, 1250, 1500, 10000, 50);
        Assert.NotNull(p);
        Assert.Contains("57.5%", p, StringComparison.Ordinal);
    }

    [Fact]
    public void Income_and_other_lenders_are_required()
    {
        var e = LndLoanService.CheckIncome(new LndLoanRequestDto(1, null, 1000, 12, null, null, null));
        Assert.True(e.ContainsKey("monthlyIncomeAmount"));
        Assert.True(e.ContainsKey("otherLendersInstalmentsAmount"));
        Assert.Empty(LndLoanService.CheckIncome(new LndLoanRequestDto(1, null, 1000, 12, null, null, null, MonthlyIncomeAmount: 10000,
            OtherLendersInstalmentsAmount: 0)));
    }
}
