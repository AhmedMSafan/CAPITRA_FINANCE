using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Fct;

/// <summary>A legal fee as it waits for approval: the case and the fee.</summary>
public sealed record ColLegalFeeRequest(long LoanId, long CaseId, ColLegalFeeAddDto Fee);

/// <summary>
/// Collection actions that post at once and can wait for approval in the Inbox (agreed with Ahmed, 20 Dec 2026, Part 3): paying dues (a due or a
/// finance from payment sources), the bank's returned cheque results and a legal fee. When Collection Settings ask for approval the request is
/// kept as it was entered (COL_PENDING_ACTIONS) and the money it takes from payment sources is held; Approve releases the hold and carries the
/// request out as if it were entered now (it fails, with the reason, when the dues changed meanwhile); Reject releases the hold.
/// </summary>
public sealed class ColPendingActions(ICapitraDbContext db, IClock clock, IServiceProvider services)
{
    public const string PayDue = "COL_PAY_DUE";
    public const string ChequeResults = "COL_CHEQUE_RESULTS";
    public const string LegalFee = "COL_LEGAL_FEE";
    public const string KindDue = "DUE";
    public const string KindFinance = "FINANCE";
    public const string KindCheques = "CHEQUES";
    public const string KindLegalFee = "LEGAL_FEE";
    public const string KindRefund = "REFUND";
    public const string Pending = "PENDING";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    public Task<bool> IsNeededAsync(string typeCode, CancellationToken ct) => Approvals.IsNeededAsync(typeCode, ct);

    // ---------------------------------------------------------------- waiting

    /// <summary>A due paid from payment sources waits for approval: the amounts are held on the sources.</summary>
    public async Task<string> WaitDueAsync(ColPayDueDto dto, CancellationToken ct)
    {
        var parts = Parts(dto.Sources);
        var kind = (dto.Kind ?? "").Trim().ToUpperInvariant();
        var now = await services.GetRequiredService<ColCustomerDuesService>().GetAsync(dto.ClientId, ct, DateOnly.MinValue);
        var due = now.Dues.FirstOrDefault(d => d.Kind == kind && d.Id == dto.Id) ?? throw new BusinessRuleException("The due is no longer open. Refresh the page.");
        var total = parts.Sum(x => x.Amount!.Value);
        if (total > due.OutstandingAmount) throw new BusinessRuleException($"The amounts ({N(total)}) are more than the due ({N(due.OutstandingAmount)}).");
        return await WaitAsync(PayDue, KindDue, dto.ClientId, due.Reference, $"Pay {due.Reference}", total, dto with { Kind = kind }, parts, dto.PickedApprover, ct);
    }

    /// <summary>A finance paid from payment sources (bills, pay and reschedule, or pay off) waits for approval: the amounts are held.</summary>
    public async Task<string> WaitFinanceAsync(LndPayFinanceDto dto, CancellationToken ct)
    {
        var parts = Parts(dto.Sources);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == dto.LoanId, ct) ?? throw new NotFoundException($"Finance {dto.LoanId} was not found.");
        if (loan.ClientId != dto.ClientId) throw new BusinessRuleException("The finance belongs to another customer.");
        var what = (dto.Mode ?? "").Trim().ToUpperInvariant() switch { LndDuesPaymentService.Reschedule => "Pay and reschedule", LndDuesPaymentService.Payoff => "Pay off", _ => "Pay the bills of" };
        return await WaitAsync(PayDue, KindFinance, dto.ClientId, loan.LoanNumber, $"{what} {loan.LoanNumber}", parts.Sum(x => x.Amount!.Value), dto, parts,
            dto.PickedApprover, ct);
    }

    /// <summary>The bank's cheque results wait for approval; a cheque cannot be in two waiting requests.</summary>
    public async Task<string> WaitChequesAsync(IReadOnlyList<FctChequeResultDto>? rows, string? pickedApprover, CancellationToken ct)
    {
        if (rows is null || rows.Count == 0) throw new BusinessRuleException("Select at least one cheque result.");
        var ids = rows.Select(r => r.ChequeId).OfType<long>().ToHashSet();
        foreach (var a in await db.Set<ColPendingAction>().AsNoTracking().Where(x => x.TypeCode == ChequeResults && x.StatusCode == Pending).ToListAsync(ct))
            if ((JsonSerializer.Deserialize<List<FctChequeResultDto>>(a.PayloadJson, Json) ?? []).Any(r => r.ChequeId is long id && ids.Contains(id)))
                throw new BusinessRuleException($"A cheque of this list is already waiting for approval in the Inbox ({a.Reference}).");
        var total = rows.Sum(r => r.ChequeAmount ?? 0);
        var reference = $"{rows.Count} cheque{(rows.Count == 1 ? "" : "s")}";
        return await WaitAsync(ChequeResults, KindCheques, null, reference, $"Cheque results: {reference}", total, rows, [], pickedApprover, ct);
    }

    /// <summary>A refund of the customer's money waits for approval (25 Dec 2026): the amounts are held on the payment sources.</summary>
    public async Task<string> WaitRefundAsync(ColRefundDto dto, decimal total, string title, string? pickedApprover, CancellationToken ct)
    {
        var parts = Parts(dto.Sources);
        return await WaitAsync(ColCustomerRefundService.Approval, KindRefund, dto.ClientId, $"Refund {N(total)}", title, total, dto, parts, pickedApprover, ct);
    }

    /// <summary>A legal fee waits for approval.</summary>
    public async Task<string> WaitLegalFeeAsync(long loanId, long caseId, ColLegalFeeAddDto dto, CancellationToken ct)
    {
        if (dto.Amount is not > 0) throw BusinessValidationException.For("amount", "Enter the fee amount.");
        if (string.IsNullOrWhiteSpace(dto.FeeName)) throw BusinessValidationException.For("feeName", "Enter what the fee is for.");
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (!await db.Set<ColLegalCase>().AnyAsync(x => x.LegalCaseId == caseId && x.LoanId == loanId, ct)) throw new NotFoundException($"Legal case {caseId} was not found.");
        return await WaitAsync(LegalFee, KindLegalFee, loan.ClientId, loan.LoanNumber, $"Legal fee of {loan.LoanNumber}: {dto.FeeName!.Trim()}", dto.Amount,
            new ColLegalFeeRequest(loanId, caseId, dto), [], dto.PickedApprover, ct);
    }

    private static List<ColSourcePartDto> Parts(IReadOnlyList<ColSourcePartDto>? sources)
    {
        var parts = (sources ?? []).Where(x => x.Amount is not null and not 0).ToList();
        if (parts.Count == 0) throw new BusinessRuleException("Enter the amount to use from at least one payment source.");
        if (parts.Any(x => x.Amount < 0)) throw new BusinessRuleException("An amount cannot be negative.");
        if (parts.Select(x => x.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        return parts;
    }

    private async Task<string> WaitAsync(string typeCode, string kind, long? clientId, string reference, string title, decimal? amount, object payload,
        List<ColSourcePartDto> holds, string? pickedApprover, CancellationToken ct)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        foreach (var h in holds)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == h.RepaymentSourceId, ct)
                ?? throw new BusinessRuleException("A payment source was not found. Refresh the page.");
            var txn = await db.Set<ColRepaymentTransaction>().AsNoTracking().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (clientId is long c && txn.ClientId != c) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE") throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} cannot be used.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount;
            if (h.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {N(available)} available.");
            source.HeldAmount += h.Amount!.Value;
        }
        var a = new ColPendingAction
        {
            TypeCode = typeCode, KindCode = kind, ClientId = clientId, Reference = Cut(reference, 100), Title = Cut(title, 300), Amount = amount,
            PayloadJson = JsonSerializer.Serialize(payload, payload.GetType(), Json), HoldsJson = holds.Count == 0 ? null : JsonSerializer.Serialize(holds, Json),
            StatusCode = Pending,
        };
        db.Set<ColPendingAction>().Add(a);
        await db.SaveChangesAsync(ct);
        var client = clientId is long id ? await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == id).Select(x => x.ClientName).FirstOrDefaultAsync(ct) : null;
        await Approvals.RequestAsync(new(typeCode, a.ActionId, a.Reference, a.Title, amount, client, pickedApprover), ct);
        await tx.CommitAsync(ct);
        return holds.Count == 0 ? $"{a.Title}: sent to the Inbox for approval. It posts when it is approved."
            : $"{a.Title}: sent to the Inbox for approval. The money is held on the payment sources until then.";
    }

    // ---------------------------------------------------------------- the approval screen and the decision

    public async Task<WfeApprovalDetailDto> DescribeAsync(long actionId, CancellationToken ct)
    {
        var a = await db.Set<ColPendingAction>().AsNoTracking().FirstOrDefaultAsync(x => x.ActionId == actionId, ct) ?? throw new NotFoundException("The request was not found.");
        var client = a.ClientId is long id ? await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == id).Select(x => x.ClientName).FirstOrDefaultAsync(ct) : null;
        var facts = new List<WfeApprovalFactDto>();
        var changes = new List<string>();
        if (client is not null) facts.Add(new("Customer", client));
        facts.Add(new(a.KindCode == KindCheques ? "Cheques" : a.KindCode == KindLegalFee ? "Finance" : "Due", a.Reference));
        if (a.Amount is decimal amt) facts.Add(new(a.KindCode == KindCheques ? "Cheques amount" : "Amount", N(amt)));
        foreach (var h in Holds(a))
        {
            var number = await (from s in db.Set<ColRepaymentSource>().AsNoTracking()
                                join t in db.Set<ColRepaymentTransaction>() on s.RepaymentTxnId equals t.RepaymentTxnId
                                where s.RepaymentSourceId == h.RepaymentSourceId
                                select t.RepaymentNumber).FirstOrDefaultAsync(ct);
            facts.Add(new("From payment source", $"{number ?? "—"} · {N(h.Amount ?? 0)} (held)"));
        }
        switch (a.KindCode)
        {
            case KindFinance:
                var f = JsonSerializer.Deserialize<LndPayFinanceDto>(a.PayloadJson, Json)!;
                facts.Add(new("How", (f.Mode ?? "").ToUpperInvariant() switch { LndDuesPaymentService.Reschedule => "Pay and reschedule", LndDuesPaymentService.Payoff => "Pay off", _ => "Pay bills" }));
                if (f.NewCount is int n) changes.Add($"New schedule: {n} instalments");
                return new(facts, changes, "Open Pay Customer Dues", "collection-customer-payments", null, $"clientId={a.ClientId}");
            case KindCheques:
                var rows = JsonSerializer.Deserialize<List<FctChequeResultDto>>(a.PayloadJson, Json) ?? [];
                var ids = rows.Select(r => r.ChequeId).OfType<long>().ToList();
                var numbers = await db.Set<ChqCheque>().AsNoTracking().Where(x => ids.Contains(x.ChequeId)).ToDictionaryAsync(x => x.ChequeId, x => x.ChequeNo, ct);
                changes.AddRange(rows.Select(r => $"Cheque {(r.ChequeId is long c && numbers.TryGetValue(c, out var no) ? no : "—")}: "
                    + $"{(r.NewStatusCode ?? "").ToLowerInvariant()}{(r.ChequeAmount is decimal ca ? " · " + N(ca) : "")}{(r.ReasonCode is null ? "" : " · " + r.ReasonCode)}"));
                return new(facts, changes, "Open Cheques Collection", "collection-cheques", null);
            case KindRefund:
                var rf = JsonSerializer.Deserialize<ColRefundDto>(a.PayloadJson, Json)!;
                var opts = await services.GetRequiredService<ColCustomerRefundService>().OptionsAsync(rf.ClientId, ct);
                facts.Add(new("Paid from", opts.PayFrom.FirstOrDefault(x => x.AccountId == rf.PayFromAccountId)?.Label ?? "—"));
                if (ColCustomerRefundService.TypedTo(rf) is string typed)
                {
                    // an individual: the account was typed by the maker, not verified in CRM, so the approver checks it with the customer
                    facts.Add(new("Paid to the customer's account", typed));
                    changes.Add("Check the account with the customer before approving: it was typed with this refund, not verified in Customer 360.");
                }
                else
                {
                    var toAcc = opts.CustomerAccounts.FirstOrDefault(x => x.BankAccountId == rf.CustomerBankAccountId);
                    facts.Add(new("Paid to the customer's account", toAcc is null ? "—" : toAcc.Label + (toAcc.CanPay ? "" : $" ({toAcc.WhyNot})")));
                }
                facts.Add(new("Reason", rf.Reason ?? "—"));
                changes.Add("GL: DR 230104 Customer Unallocated Receipts / CR our bank account");
                return new(facts, changes, "Open Pay Customer Dues", "collection-customer-payments", null, $"clientId={a.ClientId}");
            case KindLegalFee:
                var l = JsonSerializer.Deserialize<ColLegalFeeRequest>(a.PayloadJson, Json)!;
                facts.Add(new("Fee", l.Fee.FeeName ?? "—"));
                facts.Add(new("Paid by", l.Fee.ChargedToCode == "CUSTOMER" ? "The customer" : "Us (our expense)"));
                if (l.Fee.FeeDate is DateOnly d) facts.Add(new("Fee date", d.ToString("d MMM yyyy", CultureInfo.InvariantCulture)));
                return new(facts, changes, "Open the finance's collection page", "collection-case",
                    new Dictionary<string, string> { ["loanId"] = l.LoanId.ToString(CultureInfo.InvariantCulture) }, "tab=legal");
            default:
                return new(facts, changes, "Open Pay Customer Dues", "collection-customer-payments", null, $"clientId={a.ClientId}");
        }
    }

    /// <summary>Approve carries the request out (the hold released first); Reject releases the hold. The caller's transaction holds it.</summary>
    public async Task DecideAsync(long actionId, bool approve, string approver, CancellationToken ct)
    {
        var a = await db.Set<ColPendingAction>().FirstOrDefaultAsync(x => x.ActionId == actionId, ct) ?? throw new NotFoundException("The request was not found.");
        if (a.StatusCode != Pending) throw new BusinessRuleException("The request is already decided.");
        foreach (var h in Holds(a))
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == h.RepaymentSourceId, ct);
            if (source is not null) source.HeldAmount = Math.Max(0, source.HeldAmount - (h.Amount ?? 0));
        }
        await db.SaveChangesAsync(ct);
        string? result = null;
        if (approve)
            result = a.KindCode switch
            {
                KindDue => (await services.GetRequiredService<ColCustomerDuesService>().PayAsync(JsonSerializer.Deserialize<ColPayDueDto>(a.PayloadJson, Json)!, ct)).Message,
                KindFinance => await services.GetRequiredService<LndDuesPaymentService>().PayAsync(JsonSerializer.Deserialize<LndPayFinanceDto>(a.PayloadJson, Json)!, ct),
                KindCheques => (await services.GetRequiredService<FctCollectionRepaymentService>()
                    .ApplyChequeResultsAsync(JsonSerializer.Deserialize<List<FctChequeResultDto>>(a.PayloadJson, Json) ?? [], ct)).Message,
                KindRefund => await services.GetRequiredService<ColCustomerRefundService>().PayAsync(JsonSerializer.Deserialize<ColRefundDto>(a.PayloadJson, Json)!, ct),
                _ => await LegalFeeAsync(a, ct),
            };
        a.StatusCode = approve ? "APPROVED" : "REJECTED";
        a.DecidedBy = approver;
        a.DecidedAt = clock.UtcNow;
        a.ResultText = result is null ? null : Cut(result, 2000);
        await db.SaveChangesAsync(ct);
    }

    private static List<ColSourcePartDto> Holds(ColPendingAction a) =>
        a.HoldsJson is null ? [] : JsonSerializer.Deserialize<List<ColSourcePartDto>>(a.HoldsJson, Json) ?? [];

    private async Task<string> LegalFeeAsync(ColPendingAction a, CancellationToken ct)
    {
        var l = JsonSerializer.Deserialize<ColLegalFeeRequest>(a.PayloadJson, Json)!;
        await services.GetRequiredService<ColLegalService>().AddFeeAsync(l.LoanId, l.CaseId, l.Fee, ct);
        return "Legal fee posted.";
    }
}
