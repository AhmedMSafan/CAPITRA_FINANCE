using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Lnd;

/// <summary>
/// LND_PROVISION_RUNS (Ahmed, 22 Dec 2026): one provisioning run, at month-end by End of Day or on demand. Each active finance gets its stage and
/// bucket from its days late, and its provision (rate of the bucket × principal and unpaid income taken); only the change since the last run posts.
/// </summary>
public class LndProvisionRun : AuditableEntity
{
    public long ProvisionRunId { get; set; }

    public DateOnly RunDate { get; set; }

    public bool IsMonthEnd { get; set; }

    public int LoansCount { get; set; }

    /// <summary>The provision on all the finances after the run.</summary>
    public decimal ProvisionAmount { get; set; }

    public decimal ChargedAmount { get; set; }

    public decimal ReleasedAmount { get; set; }

    public bool IsGlPosted { get; set; }

    public string? GlTranSetIds { get; set; }
}

/// <summary>LND_PROVISIONS: one finance in a provisioning run.</summary>
public class LndProvision : AuditableEntity
{
    public long ProvisionId { get; set; }

    public long ProvisionRunId { get; set; }

    public long LoanId { get; set; }

    public int DaysLate { get; set; }

    public int StageNo { get; set; }

    public int BucketNo { get; set; }

    public decimal RatePct { get; set; }

    /// <summary>Principal still owed, with the interest and late fees taken to income and not paid (suspense excluded).</summary>
    public decimal BaseAmount { get; set; }

    public decimal RequiredAmount { get; set; }

    public decimal PreviousAmount { get; set; }

    /// <summary>Required less previous: more provision (positive) or a release (negative).</summary>
    public decimal ChangeAmount { get; set; }
}
