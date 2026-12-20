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
/// Collection's approvals through the Inbox (agreed with Ahmed, 20 Dec 2026, Preview 56): a bank transfer, its reversal and a payment
/// reversal. Describes each request for the approval screen and carries it out when it is approved. The services are taken when needed.
/// </summary>
public sealed class ColApprovalHandler(ICapitraDbContext db, IServiceProvider services) : IWfeApprovalHandler
{
    private static readonly string[] Codes =
        [ColBankTransferService.TransferApproval, ColBankTransferService.ReverseApproval, ColPaymentReversalService.ReversalApproval];

    public bool Handles(string typeCode) => Codes.Contains(typeCode);

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private static string D(DateOnly d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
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
            await poster.DecideReversalAsync(t, action, approver, cancellationToken);
        }
        else await poster.DecideAsync(t, action, approver, comment, cancellationToken);
    }
}
