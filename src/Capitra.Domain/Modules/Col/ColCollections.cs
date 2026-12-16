using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Col;

/// <summary>
/// COL_COLLECTION_CASES (Ahmed, 16 Dec 2026, Collections Phase 1): one overdue finance in collections, made when it is first assigned or
/// contacted. It holds the collector it is assigned to and the next action; the contacts and the promises hang on the finance.
/// </summary>
public class ColCollectionCase : AuditableEntity
{
    public long CaseId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    /// <summary>The collector's user name; empty while not assigned.</summary>
    public string? CollectorUserName { get; set; }

    public string? AssignedBy { get; set; }

    public DateTime? AssignedAt { get; set; }

    /// <summary>CALL, VISIT, LETTER, CHECK_PAYMENT or ESCALATE.</summary>
    public string? NextActionCode { get; set; }

    public DateOnly? NextActionDate { get; set; }
}

/// <summary>
/// COL_COLLECTION_CONTACTS: one contact with the customer about an overdue finance, logged by the collector after it happened (Phase 1
/// sends nothing itself). CHANNEL_CODE CALL, SMS, WHATSAPP, VISIT or LETTER; OUTCOME_CODE from the fixed list.
/// </summary>
public class ColCollectionContact : AuditableEntity
{
    public long ContactId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public string ChannelCode { get; set; } = string.Empty;

    public string OutcomeCode { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime ContactAt { get; set; }

    public string? NextActionCode { get; set; }

    public DateOnly? NextActionDate { get; set; }

    /// <summary>The promise to pay made in this contact, if any.</summary>
    public long? PromiseId { get; set; }

    /// <summary>An automatic email reminder sent by End of Day (Phase 2): DUE_SOON or OVERDUE; empty when a collector logged it.</summary>
    public string? ReminderCode { get; set; }
}

/// <summary>
/// COL_PAY_PROMISES: the customer promised to pay AMOUNT by PAY_BY_DATE. Kept once the finance's payments from MADE_DATE on reach the
/// amount; broken the day after PAY_BY_DATE if not. STATUS_CODE OPEN, KEPT or BROKEN; CLOSED_DATE the day it was kept or broken.
/// </summary>
public class ColPromiseToPay : AuditableEntity
{
    public long PromiseId { get; set; }

    public long LoanId { get; set; }

    public long ClientId { get; set; }

    public DateOnly MadeDate { get; set; }

    public DateOnly PayByDate { get; set; }

    public decimal Amount { get; set; }

    public decimal PaidAmount { get; set; }

    public string StatusCode { get; set; } = "OPEN";

    public DateOnly? ClosedDate { get; set; }
}
