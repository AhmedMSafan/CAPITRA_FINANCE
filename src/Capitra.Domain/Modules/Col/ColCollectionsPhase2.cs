using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_SETTLEMENTS (Ahmed, 17 Dec 2026, Preview 10): a settlement of an overdue finance. The collector proposes paying TO_PAY by PAY_BY_DATE
/// with parts of the pay-off waived; a second user approves it in the Inbox (COL_SETTLEMENT_APPROVAL). Paid in full by the date: the finance
/// is closed and what is left is waived (rule LND_SETTLEMENT_WAIVER). Not paid: EXPIRED and nothing is waived.
/// STATUS_CODE PENDING, APPROVED, REJECTED, PAID or EXPIRED. One PENDING or APPROVED settlement per finance.
/// </summary>
public class ColSettlement : AuditableEntity
{
    public long SettlementId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public DateOnly ProposedDate { get; set; }

    public DateOnly PayByDate { get; set; }

    /// <summary>ONE (one payment) or UP_TO_3 (up to 3 payments by the date).</summary>
    public string PaidInCode { get; set; } = "ONE";

    public string Reason { get; set; } = string.Empty;

    // the pay-off on the day it was proposed, part by part, and what is waived of each
    public decimal PrincipalDueAmount { get; set; }

    public decimal PrincipalWaiveAmount { get; set; }

    public decimal InterestDueAmount { get; set; }

    public decimal InterestWaiveAmount { get; set; }

    public decimal LateFeeDueAmount { get; set; }

    public decimal LateFeeWaiveAmount { get; set; }

    /// <summary>Charges and insurance due.</summary>
    public decimal ChargesDueAmount { get; set; }

    public decimal ChargesWaiveAmount { get; set; }

    /// <summary>What the customer pays: the pay-off less the waived parts.</summary>
    public decimal SettlementAmount { get; set; }

    public decimal WaiveAmount { get; set; }

    public string StatusCode { get; set; } = "PENDING";

    public long? WorkflowInstanceId { get; set; }

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? DecisionComment { get; set; }

    /// <summary>Paid towards the settlement since it was proposed (finance payments).</summary>
    public decimal PaidAmount { get; set; }

    /// <summary>What was waived when it was paid (the GL of rule LND_SETTLEMENT_WAIVER).</summary>
    public decimal WaivedAmount { get; set; }

    /// <summary>The day it was paid, rejected or expired.</summary>
    public DateOnly? ClosedDate { get; set; }

    /// <summary>The Pay off payment that completed it (none when the payments before had already reached the amount).</summary>
    public string? PaymentGlTranSetId { get; set; }

    public string? WaiverGlTranSetId { get; set; }
}

/// <summary>
/// COL_LEGAL_CASES (Ahmed, 17 Dec 2026, Preview 11): a finance sent to legal by a Collections supervisor. It stays on the worklist with
/// "In legal". STAGE_CODE PREPARING, FILED, IN_COURT, JUDGMENT, ENFORCEMENT or CLOSED; one case not CLOSED per finance.
/// </summary>
public class ColLegalCase : AuditableEntity
{
    public long LegalCaseId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    /// <summary>COL_LKP_LEGAL_CASE_TYPES.</summary>
    public string CaseTypeCode { get; set; } = string.Empty;

    /// <summary>COL_LKP_LAWYERS.</summary>
    public string LawyerCode { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public DateOnly SentDate { get; set; }

    public string SentBy { get; set; } = string.Empty;

    public string StageCode { get; set; } = "PREPARING";

    public string? CaseNumber { get; set; }

    public string? CourtName { get; set; }

    public DateOnly? FiledDate { get; set; }

    public decimal? AmountClaimed { get; set; }

    public DateOnly? NextHearingDate { get; set; }

    // the stage's own facts (Ahmed, 17 Dec 2026, Preview 21): Judgment, Enforcement, Closed

    public DateOnly? JudgmentDate { get; set; }

    /// <summary>WON, PARTLY_WON or LOST.</summary>
    public string? JudgmentResultCode { get; set; }

    public decimal? AmountAwarded { get; set; }

    public DateOnly? EnforcementDate { get; set; }

    public decimal? AmountRecovered { get; set; }

    /// <summary>PAID, SETTLED, UNENFORCEABLE or WITHDRAWN; required to close.</summary>
    public string? ClosingReasonCode { get; set; }

    public DateOnly? ClosedDate { get; set; }
}

/// <summary>COL_LEGAL_HEARINGS: a hearing of a legal case, what happened and the next hearing date.</summary>
public class ColLegalHearing : AuditableEntity
{
    public long HearingId { get; set; }

    public long LegalCaseId { get; set; }

    public DateOnly HearingDate { get; set; }

    public string Outcome { get; set; } = string.Empty;

    public DateOnly? NextHearingDate { get; set; }
}

/// <summary>
/// COL_LEGAL_FEES: a fee of a legal case (rule "Legal fee" of product COLLECTION). CHARGED_TO_CODE CUSTOMER (a due of the customer in Pay
/// Customer Dues, paid by rule "Legal fee payment") or COMPANY (our expense). PAID_AT: the day the customer finished paying it back.
/// </summary>
public class ColLegalFee : AuditableEntity
{
    public long FeeId { get; set; }

    public long LegalCaseId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public DateOnly FeeDate { get; set; }

    public string FeeName { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string ChargedToCode { get; set; } = "CUSTOMER";

    public decimal PaidAmount { get; set; }

    public DateTime? PaidAt { get; set; }

    public string? GlTranSetId { get; set; }

    /// <summary>What Treasury has paid the case's lawyer of this fee (Legal fees to lawyer, 18 Dec 2026).</summary>
    public decimal LawyerPaidAmount { get; set; }

    /// <summary>A reversal after approval (Ahmed, 22 Dec 2026): PENDING while it waits for approval, REVERSED once done; null otherwise.</summary>
    public string? ReversalStatusCode { get; set; }

    public string? ReversalReason { get; set; }

    public string? ReversalRequestedBy { get; set; }

    public DateTime? ReversalRequestedAt { get; set; }

    public string? ReversedBy { get; set; }

    public DateTime? ReversedAt { get; set; }
}

/// <summary>COL_LEGAL_FEE_PAYMENTS: a part of a legal fee paid back by the customer from one payment source.</summary>
public class ColLegalFeePayment : AuditableEntity
{
    public long FeePaymentId { get; set; }

    public long FeeId { get; set; }

    public long ClientId { get; set; }

    public long RepaymentSourceId { get; set; }

    public long RepaymentTxnId { get; set; }

    public DateOnly PaymentDate { get; set; }

    public decimal PaymentAmount { get; set; }

    public string? GlTranSetId { get; set; }
}

/// <summary>COL_LKP_LAWYERS: the lawyers a finance can be sent to (external lawyers and the legal department).</summary>
public class ColLkpLawyer : LookupEntity
{
}

/// <summary>COL_LKP_LEGAL_CASE_TYPES: returned cheque, breach of contract, trust receipt ...</summary>
public class ColLkpLegalCaseType : LookupEntity
{
}
