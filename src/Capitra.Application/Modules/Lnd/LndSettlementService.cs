using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// Completing an approved Collections settlement (Ahmed, 17 Dec 2026, Preview 10). The finance's payments since the settlement was
/// proposed count towards it; what is still to pay is paid by Pay off in Pay Customer Dues (or, when the payments already reach it,
/// End of Day completes it). Then, in the caller's transaction: what is left on the books is waived by the finance's product rule
/// LND_SETTLEMENT_WAIVER, the instalments are closed, and the settlement is PAID.
/// </summary>
public sealed class LndSettlementService(ICapitraDbContext db, AdmProductEventRuleService rules, ProductActionPosting posting)
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Paid = "PAID";
    public const string Expired = "EXPIRED";

    public static LndSettlement.Waives WaivesOf(ColSettlement s) =>
        new(s.PrincipalWaiveAmount, s.InterestWaiveAmount, s.LateFeeWaiveAmount, s.ChargesWaiveAmount);

    /// <summary>The finance's approved settlement, if it has one.</summary>
    public Task<ColSettlement?> ApprovedAsync(long loanId, CancellationToken ct) =>
        db.Set<ColSettlement>().FirstOrDefaultAsync(x => x.LoanId == loanId && x.StatusCode == Approved, ct);

    /// <summary>What the finance's payments paid from the day the settlement was proposed (the allocations of payments not reversed).</summary>
    public async Task<decimal> PaidSinceAsync(long loanId, DateOnly from, CancellationToken ct) =>
        await db.Set<LndAllocation>().Where(x => x.LoanId == loanId && x.ValueDate >= from).SumAsync(x => (decimal?)x.AllocatedAmount, ct) ?? 0;

    /// <summary>What is still to pay on the settlement.</summary>
    public async Task<decimal> ToPayAsync(ColSettlement s, CancellationToken ct) =>
        Math.Max(0, s.SettlementAmount - await PaidSinceAsync(s.LoanId, s.ProposedDate, ct));

    /// <summary>
    /// Waives what is left after the payment r (its lines already allocated and saved by the caller), closes the schedule and marks the settlement PAID;
    /// returns the waiver's GL transaction set ID (none when nothing is waived). The caller closes the finance.
    /// </summary>
    public async Task<string?> CompleteAsync(LndLoan loan, IReadOnlyList<LndInstallment> schedule, ColSettlement s, LndSettlement.Result r,
        DateOnly today, string? paymentGl, CancellationToken ct)
    {
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        string? gl = null;
        if (r.Waived.Total > 0)
        {
            var plan = await rules.PlanByCodeAsync(product.ProductCode, LndSettlement.RuleCode, today, ct)
                ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndSettlement.RuleCode}. Add it in Admin > Business Lines > "
                    + "Consumer Finance > the product's Accounting rules (see setup-collections-phase2-gl.sql).");
            var lines = LndGl.Lines(plan, LndSettlement.Amounts(r), LndSettlement.AmountCodes, "a settlement");
            var doc = new ProductActionDocument("COL_SETTLEMENT", s.SettlementId.ToString(CultureInfo.InvariantCulture), $"STL-{loan.LoanNumber}", today,
                loan.CurrencyCode, $"Settlement of finance {loan.LoanNumber}: waived {r.Waived.Total:#,0.00}");
            try
            {
                // the waiver of a settlement paid in Pay Customer Dues is posted by Collection (CAP-COL, source COLLECTION, 18 Dec 2026);
                // one End of Day completes keeps the product's own
                gl = paymentGl is null
                    ? await posting.PostLinesAsync(plan, lines, LndProductTerms.TranSetCodeOf(product), "Finance settlement", "3100", product.BusinessLineCode, doc, ct)
                    : await posting.PostLinesAsync(plan, lines, ColCustomerAccountBook.TranSetCode, "Finance settlement", "3100", product.BusinessLineCode, doc, ct,
                        ColCustomerAccountBook.Source);
            }
            catch (ApexProcessException ex)
            {
                throw new BusinessRuleException($"GL posting of the settlement failed, nothing was paid: {GlPostingApi.CleanMessage(ex.Message)}");
            }
        }

        LndSettlement.Close(loan, schedule, r, today);
        s.StatusCode = Paid;
        s.PaidAmount = await PaidSinceAsync(loan.LoanId, s.ProposedDate, ct);
        s.WaivedAmount = r.Waived.Total;
        s.ClosedDate = today;
        s.PaymentGlTranSetId = paymentGl;
        s.WaiverGlTranSetId = gl;
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "WAIVER", EventDate = today, EventAmount = r.Waived.Total, GlTranSetId = gl,
            SourceDocumentType = "COL_SETTLEMENT", SourceDocumentId = s.SettlementId,
            Notes = Cut($"Settlement {s.SettlementId} paid ({s.PaidAmount:#,0.00}): waived principal {r.Waived.Principal:#,0.00}, interest {r.Waived.Interest:#,0.00}, "
                + $"late fees {r.Waived.LateFee:#,0.00}, charges and insurance {r.Waived.Charges + r.Waived.Insurance:#,0.00}."),
        });
        loan.DaysLate = 0;
        loan.IsWriteOffProposed = false;
        await db.SaveChangesAsync(ct);
        return gl;
    }

    private static string Cut(string text) => text.Length > 1000 ? text[..1000] : text;
}
