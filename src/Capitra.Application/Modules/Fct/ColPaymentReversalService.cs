using System.Globalization;
using System.Text.Json;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

/// <summary>What reversing a payment would undo, one line each, and why it cannot be reversed when it cannot.</summary>
public sealed record ColReversalPreviewDto(string Kind, string GlTranSetId, string DueReference, decimal Amount, string What, IReadOnlyList<ColReversalStepDto> Steps,
    string? Blocked, bool IsApprovalRequired = true);

/// <summary>One thing a reversal undoes: what (money, GL, schedule, bills, claim) and its detail.</summary>
public sealed record ColReversalStepDto(string Code, string Title, string Detail);

/// <summary>Ask to reverse a payment: its kind (FIN, CF or CHQ), its GL transaction set and the reason.</summary>
public sealed record ColReversalRequestDto(string? Kind, string? GlTranSetId, string? Reason, string? PickedApprover = null);

/// <summary>A message for the screen.</summary>
public sealed record ColMessageDto(string Message);

/// <summary>Approve (notes optional) or reject (reason needed) a reversal.</summary>
public sealed record ColReversalDecisionDto(string? Notes);

/// <summary>
/// Reversing a Pay Customer Dues payment (Ahmed, 15 Dec 2026, Preview 7): of a finance (FIN: bills, Pay &amp; reschedule or Pay off) or of a
/// consumer finance claim (CF), or of a returned cheque charge (CHQ, 15 Dec 2026). One user asks with a reason; another user approves, and only then is it reversed, all in one transaction:
/// the money goes back to the payment sources (and the customer account), the GL entry is reversed, and the finance or the claim is put back
/// as it was. Only the latest payment of a finance or claim can be reversed; a Pay &amp; reschedule or a Pay off only before the next end
/// of day, as end of day works on the new schedule.
/// </summary>
public sealed class ColPaymentReversalService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, BusinessDay businessDay, GlPostingApi gl,
    LndLoanService loans, IServiceProvider services)
{
    /// <summary>The approval type (Collection Settings, Approvals; through the Inbox, Ahmed 20 Dec 2026).</summary>
    public const string ReversalApproval = "COL_PAYMENT_REVERSAL";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public const string Fin = "FIN";
    public const string Cf = "CF";
    public const string Chq = "CHQ";
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Withdrawn = "WITHDRAWN";
    private static readonly string[] PaymentEvents = ["RECEIPT", "RESCHEDULE", "SETTLEMENT", "PREPAYMENT"];

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private sealed record Target(string Kind, LndLoan? Finance, string Gl, DateOnly Date, decimal Amount, string What, LndLoanEvent? Event, LndPaymentUndo? Undo,
        List<LndCfClaimPayment> ClaimPayments)
    {
        /// <summary>The finance of a FIN or CF payment.</summary>
        public LndLoan Loan => Finance ?? throw new InvalidOperationException("A returned cheque charge payment has no finance.");

        /// <summary>A CHQ payment: its charge, the cheque and the parts paid from each payment source.</summary>
        public ChqBankCharge? Charge { get; init; }

        public string? ChequeNo { get; init; }

        public List<ColChqChargePayment> ChargePayments { get; init; } = [];

        public long ClientId => Finance?.ClientId ?? ChargePayments.FirstOrDefault()?.ClientId ?? 0;

        public string DueReference => Finance?.LoanNumber ?? $"Cheque {ChequeNo}";
    }

    // ---------------------------------------------------------------- read

    public async Task<ColReversalPreviewDto> PreviewAsync(string? kind, string? glTranSetId, CancellationToken ct)
    {
        var t = await TargetAsync(kind, glTranSetId, ct);
        return new ColReversalPreviewDto(t.Kind, t.Gl, t.DueReference, t.Amount, t.What, await StepsAsync(t, ct), await BlockedAsync(t, ct),
            await Approvals.IsNeededAsync(ReversalApproval, ct));
    }

    private async Task<Target> TargetAsync(string? kind, string? glTranSetId, CancellationToken ct)
    {
        var k = (kind ?? "").Trim().ToUpperInvariant();
        var g = (glTranSetId ?? "").Trim();
        if (g.Length == 0) throw new BusinessRuleException("Choose the payment to reverse.");
        if (k == Fin)
        {
            var ev = await db.Set<LndLoanEvent>().Where(x => x.GlTranSetId == g && PaymentEvents.Contains(x.EventCode)).OrderBy(x => x.LoanEventId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException($"Payment {g} was not found.");
            var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == ev.LoanId, ct);
            var undo = ev.ReversalData is null ? null : JsonSerializer.Deserialize<LndPaymentUndo>(ev.ReversalData);
            var what = ev.EventCode switch { "RESCHEDULE" => "Pay & reschedule", "SETTLEMENT" => "Pay off", _ => "Pay bills" };
            return new Target(Fin, loan, g, ev.EventDate, ev.EventAmount, what, ev, undo, []);
        }
        if (k == Cf)
        {
            var payments = await db.Set<LndCfClaimPayment>().Where(x => x.GlTranSetId == g).OrderBy(x => x.ClaimPaymentId).ToListAsync(ct);
            if (payments.Count == 0) throw new NotFoundException($"Payment {g} was not found.");
            var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == payments[0].LoanId, ct);
            return new Target(Cf, loan, g, payments[0].PaymentDate, payments.Sum(x => x.PaymentAmount), "Claim", null, null, payments);
        }
        if (k == Chq)
        {
            var parts = await db.Set<ColChqChargePayment>().Where(x => x.GlTranSetId == g).OrderBy(x => x.ChargePaymentId).ToListAsync(ct);
            if (parts.Count == 0) throw new NotFoundException($"Payment {g} was not found.");
            var charge = await db.Set<ChqBankCharge>().FirstAsync(x => x.ChargeId == parts[0].ChargeId, ct);
            var chequeNo = await db.Set<ChqCheque>().Where(x => x.ChequeId == charge.ChequeId).Select(x => x.ChequeNo).FirstAsync(ct);
            return new Target(Chq, null, g, parts[0].PaymentDate, parts.Sum(x => x.PaymentAmount), "Returned cheque charge", null, null, [])
                { Charge = charge, ChequeNo = chequeNo, ChargePayments = parts };
        }
        throw new BusinessRuleException("Only payments of finances, consumer finance claims and returned cheque charges can be reversed here.");
    }

    private async Task<string?> BlockedAsync(Target t, CancellationToken ct)
    {
        var reversed = await ReversedAsync(ct);
        if (reversed.Contains(t.Gl)) return "This payment is already reversed.";
        if (t.Kind == Chq)
        {
            if (t.ChargePayments.All(x => x.IsReversed)) return "This payment is already reversed.";
            var last = await db.Set<ColChqChargePayment>().Where(x => x.ChargeId == t.Charge!.ChargeId && !x.IsReversed).OrderByDescending(x => x.ChargePaymentId)
                .Select(x => x.GlTranSetId).FirstOrDefaultAsync(ct);
            return last != t.Gl ? "A later payment of this charge exists. Reverse that one first." : null;
        }
        if (t.Kind == Cf)
        {
            if (t.ClaimPayments.All(x => x.IsReversed)) return "This payment is already reversed.";
            if (t.Loan.StatusCode is St.Active or St.Closed or St.WrittenOff)
                return $"Finance {t.Loan.LoanNumber} is already booked; its claim payment cannot be reversed.";
            var last = await db.Set<LndCfClaimPayment>().Where(x => x.LoanId == t.Loan.LoanId && !x.IsReversed).OrderByDescending(x => x.ClaimPaymentId)
                .Select(x => x.GlTranSetId).FirstOrDefaultAsync(ct);
            return last != t.Gl ? "A later payment of this claim exists. Reverse that one first." : null;
        }
        // a settlement waived the rest of the finance (Collections, 17 Dec 2026): the payments it counted cannot be undone
        if (await db.Set<ColSettlement>().AnyAsync(x => x.LoanId == t.Loan.LoanId && x.StatusCode == LndSettlementService.Paid && x.ClosedDate >= t.Date, ct))
            return $"Finance {t.Loan.LoanNumber} was closed by a settlement; its payments cannot be reversed.";
        if (t.Undo is null) return "This payment was made before payments could be reversed; it cannot be reversed here.";
        if (t.Loan.StatusCode is not (St.Active or St.Closed)) return $"Finance {t.Loan.LoanNumber} is {t.Loan.StatusCode.ToLowerInvariant()}.";
        var later = await db.Set<LndLoanEvent>().Where(x => x.LoanId == t.Loan.LoanId && x.LoanEventId > t.Event!.LoanEventId && PaymentEvents.Contains(x.EventCode))
            .Select(x => x.GlTranSetId).ToListAsync(ct);
        if (later.Any(x => x is null || !reversed.Contains(x))) return "A later payment of this finance exists. Reverse that one first.";
        if (t.Undo.Mode != LndDuesPaymentService.Bills && t.Loan.LastEodDate is { } eod && eod >= t.Date)
            return $"End of day has run since this {t.What} ({eod:dd MMM yyyy}); it can only be reversed on the day it was made.";
        return null;
    }

    private async Task<HashSet<string>> ReversedAsync(CancellationToken ct) =>
        [.. await db.Set<ColPaymentReversal>().Where(x => x.StatusCode == Approved).Select(x => x.PaymentGlTranSetId).ToListAsync(ct)];

    private async Task<List<ColReversalStepDto>> StepsAsync(Target t, CancellationToken ct)
    {
        var steps = new List<ColReversalStepDto>();
        var txnIds = t.Kind switch
        {
            Cf => t.ClaimPayments.Select(x => x.RepaymentTxnId ?? 0).ToList(),
            Chq => t.ChargePayments.Select(x => x.RepaymentTxnId).ToList(),
            _ => (t.Undo?.Sources ?? []).Select(x => x.RepaymentTxnId).ToList(),
        };
        var numbers = await db.Set<ColRepaymentTransaction>().Where(x => txnIds.Contains(x.RepaymentTxnId)).Select(x => x.RepaymentNumber).ToListAsync(ct);
        steps.Add(new("MONEY", "Money back to the customer's payment sources",
            $"{string.Join(", ", numbers)} · {t.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} available again (230104)"));
        steps.Add(new("GL", "GL entry reversed", $"{t.Gl} → REV- entry on the day"));
        if (t.Kind == Chq)
        {
            steps.Add(new("CHARGE", "Charge put back",
                $"Cheque {t.ChequeNo}: the returned cheque charge is due again by {t.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} (510103 back to the expense)"));
            return steps;
        }
        if (t.Kind == Cf)
        {
            steps.Add(ClaimEnds(t)
                ? new("CLAIM", "Claim cancelled", $"Finance {t.Loan.LoanNumber} is {t.Loan.StatusCode.ToLowerInvariant()}: its claim is cancelled and the charges' GL reversed; the money can then be refunded in Pay Customer Dues")
                : new("CLAIM", "Claim put back", $"Finance {t.Loan.LoanNumber}: the claim owes {t.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} again"));
            return steps;
        }
        if (t.Undo is { Mode: LndDuesPaymentService.Reschedule } u)
            steps.Add(new("SCHEDULE", "Schedule put back",
                $"The new schedule ({u.NewInstallmentIds.Count} instalments) is removed; the instalments rescheduled are active again as they were"));
        if (t.Undo is { Mode: LndDuesPaymentService.Payoff })
            steps.Add(new("FINANCE", "Finance reopened", $"Finance {t.Loan.LoanNumber} is active again, its instalments as they were"));
        if (t.Undo is { } b)
        {
            var ids = b.AllocationIds;
            var parts = await (from a in db.Set<LndAllocation>()
                               join i in db.Set<LndInstallment>() on a.InstallmentId equals i.InstallmentId
                               where ids.Contains(a.AllocationId) && a.AllocatedAmount > 0
                               group a by i.InstallmentNo into g
                               orderby g.Key
                               select new { No = g.Key, Amount = g.Sum(x => x.AllocatedAmount) }).ToListAsync(ct);
            if (parts.Count > 0)
                steps.Add(new("BILLS", "Bills put back", string.Join(" · ", parts.Select(p =>
                    $"instalment {p.No.ToString(CultureInfo.InvariantCulture)}: {p.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} unpaid again"))));
        }
        return steps;
    }

    // ---------------------------------------------------------------- ask, decide

    /// <summary>Asks to reverse a payment: it waits in the Inbox when Collection Settings ask for approval; otherwise it is reversed at once.</summary>
    public async Task<string> RequestAsync(ColReversalRequestDto dto, CancellationToken ct)
    {
        var reason = string.IsNullOrWhiteSpace(dto.Reason) ? throw BusinessValidationException.For("reason", "Give the reason for the reversal.") : dto.Reason.Trim();
        if (reason.Length > 1000) throw BusinessValidationException.For("reason", "The reason is longer than 1000 characters.");
        var t = await TargetAsync(dto.Kind, dto.GlTranSetId, ct);
        if (await BlockedAsync(t, ct) is { } blocked) throw new BusinessRuleException(blocked);
        if (await db.Set<ColPaymentReversal>().AnyAsync(x => x.PaymentGlTranSetId == t.Gl && x.StatusCode == Pending, ct))
            throw new BusinessRuleException("A reversal of this payment is already waiting for approval.");
        var r = new ColPaymentReversal
        {
            KindCode = t.Kind, LoanId = t.Finance?.LoanId, ChargeId = t.Charge?.ChargeId, ClientId = t.ClientId, PaymentGlTranSetId = t.Gl, PaymentDate = t.Date, Amount = t.Amount,
            Reason = reason, StatusCode = Pending,
        };
        await using var tx = await db.BeginTransactionAsync(ct);
        db.Set<ColPaymentReversal>().Add(r);
        await db.SaveChangesAsync(ct);
        string message;
        if (await Approvals.IsNeededAsync(ReversalApproval, ct))
        {
            var client = await db.Set<Capitra.Domain.Modules.Crm.CrmClient>().AsNoTracking().Where(x => x.ClientId == r.ClientId).Select(x => x.ClientName)
                .FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(ReversalApproval, r.ReversalId, t.DueReference, $"Reverse payment {t.Gl} of {t.DueReference}", t.Amount, client,
                dto.PickedApprover), ct);
            message = "Reversal sent to the Inbox for approval.";
        }
        else message = await ApplyAsync(r, null, ct);
        await tx.CommitAsync(ct);
        return message;
    }

    /// <summary>The approver rejects (the Inbox): the payment stays as it is. The caller's transaction holds it.</summary>
    public async Task RejectAsync(long id, string? notes, CancellationToken ct)
    {
        var r = await PendingAsync(id, ct);
        CheckSecondUser(r);
        r.StatusCode = Rejected;
        r.DecidedBy = User;
        r.DecidedAt = clock.UtcNow;
        r.DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The approver approves (the Inbox): the payment is reversed now. The caller's transaction holds it.</summary>
    public async Task ApproveAsync(long id, string? notes, CancellationToken ct)
    {
        var r = await PendingAsync(id, ct);
        CheckSecondUser(r);
        await ApplyAsync(r, notes, ct);
    }

    private async Task<ColPaymentReversal> PendingAsync(long id, CancellationToken ct)
    {
        var r = await db.Set<ColPaymentReversal>().FirstOrDefaultAsync(x => x.ReversalId == id, ct) ?? throw new NotFoundException($"Reversal {id} was not found.");
        return r.StatusCode == Pending ? r : throw new BusinessRuleException("This reversal is no longer waiting for approval.");
    }

    private void CheckSecondUser(ColPaymentReversal r)
    {
        // a recall by the user who asked (21 Dec 2026) is no decision of a second user
        if (services.GetRequiredService<Capitra.Application.Modules.Wfe.WfeRecall>().Active) return;
        if (string.Equals(r.CreatedBy, User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Another user must approve the reversal: you asked for it.");
    }

    /// <summary>Reverses the payment now: GL, sources and the finance or claim. The caller's transaction holds it.</summary>
    private async Task<string> ApplyAsync(ColPaymentReversal r, string? notes, CancellationToken ct)
    {
        var t = await TargetAsync(r.KindCode, r.PaymentGlTranSetId, ct);
        if (await BlockedAsync(t, ct) is { } blocked) throw new BusinessRuleException(blocked);
        var today = await businessDay.PostingDateAsync(ct);
        var reason = $"Reversal of payment {t.Gl} ({t.DueReference}): {r.Reason}";
        var journals = await ReverseGlAsync(t.Gl, today, reason, ct);

        if (t.Kind == Chq) await UndoChargeAsync(t, today, ct);
        else if (t.Kind == Cf) await UndoClaimAsync(t, today, ct);
        else await UndoFinanceAsync(t, today, ct);

        if (t.Kind != Chq)
        {
            db.Set<LndLoanEvent>().Add(new LndLoanEvent
            {
                LoanId = t.Loan.LoanId, EventCode = t.Kind == Cf ? "CF_CLAIM_PAYMENT_REVERSED" : "PAYMENT_REVERSED", EventDate = today, EventAmount = t.Amount,
                GlTranSetId = t.Gl, SourceDocumentType = "COL_PAYMENT_REVERSAL", SourceDocumentId = r.ReversalId,
                Notes = Cut($"{t.What} {t.Amount:#,0.00} of {t.Date:dd MMM yyyy} reversed ({(string.Equals(r.CreatedBy, User, StringComparison.OrdinalIgnoreCase) ? $"by {User}" : $"asked by {r.CreatedBy}, approved by {User}")}): {r.Reason}", 1000),
            });
        }
        r.StatusCode = Approved;
        r.DecidedBy = User;
        r.DecidedAt = clock.UtcNow;
        r.DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        r.ResultNote = Cut($"GL {string.Join(", ", journals)}; {t.Amount:#,0.00} back to the payment sources.", 2000);
        await db.SaveChangesAsync(ct);
        return $"Payment {t.Gl} reversed: {t.Amount:#,0.00} is back on the customer's payment sources.";
    }

    private async Task ReleaseAsync(long sourceId, long txnId, decimal amount, long clientId, DateOnly day, string sourceCode, string text, string glId, CancellationToken ct)
    {
        var source = await db.Set<ColRepaymentSource>().FirstAsync(x => x.RepaymentSourceId == sourceId, ct);
        var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == txnId, ct);
        source.AllocatedAmount -= amount;
        txn.AllocatedAmount -= amount;
        txn.StatusCode = txn.AllocatedAmount <= 0 ? "UNALLOCATED" : "PARTIALLY_ALLOCATED";
        await ColCustomerAccountBook.MoveAsync(db, clientId, day, amount, sourceCode, txnId, txn.RepaymentNumber, text, glId, ct);
    }

    private async Task UndoChargeAsync(Target t, DateOnly today, CancellationToken ct)
    {
        foreach (var p in t.ChargePayments.Where(x => !x.IsReversed))
        {
            await ReleaseAsync(p.RepaymentSourceId, p.RepaymentTxnId, p.PaymentAmount, p.ClientId, today, ColCustomerAccountBook.PaymentReversed,
                $"Returned cheque charge payment reversed · cheque {t.ChequeNo}", t.Gl, ct);
            p.IsReversed = true;
        }
        var charge = t.Charge!;
        charge.RecoveryAmount = Math.Max(0, (charge.RecoveryAmount ?? 0) - t.Amount);
        charge.RecoveryAt = null;
    }

    private async Task UndoClaimAsync(Target t, DateOnly today, CancellationToken ct)
    {
        foreach (var p in t.ClaimPayments.Where(x => !x.IsReversed))
        {
            if (p.RepaymentSourceId is { } s && p.RepaymentTxnId is { } x)
                await ReleaseAsync(s, x, p.PaymentAmount, t.Loan.ClientId, today, ColCustomerAccountBook.PaymentReversed, $"Claim payment reversed · {t.Loan.LoanNumber}", t.Gl, ct);
            p.IsReversed = true;
        }
        var loan = t.Loan;
        loan.ClaimPaidAmount = Math.Max(0, (loan.ClaimPaidAmount ?? 0) - t.Amount);
        loan.ClaimStatusCode = loan.ClaimPaidAmount > 0 ? LndCfFinanceRules.Claim.PartiallyPaid : LndCfFinanceRules.Claim.Open;
        loan.ClaimPaidAt = null;
        loan.ClaimPaidBy = null;
        // a rejected or cancelled finance (25 Dec 2026): nothing is left paid, so its claim is cancelled too (the charges' GL reversed); the customer's
        // money is back on the payment sources, to be refunded in Pay Customer Dues › Refund to the customer
        if (loan.StatusCode is St.Rejected or St.Cancelled && loan.ClaimPaidAmount == 0)
            await services.GetRequiredService<LndCfClaimService>().CancelAsync(loan, ct);
    }

    /// <summary>The claim of a rejected or cancelled finance ends with this reversal: nothing is left paid on it.</summary>
    private static bool ClaimEnds(Target t) =>
        t.Loan.StatusCode is St.Rejected or St.Cancelled && (t.Loan.ClaimPaidAmount ?? 0) - t.ClaimPayments.Where(x => !x.IsReversed).Sum(x => x.PaymentAmount) <= 0;

    private async Task UndoFinanceAsync(Target t, DateOnly today, CancellationToken ct)
    {
        var u = t.Undo!;
        var loan = t.Loan;
        foreach (var s in u.Sources)
            await ReleaseAsync(s.RepaymentSourceId, s.RepaymentTxnId, s.Amount, loan.ClientId, today, ColCustomerAccountBook.PaymentReversed,
                $"Finance payment reversed · {loan.LoanNumber}", t.Gl, ct);
        var allocations = await db.Set<LndAllocation>().Where(x => u.AllocationIds.Contains(x.AllocationId)).ToListAsync(ct);
        foreach (var a in allocations) a.StatusCode = "REVERSED";
        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);

        if (u.Mode == LndDuesPaymentService.Bills)
        {
            // bills: what the payment paid comes off the instalments (end of day may have changed them since)
            foreach (var a in allocations)
                if (schedule.FirstOrDefault(x => x.InstallmentId == a.InstallmentId) is { } i) LndReplay.Pay(i, a.PartCode, -a.AllocatedAmount);
            foreach (var i in schedule) LndReplay.SetStatus(i, null);
        }
        else
        {
            // Pay & reschedule or Pay off, on its day: the instalments as they were; the new schedule removed
            db.Set<LndInstallment>().RemoveRange(schedule.Where(x => u.NewInstallmentIds.Contains(x.InstallmentId)));
            foreach (var b in u.Before)
                if (schedule.FirstOrDefault(x => x.InstallmentId == b.InstallmentId) is { } i)
                {
                    i.PrincipalDueAmount = b.PrincipalDue; i.PrincipalPaidAmount = b.PrincipalPaid;
                    i.InterestDueAmount = b.InterestDue; i.InterestPaidAmount = b.InterestPaid;
                    i.ChargesDueAmount = b.ChargesDue; i.ChargesPaidAmount = b.ChargesPaid;
                    i.InsuranceDueAmount = b.InsuranceDue; i.InsurancePaidAmount = b.InsurancePaid;
                    i.LateFeeDueAmount = b.LateFeeDue; i.LateFeePaidAmount = b.LateFeePaid;
                    i.StatusCode = b.StatusCode; i.PaidDate = b.PaidDate;
                }
            var f = u.Loan;
            loan.RescheduledOn = f.RescheduledOn;
            loan.InstallmentCount = f.InstallmentCount;
            loan.MaturityDate = f.MaturityDate;
            loan.InstallmentAmount = f.InstallmentAmount;
            loan.TotalInterestAmount = f.TotalInterestAmount;
            loan.RepaymentFrequencyCode = f.RepaymentFrequencyCode;
            loan.InterestMethodCode = f.InterestMethodCode;
            loan.HolidayRuleCode = f.HolidayRuleCode;
        }
        await db.SaveChangesAsync(ct);
        if (loan.StatusCode == St.Closed)
            await loans.ChangeStatusAsync(loan.LoanId, St.Active, Cut($"Payment {t.Gl} reversed: the finance is due again.", 500), null, ct);
    }

    /// <summary>Reverses each journal of the GL transaction set: posted ones get a REV- journal on the day, the others are cancelled.</summary>
    private async Task<List<string>> ReverseGlAsync(string tranSetId, DateOnly day, string reason, CancellationToken ct)
    {
        var done = new List<string>();
        var journals = await db.Set<GlJournalHeader>().AsNoTracking()
            .Where(h => h.ReferenceNo == tranSetId && !h.IsReversal && h.JournalStatus != "CANCELLED").OrderBy(h => h.JournalHeaderId).ToListAsync(ct);
        try
        {
            foreach (var h in journals)
            {
                if (h.PostingStatus == "POSTED")
                {
                    await gl.ReverseJournalAsync(h.JournalHeaderId, day, Cut(reason, 4000), ct);
                    done.Add("REV-" + h.JournalNo);
                }
                else
                {
                    await gl.CancelJournalAsync(h.JournalHeaderId, Cut(reason, 4000), ct);
                    done.Add(h.JournalNo + " cancelled");
                }
            }
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL reversal failed, nothing was reversed: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        return done;
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];
}
