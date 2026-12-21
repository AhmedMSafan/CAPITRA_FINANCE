using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>The FRA rules kept as CF line parameters (21 Dec 2026): early payment, banned goods, and the word list's stored form.</summary>
public sealed class LndLegalRulesTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    private static (LndLoan Loan, List<LndInstallment> Schedule) Finance(DateOnly? notice = null)
    {
        var loan = new LndLoan { DisbursementDate = Start, EarlyPayNoticeDate = notice, StatusCode = "ACTIVE" };
        var schedule = Enumerable.Range(1, 12).Select(n => new LndInstallment { InstallmentNo = n, DueDate = Start.AddMonths(n), StatusCode = "DUE" }).ToList();
        return (loan, schedule);
    }

    [Fact]
    public void Paying_early_waits_for_the_instalment()
    {
        var (loan, schedule) = Finance(new DateOnly(2025, 12, 1));
        // 15 Jan: the finance is on instalment 1
        Assert.StartsWith("Paying early is allowed from instalment 2 (from 01 Feb 2026)", LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 1, 15), 2, 30));
        Assert.Null(LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 2, 5), 2, 30));
    }

    [Fact]
    public void Paying_early_waits_for_the_written_notice()
    {
        var (loan, schedule) = Finance();
        Assert.StartsWith("Record the customer's written notice", LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 3, 5), 2, 30));
        loan.EarlyPayNoticeDate = new(2026, 3, 1);
        Assert.Contains("allowed from 31 Mar 2026", LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 3, 5), 2, 30));
        Assert.Null(LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 3, 31), 2, 30));
        // no notice days: no notice needed
        loan.EarlyPayNoticeDate = null;
        Assert.Null(LndLegalRules.EarlyPayProblem(loan, schedule, new(2026, 3, 5), 2, 0));
    }

    [Theory]
    [InlineData("Gold ring 21K", null, "gold")]
    [InlineData("Golden retriever toy", null, null)]
    [InlineData("خاتم من الذهب", null, "ذهب")]
    [InlineData("Samsung TV", "PRECIOUS_METALS", "precious metals")]
    [InlineData("Washing machine", "HOME_APPLIANCES", null)]
    public void Banned_goods_are_found_in_the_description_or_the_category(string description, string? category, string? found) =>
        Assert.Equal(found, LndLegalRules.BannedWord(LndParameterCatalog.DefaultBannedGoods, category, null, description));

    [Fact]
    public void A_word_list_is_stored_trimmed_and_once()
    {
        var d = new ModuleSettingDefinition("LND", "X", "G", "L", "", ModuleSettingType.Text, "a");
        Assert.Equal("gold, silver, ذهب", ModuleSettingCatalog.Normalize(d, " gold ,silver, Gold ،ذهب ").Value);
        Assert.NotNull(ModuleSettingCatalog.Normalize(d, " , ").Error);
    }
}
