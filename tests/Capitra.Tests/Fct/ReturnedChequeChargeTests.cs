using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Fct;
using Xunit;

namespace Capitra.Tests.Fct;

/// <summary>Returned cheque charge (15 Dec 2026): charged once, when the result becomes bounced or rejected.</summary>
public sealed class ReturnedChequeChargeTests
{
    [Theory]
    [InlineData("RECEIVED", "BOUNCED", true)]
    [InlineData("DEPOSITED", "REJECTED", true)]
    [InlineData(null, "BOUNCED", true)]
    [InlineData("BOUNCED", "BOUNCED", false)]
    [InlineData("REJECTED", "BOUNCED", false)]
    [InlineData("DEPOSITED", "COLLECTED", false)]
    public void Charged_only_when_the_cheque_comes_back(string? before, string after, bool charged) =>
        Assert.Equal(charged, ColReturnedChequeCharges.Charges(before, after));

    [Fact]
    public void Settings_and_actions_exist()
    {
        var s = ModuleSettingCatalog.All.Single(x => x.Code == ModuleSettingCatalog.Codes.LndReturnedChequeCharge);
        Assert.Equal("50", s.Default);
        Assert.Equal("true", ModuleSettingCatalog.All.Single(x => x.Code == ModuleSettingCatalog.Codes.LndReturnedChequeRecover).Default);
        Assert.Contains(ProductActions.All, a => a.ActionCode == ProductActions.ReturnedChequeCharge && a.AmountCodes.Contains("CHARGE_AMOUNT"));
        Assert.Contains(ProductActions.All, a => a.ActionCode == ProductActions.ReturnedChequeChargePayment && a.AmountCodes.Contains("PAYMENT_AMOUNT"));
    }
}
