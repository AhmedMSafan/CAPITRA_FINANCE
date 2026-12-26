using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// Collection's approvals through the Inbox (agreed with Ahmed, 20 Dec 2026, Preview 56): a bank transfer, its reversal, a payment reversal,
/// a settlement, a repossession, the sale of the repossessed goods and an assignment rule. Describes each request for the approval screen and carries it out when it is approved. The services are taken when needed.
/// </summary>
public sealed class ColApprovalHandler(ICapitraDbContext db, IServiceProvider services) : IWfeApprovalHandler
{
    private static readonly string[] Codes =
        [ColBankTransferService.TransferApproval, ColBankTransferService.ReverseApproval, ColPaymentReversalService.ReversalApproval,
         ColSettlementService.SettlementApproval, ColPhase3Service.RepossessionApproval, ColPhase3Service.SaleApproval, ColPhase3Service.RuleApproval,
         ColPendingActions.PayDue, ColPendingActions.ChequeResults, ColPendingActions.LegalFee, ColCustomerRefundService.Approval,
         ColReversalService.FeeReverse, ColReversalService.RepossessionReverse, ColReversalService.SaleReverse];

    public bool Handles(string typeCode) => Codes.Contains(typeCode);

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private static string D(DateOnly d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Loan(long loanId) =>
        new() { ["loanId"] = loanId.ToString(CultureInfo.InvariantCulture) };

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
        if (ColReversalService.Codes.Contains(typeCode))
            return await services.GetRequiredService<ColReversalService>().DescribeAsync(typeCode, entityId, cancellationToken);
        if (typeCode is ColPendingActions.PayDue or ColPendingActions.ChequeResults or ColPendingActions.LegalFee or ColCustomerRefundService.Approval)
            return await services.GetRequiredService<ColPendingActions>().DescribeAsync(entityId, cancellationToken);
        if (typeCode == ColPhase3Service.RuleApproval)
            return await services.GetRequiredService<ColPhase3Service>().DescribeRuleAsync(entityId, cancellationToken);
        if (typeCode == ColSettlementService.SettlementApproval)
        {
            var s = await db.Set<ColSettlement>().AsNoTracking().FirstOrDefaultAsync(x => x.SettlementId == entityId, cancellationToken)
                ?? throw new NotFoundException("The settlement was not found.");
            var loan = await db.Set<Domain.Modules.Lnd.LndLoan>().AsNoTracking().Where(x => x.LoanId == s.LoanId).Select(x => x.LoanNumber).FirstAsync(cancellationToken);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == s.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
            var waived = new List<string>();
            if (s.PrincipalWaiveAmount > 0) waived.Add($"Principal: {N(s.PrincipalDueAmount)} due, {N(s.PrincipalWaiveAmount)} waived");
            if (s.InterestWaiveAmount > 0) waived.Add($"Interest due: {N(s.InterestDueAmount)} due, {N(s.InterestWaiveAmount)} waived");
            if (s.LateFeeWaiveAmount > 0) waived.Add($"Late fees: {N(s.LateFeeDueAmount)} due, {N(s.LateFeeWaiveAmount)} waived");
            if (s.ChargesWaiveAmount > 0) waived.Add($"Charges and insurance: {N(s.ChargesDueAmount)} due, {N(s.ChargesWaiveAmount)} waived");
            return new([new("Finance", loan), new("Customer", client ?? "—"), new("To pay", N(s.SettlementAmount)), new("Waived", N(s.WaiveAmount)),
                    new("Pay by", D(s.PayByDate)), new("Paid in", s.PaidInCode == "ONE" ? "One payment" : "Up to 3 payments"), new("Reason", s.Reason)],
                waived, "Open the finance's collection page", "collection-case", Loan(s.LoanId), "tab=settlement");
        }
        if (typeCode is ColPhase3Service.RepossessionApproval or ColPhase3Service.SaleApproval)
        {
            var rp = await db.Set<ColRepossession>().AsNoTracking().FirstOrDefaultAsync(x => x.RepossessionId == entityId, cancellationToken)
                ?? throw new NotFoundException("The repossession was not found.");
            var view = await services.GetRequiredService<ColPhase3Service>().RepossessionAsync(rp.LoanId, cancellationToken);
            var loan = await db.Set<Domain.Modules.Lnd.LndLoan>().AsNoTracking().Where(x => x.LoanId == rp.LoanId).Select(x => x.LoanNumber).FirstAsync(cancellationToken);
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == rp.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
            var rfacts = new List<WfeApprovalFactDto> { new("Finance", loan), new("Customer", client ?? "—"), new("Goods", view.Goods) };
            var changes = new List<string>();
            if (typeCode == ColPhase3Service.RepossessionApproval)
            {
                rfacts.Add(new("Due today (pay-off)", N(view.PayoffToday)));
                rfacts.Add(new("Reason", rp.Reason));
                changes.Add("On approval, interest and late fees stop from today and the collector takes the goods back.");
            }
            else
            {
                var price = rp.SalePrice ?? 0;
                var owed = rp.OwedAtRepossession ?? 0;
                rfacts.Add(new("Sale date", rp.SaleDate is { } sd ? D(sd) : "—"));
                rfacts.Add(new("Buyer", rp.Buyer ?? "—"));
                rfacts.Add(new("Sale price", N(price)));
                rfacts.Add(new("Due at repossession", N(owed)));
                rfacts.Add(new("Paid into", view.Accounts.FirstOrDefault(a => a.AccountId == rp.AccountId)?.Label ?? "—"));
                if (owed > price) changes.Add($"Resale loss: {N(owed - price)}");
                if (price > owed) changes.Add(rp.SurplusRule == "INCOME" ? $"Surplus kept as our income: {N(price - owed)}" : $"Surplus returned to the customer: {N(price - owed)}");
                changes.Add("On approval, the finance is settled in full and closed; the GL posts.");
            }
            return new(rfacts, changes, "Open the finance's collection page", "collection-case", Loan(rp.LoanId), "tab=repossession");
        }
        if (typeCode == ColPaymentReversalService.ReversalApproval)
        {
            var r = await db.Set<ColPaymentReversal>().AsNoTracking().FirstOrDefaultAsync(x => x.ReversalId == entityId, cancellationToken)
                ?? throw new NotFoundException("The reversal was not found.");
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == r.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
            var changes = new List<string>();
            string? due = null;
            try
            {
                var p = await services.GetRequiredService<ColPaymentReversalService>().PreviewAsync(r.KindCode, r.PaymentGlTranSetId, cancellationToken);
                due = $"{p.What} · {p.DueReference}";
                changes.AddRange(p.Steps.Select(x => $"{x.Title}: {x.Detail}"));
                if (p.Blocked is { } b) changes.Add("It cannot be reversed now: " + b);
            }
            catch (BusinessRuleException ex) { changes.Add("It cannot be reversed now: " + ex.Message); }
            return new([new("Customer", client ?? "—"), new("Payment", due ?? r.PaymentGlTranSetId), new("GL of the payment", r.PaymentGlTranSetId),
                    new("Paid on", D(r.PaymentDate)), new("Amount", N(r.Amount)), new("Reason", r.Reason)],
                changes, "Open Customer Payments History", "collection-payments-history", null);
        }
        var v = await services.GetRequiredService<ColBankTransferService>().GetAsync(entityId, cancellationToken);
        var reverse = typeCode == ColBankTransferService.ReverseApproval;
        var lines = reverse ? v.ReversalGlLines : v.GlLines;
        var dr = string.Join(", ", lines.Where(x => x.Dr != 0).Select(x => x.Account).Distinct());
        var cr = string.Join(", ", lines.Where(x => x.Cr != 0).Select(x => x.Account).Distinct());
        var facts = new List<WfeApprovalFactDto>
        {
            new("Customer", v.ClientName ?? "—"), new("Amount", $"{N(v.Amount)} {v.CurrencyCode}"),
            new(reverse ? "From account" : "Into account", $"{v.BankName} · No. {v.AccountNo}"), new("Value date", D(v.ValueDate)),
            new("Bank statement reference", v.BankStatementReference ?? "—"), new("Proof of payment", v.ProofFileName ?? "—"),
            new("GL on approval", lines.Count == 0 ? v.GlProblem ?? "—" : $"Dr {dr} · Cr {cr}"),
        };
        if (reverse) facts.Add(new("Reason", v.ReversalReason ?? "—"));
        return new(facts, [], "Open the bank transfer", "collection-bank-transfer-approval",
            new Dictionary<string, string> { ["repaymentTxnId"] = entityId.ToString(CultureInfo.InvariantCulture) });
    }

    public async Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        await DecideAsync(typeCode, entityId, true, approver, comment, cancellationToken);

    public async Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        await DecideAsync(typeCode, entityId, false, approver, comment, cancellationToken);

    private async Task DecideAsync(string typeCode, long entityId, bool approve, string approver, string? comment, CancellationToken cancellationToken)
    {
        // a recall by the maker (21 Dec 2026) drops what waits as a rejection does, without the second-user check
        var checkMaker = !services.GetRequiredService<WfeRecall>().Active;
        switch (typeCode)
        {
            // reversals after approval (22 Dec 2026)
            case ColReversalService.FeeReverse:
                await services.GetRequiredService<ColReversalService>().DecideFeeAsync(entityId, approve, cancellationToken); return;
            case ColReversalService.RepossessionReverse or ColReversalService.SaleReverse:
                await services.GetRequiredService<ColReversalService>().DecideRepossessionAsync(entityId, approve, cancellationToken); return;
            case ColPendingActions.PayDue or ColPendingActions.ChequeResults or ColPendingActions.LegalFee or ColCustomerRefundService.Approval:
                await services.GetRequiredService<ColPendingActions>().DecideAsync(entityId, approve, approver, cancellationToken); return;
            case ColSettlementService.SettlementApproval:
                await services.GetRequiredService<ColSettlementService>().DecideAsync(entityId, approve, comment, checkMaker, cancellationToken); return;
            case ColPhase3Service.RepossessionApproval:
                await services.GetRequiredService<ColPhase3Service>().DecideRepossessionAsync(entityId, approve, comment, checkMaker, cancellationToken); return;
            case ColPhase3Service.SaleApproval:
                await services.GetRequiredService<ColPhase3Service>().DecideSaleAsync(entityId, approve, checkMaker, cancellationToken); return;
            case ColPhase3Service.RuleApproval:
                await services.GetRequiredService<ColPhase3Service>().DecideRuleAsync(entityId, approve, checkMaker, cancellationToken); return;
        }
        if (typeCode == ColPaymentReversalService.ReversalApproval)
        {
            var reversals = services.GetRequiredService<ColPaymentReversalService>();
            if (approve) await reversals.ApproveAsync(entityId, comment, cancellationToken);
            else await reversals.RejectAsync(entityId, comment, cancellationToken);
            return;
        }
        var t = await db.Set<ColRepaymentTransaction>().FirstOrDefaultAsync(x => x.RepaymentTxnId == entityId, cancellationToken)
            ?? throw new NotFoundException("The bank transfer was not found.");
        var poster = services.GetRequiredService<ColBankTransferPosting>();
        var action = approve ? "ACCEPT" : "REJECT";
        if (typeCode == ColBankTransferService.ReverseApproval)
        {
            if (t.StatusCode != ColBankTransferService.ReversalPending) throw new BusinessRuleException($"Bank transfer {t.RepaymentNumber} has no reversal waiting.");
            await poster.DecideReversalAsync(t, action, approver, cancellationToken, checkMaker);
        }
        else await poster.DecideAsync(t, action, approver, comment, cancellationToken, checkMaker);
    }
}
