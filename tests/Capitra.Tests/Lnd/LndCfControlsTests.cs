using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Lnd;
using Xunit;

namespace Capitra.Tests.Lnd;

/// <summary>Consumer finance money-out controls (Ahmed, 9 Dec 2026).</summary>
public sealed class LndCfControlsTests
{
    private static LndCfPaymentFacts Ready(bool needsProof = false, bool confirmed = false) =>
        new("CLEAR", "Clear", CreditApproved: true, LndCfFinanceRules.Claim.Paid, Delivered: true, needsProof, confirmed, SupplierActive: true,
            "VERIFIED", PaidBefore: false);

    [Fact]
    public void A_ready_finance_meets_every_line_of_the_checklist()
    {
        var list = LndCfControlRules.PaymentChecklist(Ready());
        Assert.Equal(8, list.Count);
        Assert.All(list, x => Assert.True(x.Ok));
        LndCfControlRules.CheckPaymentChecklist(list);
        Assert.All(LndCfControlRules.PaymentChecklist(Ready() with { ClaimStatusCode = LndCfFinanceRules.Claim.None, ComplianceCode = "DUE" }), x => Assert.True(x.Ok));
    }

    [Fact]
    public void Each_open_line_stops_the_payment_and_says_what_to_do()
    {
        var list = LndCfControlRules.PaymentChecklist(Ready() with
        {
            ComplianceCode = "PENDING", ClaimStatusCode = LndCfFinanceRules.Claim.Open, Delivered = false, SupplierBankStatus = "PENDING", PaidBefore = true,
        });
        Assert.Equal(new[] { "COMPLIANCE", "CLAIM", "DELIVERY", "BANK_ACCOUNT", "NOT_PAID" }, list.Where(x => !x.Ok).Select(x => x.Code));
        Assert.All(list.Where(x => !x.Ok), x => Assert.False(string.IsNullOrWhiteSpace(x.Note)));
        var ex = Assert.Throws<BusinessRuleException>(() => LndCfControlRules.CheckPaymentChecklist(list));
        Assert.Contains("Upfront claim paid", ex.Message, StringComparison.Ordinal);
        Assert.False(LndCfControlRules.PaymentChecklist(Ready() with { SupplierBankStatus = null }).Single(x => x.Code == "BANK_ACCOUNT").Ok);
    }

    [Fact]
    public void A_down_payment_the_supplier_took_needs_its_receipt_confirmed()
    {
        Assert.False(LndCfControlRules.PaymentChecklist(Ready(needsProof: true)).Single(x => x.Code == "DOWN_PAYMENT").Ok);
        Assert.True(LndCfControlRules.PaymentChecklist(Ready(needsProof: true, confirmed: true)).Single(x => x.Code == "DOWN_PAYMENT").Ok);

        Assert.True(LndCfControlRules.DownPaymentNeedsProof(new LndLoan { DownPaymentCollectorCode = "SUPPLIER", DownPaymentAmount = 1000 }));
        Assert.False(LndCfControlRules.DownPaymentNeedsProof(new LndLoan { DownPaymentCollectorCode = "COMPANY", DownPaymentAmount = 1000 })); // in our claim
        Assert.False(LndCfControlRules.DownPaymentNeedsProof(new LndLoan { DownPaymentCollectorCode = "SUPPLIER", DownPaymentAmount = 0 }));
    }

    [Fact]
    public void Segregation_keeps_the_entering_and_approving_person_from_paying()
    {
        // the person who entered the finance approves neither its credit nor its payment
        Assert.Throws<BusinessRuleException>(() => LndCfControlRules.CheckSegregation(LndCfFinanceRules.Credit, "EMP:E1", null, "EMP:E1"));
        Assert.Throws<BusinessRuleException>(() => LndCfControlRules.CheckSegregation(LndCfFinanceRules.SupplierPayment, "EMP:E1", "EMP:E2", "EMP:E1"));
        // the credit approver does not pay the supplier
        Assert.Throws<BusinessRuleException>(() => LndCfControlRules.CheckSegregation(LndCfFinanceRules.SupplierPayment, "EMP:E1", "EMP:E2", "EMP:E2"));
        LndCfControlRules.CheckSegregation(LndCfFinanceRules.SupplierPayment, "EMP:E1", "EMP:E2", "EMP:E3");
        LndCfControlRules.CheckSegregation(LndCfFinanceRules.Credit, "EMP:E1", null, "EMP:E2");
        // the other steps are not covered
        LndCfControlRules.CheckSegregation(LndCfFinanceRules.Delivery, "EMP:E1", null, "EMP:E1");
    }
}
