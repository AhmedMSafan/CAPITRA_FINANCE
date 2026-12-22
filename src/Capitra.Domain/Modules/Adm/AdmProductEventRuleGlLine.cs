using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Adm;

/// <summary>
/// ADM_PRODUCT_EVENT_RULE_GL_LINES: a GL entry line of a product event rule (FINOVA_FINANCEING ADM_PRODUCT_EVENT_ACCOUNTING_LINES).
/// A line without a rule charge belongs to the rule itself; a line with one posts that charge.
/// The account is taken straight from the chart of accounts, in place of FINOVA_FINANCEING's account roles and mappings.
/// </summary>
public class AdmProductEventRuleGlLine : AuditableEntity
{
    public long RuleGlLineId { get; set; }

    public long ProductEventRuleId { get; set; }

    /// <summary>Null for a line of the rule itself (FINOVA_FINANCEING scope RULE); set for a charge's line (scope COMPONENT).</summary>
    public long? RuleChargeId { get; set; }

    public int LineNo { get; set; } = 10;

    /// <summary>The journal of the event's posting the line goes to (1, 2 ...), e.g. booking and payment to the developer.</summary>
    public int JournalNo { get; set; } = 1;

    /// <summary>D or C.</summary>
    public string DebitCreditCode { get; set; } = string.Empty;

    /// <summary>The event figure the line posts, one of <see cref="RuleAmounts"/> or, on a charge's line, <see cref="ChargeAmounts"/>.</summary>
    public string AmountCode { get; set; } = string.Empty;

    /// <summary>ACCOUNT (the account below) or BANK_ACCOUNT (the GL account of the bank account chosen at the event).</summary>
    public string AccountSourceCode { get; set; } = AccountSourceAccount;

    /// <summary>GL_ACCOUNTS.ACCOUNT_ID, a posting account; empty when the account comes from the bank account.</summary>
    public long? AccountId { get; set; }

    public string? DescriptionTemplate { get; set; }

    public bool IsActive { get; set; } = true;

    public const string AccountSourceAccount = "ACCOUNT";

    public const string AccountSourceBankAccount = "BANK_ACCOUNT";

    /// <summary>
    /// Figures a rule's own lines can post: a purchased portfolio disbursement (PP_DISBURSE), the cheque amount, and a retail loan payout
    /// (LND_DISBURSE: the loan amount, and the net paid out once the deducted charges are taken), and a retail loan receipt
    /// (LND_RECEIPT: the money received by bank account, credit balance used or kept, and each part paid), and the retail end of day
    /// (LND_EOD: interest accrued, late fees charged, each to income or to suspense, and what moves into or out of suspense), and the
    /// retail write-off (LND_WRITE_OFF: principal, interest and late fees from income or from suspense, charges and insurance), and the
    /// recovery on a written-off loan (LND_RECOVERY: the receipt amounts above and RECOVERY_AMOUNT, the recovery income), and the month-end
    /// provision (LND_PROVISION: PROVISION_CHARGED, more provision, and PROVISION_RELEASED, provision no longer needed); a part prepayment
    /// or early settlement posts LND_RECEIPT with its fee as PREPAYMENT_FEE_AMOUNT. A screening invoice posts INVOICE_AMOUNT (receivable),
    /// USER_FEE_AMOUNT and INQUIRY_FEE_AMOUNT (income), and its payment PAYMENT_AMOUNT.
    /// </summary>
    public static readonly string[] RuleAmounts =
    [
        "FACE_VALUE", "DISCOUNT", "MARGIN_DEFERRED", "MARGIN_IMMEDIATE", "PURCHASE_PRICE", "CHEQUE_AMOUNT", "PRINCIPAL_AMOUNT", "NET_PAYOUT_AMOUNT",
        "BANK_RECEIPT_AMOUNT", "CREDIT_USED_AMOUNT", "CREDIT_KEPT_AMOUNT", "PRINCIPAL_PAID", "INTEREST_PAID", "CHARGES_PAID", "INSURANCE_PAID", "LATE_FEE_PAID",
        "INTEREST_ACCRUED", "INTEREST_SUSPENDED", "LATE_FEE_CHARGED", "LATE_FEE_SUSPENDED",
        "INTEREST_TO_SUSPENSE", "INTEREST_FROM_SUSPENSE", "LATE_FEE_TO_SUSPENSE", "LATE_FEE_FROM_SUSPENSE",
        "PRINCIPAL_WRITTEN_OFF", "INTEREST_WRITTEN_OFF", "INTEREST_SUSPENSE_WRITTEN_OFF", "LATE_FEE_WRITTEN_OFF", "LATE_FEE_SUSPENSE_WRITTEN_OFF",
        "CHARGES_WRITTEN_OFF", "INSURANCE_WRITTEN_OFF", "RECOVERY_AMOUNT", "PREPAYMENT_FEE_AMOUNT",
        "PROVISION_CHARGED", "PROVISION_RELEASED",
        "INVOICE_AMOUNT", "USER_FEE_AMOUNT", "INQUIRY_FEE_AMOUNT", "PAYMENT_AMOUNT",
    ];

    /// <summary>Figures of one charge: the whole amount, or the part taken to income later (pro-rated) or at once.</summary>
    public static readonly string[] ChargeAmounts = ["CHARGE_AMOUNT", "CHARGE_DEFERRED", "CHARGE_IMMEDIATE"];
}
