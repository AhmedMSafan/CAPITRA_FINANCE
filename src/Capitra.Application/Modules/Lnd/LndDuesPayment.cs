using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

/// <summary>One bill in a Pay bills plan: what this payment gives it and whether it is then paid in full.</summary>
public sealed record LndPlanBillDto(int InstallmentNo, int Count, DateOnly DueDate, decimal Interest, decimal Principal, decimal Other, decimal Total, bool Full);

/// <summary>
/// How a payment of this amount would pay a finance (13 Dec 2026, pay-preview): BILLS pays bills in date order at their exact amounts
/// (the last one may be part paid, in the payment order); PRINCIPAL pays the overdue bills, then interest to date, the prepayment fee, and
/// the rest reduces the principal, which is rescheduled (lower instalment or shorter term). Used is what the payment takes.
/// </summary>
public sealed record LndFinancePlanDto(
    string Mode, decimal Amount, decimal Used, IReadOnlyList<LndPlanBillDto> Bills, decimal OverdueAmount, decimal InterestToDate, decimal FeePct,
    decimal FeeAmount, decimal PrincipalReduced, decimal PrincipalAfter, string RecalcCode, int NewCount, decimal? NewInstalment, DateOnly? NewFirstDue,
    string? Problem);

/// <summary>Plan request: the finance, the mode, the reschedule shape (PRINCIPAL) and the amount.</summary>
public sealed record LndFinancePlanRequest(long LoanId, string? Mode, string? RecalcCode, string? InterestOption, decimal Amount);

/// <summary>Pay a finance from the customer's payment sources (Collection › Pay Customer Dues), an amount from each.</summary>
public sealed record LndPayFinanceDto(long ClientId, long LoanId, string? Mode, string? RecalcCode, string? InterestOption, IReadOnlyList<ColSourcePartDto>? Sources);

/// <summary>
/// Paying instalments from the customer's payment sources (agreed with Ahmed, 13 Dec 2026). Money already received sits in 230104
/// Customer Unallocated Receipts; a payment posts the finance's rule LND_RECEIPT once, its bank line taking 230104, and the customer
/// account goes down. Interest on a principal prepayment: interest to date first (option 4); the other options come later.
/// </summary>
public sealed class LndDuesPaymentService(ICapitraDbContext db, BusinessDay businessDay, AdmProductEventRuleService rules, ProductActionPosting posting,
    LndLoanService loans)
{
    public const string Bills = "BILLS";
    public const string Principal = "PRINCIPAL";
    public const string InterestFirst = "INTEREST_FIRST";

    public async Task<LndFinancePlanDto> PlanAsync(LndFinancePlanRequest r, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == r.LoanId, ct)
            ?? throw new NotFoundException($"Finance {r.LoanId} was not found.");
        var schedule = (await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == r.LoanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct))
            .Select(Copy).ToList();
        return Plan(loan, schedule, Mode(r.Mode), Recalc(r.RecalcCode, loan), r.Amount, await businessDay.TodayAsync(ct)).Dto;
    }

    private static string Mode(string? mode) => string.Equals((mode ?? "").Trim(), Principal, StringComparison.OrdinalIgnoreCase) ? Principal : Bills;

    private static string Recalc(string? code, LndLoan loan)
    {
        var c = (code ?? "").Trim();
        return string.Equals(c, "REDUCE_TERM", StringComparison.OrdinalIgnoreCase) ? "REDUCE_TERM"
            : string.Equals(c, "REDUCE_INSTALMENT", StringComparison.OrdinalIgnoreCase) ? "REDUCE_INSTALMENT" : loan.PrepaymentRecalcCode;
    }

    /// <summary>The plan, worked out on the schedule given (changed in place): the lines paid and the prepayment quote, if any.</summary>
    private static (LndFinancePlanDto Dto, List<LndAllocationLine> Lines, LndPrepayment.Quote? Quote) Plan(
        LndLoan loan, List<LndInstallment> schedule, string mode, string recalc, decimal amount, DateOnly today)
    {
        var order = LndProductTerms.Parts(loan.PaymentOrder);
        var count = schedule.Count;
        LndFinancePlanDto Fail(string p) => new(mode, amount, 0, [], 0, 0, loan.PrepaymentFeePct, 0, 0, 0, recalc, 0, null, null, p);
        if (loan.StatusCode != St.Active) return (Fail("Only an active finance can be paid here."), [], null);
        if (amount <= 0) return (Fail("Enter the amounts to use."), [], null);
        var owed = schedule.Where(i => i.StatusCode != "PAID")
            .Select(i => new LndInstallmentOwed(i.InstallmentId, i.InstallmentNo, i.DueDate, LndReceiptService.Owed(i))).ToList();

        if (mode == Bills)
        {
            var (lines, left) = LndAllocator.Allocate(owed, order, amount, DateOnly.MaxValue);
            Apply(schedule, lines, today);
            var bills = lines.GroupBy(l => l.InstallmentId).Select(g =>
            {
                var i = schedule.First(x => x.InstallmentId == g.Key);
                return new LndPlanBillDto(i.InstallmentNo, count, i.DueDate, g.Where(x => x.PartCode == "INTEREST").Sum(x => x.Amount),
                    g.Where(x => x.PartCode == "PRINCIPAL").Sum(x => x.Amount), g.Where(x => x.PartCode is not ("INTEREST" or "PRINCIPAL")).Sum(x => x.Amount),
                    g.Sum(x => x.Amount), i.StatusCode == "PAID");
            }).OrderBy(b => b.InstallmentNo).ToList();
            var dto = new LndFinancePlanDto(mode, amount, amount - left, bills, 0, 0, loan.PrepaymentFeePct, 0, 0,
                schedule.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount), recalc, 0, null, null,
                left > 0 ? $"The finance owes {amount - left:#,0.00} in all; use no more than that." : null);
            return (dto, [.. lines], null);
        }

        // PRINCIPAL: the overdue bills (and today's) first, then interest to date, the fee and the principal
        if (!loan.IsPrepaymentAllowed) return (Fail("The finance's product does not allow paying principal early."), [], null);
        var (dueLines, rest) = LndAllocator.Allocate(owed, order, amount, today);
        Apply(schedule, dueLines, today);
        var overdue = amount - rest;
        if (schedule.Any(i => i.DueDate <= today && LndReceiptService.Owed(i).Values.Sum() > 0))
            return (Fail($"The amount does not cover the bills due ({overdue:#,0.00} used of more). Pay the bills first."), [], null);
        var keep = loan.PrepaymentRecalcCode;
        loan.PrepaymentRecalcCode = recalc;
        try
        {
            var probe = LndPrepayment.Make(loan, schedule, LndPrepayment.Prepay, 0.01m, today);
            if (probe.Problem is not null) return (Fail(probe.Problem), [], null);
            var pct = loan.PrepaymentFeePct / 100m;
            var p = Math.Floor((rest - probe.InterestToDate) / (1 + pct) * 100m) / 100m;
            if (p <= 0) return (Fail($"After the bills due and the interest to date ({probe.InterestToDate:#,0.00}) nothing is left for the principal."), [], null);
            if (p >= probe.PrincipalNotDue)
                return (Fail($"That pays all the principal left ({probe.PrincipalNotDue:#,0.00}). Use less, or settle the finance."), [], null);
            var q = LndPrepayment.Make(loan, schedule, LndPrepayment.Prepay, p, today);
            while (q.Problem is null && q.TotalAmount > rest && p > 0.01m) q = LndPrepayment.Make(loan, schedule, LndPrepayment.Prepay, p -= 0.01m, today);
            if (q.Problem is not null) return (Fail(q.Problem), [], null);
            var lines = dueLines.Concat(LndReceiptService.Prepay(schedule, q, today)).ToList();
            var after = q.PrincipalNotDue - q.PrincipalAmount;
            var dto = new LndFinancePlanDto(mode, amount, overdue + q.TotalAmount, [], overdue, q.InterestToDate, loan.PrepaymentFeePct, q.FeeAmount,
                q.PrincipalAmount, after, recalc, q.NewSchedule.Count, q.NewSchedule.Count > 1 ? q.NewSchedule[1].Total : q.NewSchedule.Count == 1 ? q.NewSchedule[0].Total : null,
                q.NewSchedule.Count > 0 ? q.NewSchedule[0].DueDate : null, null);
            return (dto, lines, q);
        }
        finally
        {
            loan.PrepaymentRecalcCode = keep;
        }
    }

    private static void Apply(List<LndInstallment> schedule, IEnumerable<LndAllocationLine> lines, DateOnly today)
    {
        var byId = schedule.ToDictionary(x => x.InstallmentId);
        foreach (var l in lines) LndReplay.Pay(byId[l.InstallmentId], l.PartCode, l.Amount);
        foreach (var id in lines.Select(l => l.InstallmentId).Distinct()) LndReplay.SetStatus(byId[id], today);
    }

    private static LndInstallment Copy(LndInstallment i) => new()
    {
        InstallmentId = i.InstallmentId, LoanId = i.LoanId, InstallmentNo = i.InstallmentNo, DueDate = i.DueDate, InterestDate = i.InterestDate,
        OpeningPrincipalAmount = i.OpeningPrincipalAmount, PrincipalDueAmount = i.PrincipalDueAmount, InterestDueAmount = i.InterestDueAmount,
        ChargesDueAmount = i.ChargesDueAmount, InsuranceDueAmount = i.InsuranceDueAmount, LateFeeDueAmount = i.LateFeeDueAmount,
        PrincipalPaidAmount = i.PrincipalPaidAmount, InterestPaidAmount = i.InterestPaidAmount, ChargesPaidAmount = i.ChargesPaidAmount,
        InsurancePaidAmount = i.InsurancePaidAmount, LateFeePaidAmount = i.LateFeePaidAmount, InterestAccruedAmount = i.InterestAccruedAmount,
        LateFeeDays = i.LateFeeDays, ClosingPrincipalAmount = i.ClosingPrincipalAmount, StatusCode = i.StatusCode, PaidDate = i.PaidDate,
    };

    /// <summary>Pays the finance from the payment sources: one GL entry, the allocations, the schedule (rebuilt in PRINCIPAL), the customer account.</summary>
    public async Task<string> PayAsync(LndPayFinanceDto dto, CancellationToken ct)
    {
        var parts = (dto.Sources ?? []).Where(x => x.Amount is > 0).ToList();
        if (parts.Count == 0) throw new BusinessRuleException("Enter the amount to use from at least one payment source.");
        if (parts.Select(x => x.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        if (!string.Equals((dto.InterestOption ?? InterestFirst).Trim(), InterestFirst, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Only \"Pay interest first\" is available for now.");
        await using var tx = await db.BeginTransactionAsync(ct);
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == dto.LoanId, ct) ?? throw new NotFoundException($"Finance {dto.LoanId} was not found.");
        if (loan.ClientId != dto.ClientId) throw new BusinessRuleException("The finance belongs to another customer.");
        var today = await businessDay.PostingDateAsync(ct);

        // the sources, checked: the customer's, active, within what is left on each
        var picked = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var part in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == part.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {part.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != loan.ClientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED")
                throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount;
            if (part.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {available:#,0.00} available.");
            picked.Add((source, txn, part.Amount!.Value));
        }
        var amount = picked.Sum(x => x.Amount);

        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).OrderBy(x => x.InstallmentNo).ToListAsync(ct);
        var mode = Mode(dto.Mode);
        var (plan, lines, quote) = Plan(loan, schedule, mode, Recalc(dto.RecalcCode, loan), amount, today);
        if (plan.Problem is not null) throw new BusinessRuleException(plan.Problem);
        if (amount - plan.Used > 0.01m) throw new BusinessRuleException($"This pays {plan.Used:#,0.00}; use exactly that from the payment sources.");
        var used = plan.Used;

        if (mode == Principal && quote is not null)
        {
            // the instalments left after the rebuild
            foreach (var extra in schedule.Where(i => i.DueDate > today).Skip(quote.NewSchedule.Count).ToList())
            {
                db.Set<LndInstallment>().Remove(extra);
                schedule.Remove(extra);
            }
            loan.InstallmentCount = schedule.Count;
            loan.MaturityDate = schedule[^1].DueDate;
            if (plan.RecalcCode == "REDUCE_INSTALMENT" && plan.NewInstalment is { } ni) loan.InstallmentAmount = ni;
            loan.TotalInterestAmount = schedule.Sum(i => i.InterestDueAmount);
        }

        // the allocations, each line split over the sources in the order entered; the sources and their receipts
        var queue = new Queue<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Left)>(picked.Select(x => (x.Source, x.Txn, x.Amount)));
        var current = queue.Dequeue();
        var perTxn = new Dictionary<long, decimal>();
        foreach (var l in lines)
        {
            var rest = l.Amount;
            while (rest > 0)
            {
                if (current.Left <= 0) current = queue.Dequeue();
                var take = Math.Min(rest, current.Left);
                db.Set<LndAllocation>().Add(new LndAllocation
                {
                    RepaymentTxnId = current.Txn.RepaymentTxnId, LoanId = loan.LoanId, InstallmentId = l.InstallmentId, PartCode = l.PartCode, AllocatedAmount = take,
                    ValueDate = today,
                });
                current.Source.AllocatedAmount += take;
                current.Txn.AllocatedAmount += take;
                perTxn[current.Txn.RepaymentTxnId] = perTxn.GetValueOrDefault(current.Txn.RepaymentTxnId) + take;
                current = (current.Source, current.Txn, current.Left - take);
                rest -= take;
            }
        }
        // the fee is taken from the sources too
        var fee = plan.FeeAmount;
        while (fee > 0)
        {
            if (current.Left <= 0) current = queue.Dequeue();
            var take = Math.Min(fee, current.Left);
            current.Source.AllocatedAmount += take;
            current.Txn.AllocatedAmount += take;
            perTxn[current.Txn.RepaymentTxnId] = perTxn.GetValueOrDefault(current.Txn.RepaymentTxnId) + take;
            current = (current.Source, current.Txn, current.Left - take);
            fee -= take;
        }

        // GL: LND_RECEIPT once, its bank line taking 230104 Customer Unallocated Receipts
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        var rule = await rules.PlanByCodeAsync(product.ProductCode, LndReceiptService.RuleCode, today, ct)
            ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndReceiptService.RuleCode}.");
        var paid = LndReceiptService.Parts.ToDictionary(p => p, p => lines.Where(l => l.PartCode == p).Sum(l => l.Amount));
        var glLines = LndReceiptService.Lines(rule, paid, [(ColCustomerAccountBook.ReceiptsGlAccount, used)], 0, 0, null, plan.FeeAmount);
        var refs = string.Join(", ", picked.Select(x => x.Txn.RepaymentNumber).Distinct());
        var what = mode == Principal ? "principal paid early" : "bills paid";
        var doc = new ProductActionDocument("LND_RECEIPT", loan.LoanId.ToString(CultureInfo.InvariantCulture), loan.LoanNumber, today, loan.CurrencyCode,
            $"Finance {loan.LoanNumber}: {what} {used:#,0.00} from {refs}");
        string gl;
        try
        {
            gl = await posting.PostLinesAsync(rule, glLines, string.IsNullOrWhiteSpace(product.GlTranSetCode) ? "LND" : product.GlTranSetCode.Trim().ToUpperInvariant(),
                "Finance payment", "3100", product.BusinessLineCode, doc, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        foreach (var (_, txn, _) in picked.DistinctBy(x => x.Txn.RepaymentTxnId))
            await ColCustomerAccountBook.MoveAsync(db, loan.ClientId, today, -perTxn.GetValueOrDefault(txn.RepaymentTxnId), ColCustomerAccountBook.FinancePayment,
                txn.RepaymentTxnId, txn.RepaymentNumber, $"Finance paid · {loan.LoanNumber}", gl, ct);
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = mode == Principal ? "PREPAYMENT" : "RECEIPT", EventDate = today, EventAmount = used, GlTranSetId = gl,
            SourceDocumentType = "COL_REPAYMENT", SourceDocumentId = picked[0].Txn.RepaymentTxnId,
            Notes = mode == Principal
                ? $"From {refs}: bills due {plan.OverdueAmount:#,0.00}, interest to date {plan.InterestToDate:#,0.00}, fee {plan.FeeAmount:#,0.00}, principal {plan.PrincipalReduced:#,0.00} paid early. "
                    + $"{(plan.RecalcCode == "REDUCE_TERM" ? "Shorter term" : "Lower instalment")}: {plan.NewCount} instalments left."
                : $"From {refs}: {plan.Bills.Count} bill(s) paid, " + string.Join(", ", plan.Bills.Select(b => $"{b.InstallmentNo} {b.Total:#,0.00}{(b.Full ? "" : " (part)")}")) + ".",
        });
        await db.SaveChangesAsync(ct);
        foreach (var txn in picked.Select(x => x.Txn).Distinct())
        {
            var held = await db.Set<ColRepaymentSource>().Where(x => x.RepaymentTxnId == txn.RepaymentTxnId && x.StatusCode == "ACTIVE")
                .SumAsync(x => (decimal?)x.SourceAmount, ct) ?? 0;
            txn.StatusCode = txn.AllocatedAmount <= 0 ? "UNALLOCATED" : txn.AllocatedAmount >= held ? "ALLOCATED" : "PARTIALLY_ALLOCATED";
        }
        await db.SaveChangesAsync(ct);
        if (schedule.All(x => x.StatusCode == "PAID"))
            await loans.ChangeStatusAsync(loan.LoanId, St.Closed, $"Fully repaid from {refs}.", null, ct);
        await tx.CommitAsync(ct);
        return mode == Principal
            ? $"Finance {loan.LoanNumber}: {plan.PrincipalReduced:#,0.00} principal paid early ({gl}); {plan.NewCount} instalments left."
            : $"Finance {loan.LoanNumber}: {used:#,0.00} paid on {plan.Bills.Count} bill(s) ({gl}).";
    }
}
