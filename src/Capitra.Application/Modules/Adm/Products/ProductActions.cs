namespace Capitra.Application.Modules.Adm.Products;

/// <summary>
/// An action of a product that posts GL outside the workflow, e.g. a button. The code knows where each action happens,
/// so the list is fixed here; Admin Setup only links each action to the product event rule it posts (ADM_PRODUCT_ACTIONS).
/// </summary>
/// <param name="ModuleCode">The module whose GL transaction set ID the posting takes (CAP-{ModuleCode}-...).</param>
/// <param name="AmountCodes">The figures the action passes to the rule's GL lines.</param>
/// <summary>UsedOn: the screen and button the action runs from, as Admin Setup shows it.</summary>
public sealed record ProductActionDefinition(
    string ActionCode, string ProductCode, string ActionNameEn, string ActionNameAr, string Description, string ModuleCode,
    IReadOnlyList<string> AmountCodes, string CostCenter, string BusinessLine, string UsedOn = "");

public static class ProductActions
{
    public const string ChequeBatchSubmit = "CHW_BATCH_SUBMIT";
    public const string ChequeCollection = "CHQ_COLLECTION";
    public const string BankTransferReceipt = "COL_BANK_TRANSFER";
    public const string BankTransferReversal = "COL_BANK_TRANSFER_REVERSAL";
    public const string TreasuryDisburse = "TRS_DISBURSE_EXECUTE";
    public const string ReverseDrawdown = "TRS_RF_DRAWDOWN";
    public const string ReverseTransferConfirm = "TRS_RF_TRANSFER_CONFIRM";
    public const string ScreeningInvoiceIssue = "SCR_INVOICE_ISSUE";
    public const string ScreeningInvoicePayment = "SCR_INVOICE_PAYMENT";
    public const string CfClaimPayment = "CF_CLAIM_PAYMENT";
    public const string ReturnedChequeCharge = "CHQ_RETURN_CHARGE";
    public const string ReturnedChequeChargePayment = "CHQ_RETURN_CHARGE_PAYMENT";
    public const string LegalFee = "COL_LEGAL_FEE";
    public const string LegalFeePayment = "COL_LEGAL_FEE_PAYMENT";
    public const string CustomerRefund = "COL_CUSTOMER_REFUND";

    /// <summary>The consumer finance product (goods bought from a supplier on finance).</summary>
    public const string ConsumerFinanceProduct = "CONSUMER_GOODS_FINANCE";

    /// <summary>The screening service product (Federation member companies' screening fees).</summary>
    public const string ScreeningProduct = "SCREENING";

    public static readonly IReadOnlyList<ProductActionDefinition> All =
    [
        new(ChequeBatchSubmit, "CHEQUE_WALLET", "Cheque batch submission", "إرسال دفعة الشيكات إلى المحفظة",
            "Cheques Wallet, Cheque Batch page: Submit to wallet. The batch's cheques enter the client wallet.", "CHW",
            ["CHEQUE_AMOUNT"], "3100", "CHEQUE_WALLET",
            "Cheques Wallet › Cheque Batch page › Submit to wallet button"),
        new(ChequeCollection, "COLLECTION", "Cheque collection", "تحصيل الشيكات",
            "Collection and Repayments, Cheques Collection page: Apply Bank Results. The collected cheques' money is in the deposit bank account.",
            "COL", ["CHEQUE_AMOUNT"], "3100", "COLLECTION",
            "Collection and Repayments › Cheques Collection page › Apply Bank Results button"),
        // returned cheques (Ahmed, 15 Dec 2026). The collection actions belong to product COLLECTION, apart from the Cheques Wallet (16 Dec 2026).
        new(ReturnedChequeCharge, "COLLECTION", "Returned cheque charge", "مصروف الشيك المرتد",
            "Collection and Repayments, Cheques Collection page: Apply Bank Results with a cheque bounced or rejected. CHARGE_AMOUNT is the bank's "
            + "charge, our bank charge expense, taken from the deposit account (the rule's bank-account line is that account's GL).",
            "COL", ["CHARGE_AMOUNT"], "3100", "COLLECTION",
            "Collection and Repayments › Cheques Collection page › Apply Bank Results button (a bounced or rejected cheque)"),
        new(ReturnedChequeChargePayment, "COLLECTION", "Returned cheque charge payment", "سداد مصروف الشيك المرتد",
            "Collection › Pay Customer Dues: Pay on a returned cheque charge. PAYMENT_AMOUNT is paid from the customer's unallocated receipts "
            + "(230104) and recovers our bank charge expense.",
            "COL", ["PAYMENT_AMOUNT"], "3100", "COLLECTION",
            "Collection › Pay Customer Dues › Pay (a returned cheque charge)"),
        // legal cases (Ahmed, 17 Dec 2026, Collections Phase 2)
        new(LegalFee, "COLLECTION", "Legal fee", "أتعاب ومصروفات قضائية",
            "Collections, the customer collection page: Add fee on a legal case. FEE_AMOUNT is the court or lawyer fee, our legal expense, due to "
            + "the lawyer or court (paid out by Treasury). Charged to the customer: it is also a due of the customer in Pay Customer Dues.",
            "COL", ["FEE_AMOUNT"], "3100", "COLLECTION",
            "Collection › Collections Worklist › the customer collection page › Legal fees › Add fee"),
        new(LegalFeePayment, "COLLECTION", "Legal fee payment", "سداد المصروفات القضائية",
            "Collection › Pay Customer Dues: Pay on a legal fee charged to the customer. PAYMENT_AMOUNT is paid from the customer's unallocated "
            + "receipts (230104) and recovers our legal expense.",
            "COL", ["PAYMENT_AMOUNT"], "3100", "COLLECTION",
            "Collection › Pay Customer Dues › Pay (a legal fee)"),
        // the customer's money paid back (Ahmed, 25 Dec 2026)
        new(CustomerRefund, "COLLECTION", "Customer refund", "رد مبالغ للعميل",
            "Collection › Pay Customer Dues: Refund to the customer (and its approval). REFUND_AMOUNT is paid from the customer's unallocated receipts "
            + "(230104) to their bank account, out of our current account (the rule's bank-account line is that account's GL).",
            "COL", ["REFUND_AMOUNT"], "3100", "COLLECTION",
            "Collection › Pay Customer Dues › Refund to the customer, or the approval's Approve"),
        new(BankTransferReceipt, "COLLECTION", "Bank transfer receipt", "استلام تحويل بنكي",
            "Collection and Repayments, New Bank Transfer: Save, or Approve when Collection Settings ask for a second user. The customer's money is in our "
            + "current account at the bank (TRANSFER_AMOUNT; the rule's bank-account line is that account's GL).",
            "COL", ["TRANSFER_AMOUNT"], "3100", "COLLECTION",
            "Collection and Repayments › New Bank Transfer › Save, or the approval step's Approve"),
        new(BankTransferReversal, "COLLECTION", "Bank transfer reversal", "عكس تحويل بنكي",
            "Collection and Repayments, a bank transfer's page: Reverse (and its approval when Collection Settings ask for a second user). The money goes "
            + "back out of our current account and the customer is no longer owed it (TRANSFER_AMOUNT; the rule's bank-account line is that account's GL).",
            "COL", ["TRANSFER_AMOUNT"], "3100", "COLLECTION",
            "Collection and Repayments › Bank transfer page › Reverse"),
        new(TreasuryDisburse, "TREASURY", "Treasury disbursement", "صرف الخزينة",
            "Treasury, Treasury Disburse page: Execute. BANK_DRAWDOWN is each bank line (the bank puts it in our account at that bank); "
            + "PAYMENT_AMOUNT is each line, own funds included, paid to the client from that account (the rule's bank-account lines).",
            "TRS", ["BANK_DRAWDOWN", "PAYMENT_AMOUNT"], "3100", "TREASURY",
            "Treasury › Treasury Disburse page › Execute button"),
        // reverse factoring has its own rules and accounts (Ahmed, 7 Nov 2026): the drawdown at Execute, each supplier's transfer when the bank confirms it
        new(ReverseDrawdown, "TREASURY", "Reverse factoring drawdown", "سحب التخصيم العكسي",
            "Treasury, Treasury Disburse page: Execute of a reverse factoring disbursement. BANK_DRAWDOWN is each bank line: the bank puts it in our "
            + "account at that bank (the rule's bank-account lines). Own funds post nothing here.",
            "TRS", ["BANK_DRAWDOWN"], "3100", "FACTORING",
            "Treasury › Treasury Disburse page › Execute button (reverse factoring disbursement)"),
        new(ReverseTransferConfirm, "TREASURY", "Reverse factoring supplier transfer", "تحويل مورد التخصيم العكسي",
            "Treasury, Treasury Disburse page: Confirm transfer. PAYMENT_AMOUNT is the supplier's transfer, paid from our account (the rule's "
            + "bank-account lines); the buyer owes it at maturity.",
            "TRS", ["PAYMENT_AMOUNT"], "3100", "FACTORING",
            "Treasury › Treasury Disburse page › Confirm transfer button"),
        // screening billing (Ahmed, 22 Nov 2026): the invoice on its accounting date (the period's last day, issued by the End of Day), its
        // cancellation (the same entry reversed), and each payment received
        new(ScreeningInvoiceIssue, ScreeningProduct, "Screening invoice", "فاتورة خدمة الفحص",
            "Screening › Billing: an invoice issued (by the End of Day on the period's last day, or by Issue). INVOICE_AMOUNT is the total the "
            + "company owes; USER_FEE_AMOUNT and INQUIRY_FEE_AMOUNT its two parts. Cancelling the invoice posts the same entry reversed.",
            "SCR", ["INVOICE_AMOUNT", "USER_FEE_AMOUNT", "INQUIRY_FEE_AMOUNT"], "3100", "SCREENING",
            "Screening › Billing page › Issue button, and the End of Day on the period's last day; Cancel posts it reversed"),
        new(ScreeningInvoicePayment, ScreeningProduct, "Screening invoice payment", "سداد فاتورة خدمة الفحص",
            "Screening › Billing: Record payment. PAYMENT_AMOUNT is the money received into the bank account chosen (the rule's bank-account line) "
            + "against the invoice's receivable.",
            "SCR", ["PAYMENT_AMOUNT"], "3100", "SCREENING",
            "Screening › Billing page › Record payment button"),
        // consumer finance (Ahmed, 26-27 Nov 2026): paying the upfront claim in Collection is a button, not a workflow step, so it reaches its
        // rule through an action
        new(CfClaimPayment, ConsumerFinanceProduct, "Consumer finance claim payment", "سداد مطالبة التمويل الاستهلاكي",
            "Collection › Customer Payments: Pay Claim on a consumer finance's upfront claim, from the customer's payment source (27 Nov 2026). "
            + "PAYMENT_AMOUNT is the amount paid from the customer's unallocated receipts (230104); CHARGES_PAID_AMOUNT the upfront charges in it "
            + "(receivable paid, and earned); INSURANCE_PAID_AMOUNT the insurance premium, owed to the insurer (230803); DOWN_PAYMENT_AMOUNT the down "
            + "payment we take, held for the supplier.",
            "CGF", ["PAYMENT_AMOUNT", "CHARGES_PAID_AMOUNT", "INSURANCE_PAID_AMOUNT", "DOWN_PAYMENT_AMOUNT"], "3100", "CONSUMER_FINANCE",
            "Collection › Customer Payments › Pay Claim (a consumer finance claim)"),
    ];

    public static ProductActionDefinition? Find(string? actionCode) => All.FirstOrDefault(x => x.ActionCode == actionCode);
}
