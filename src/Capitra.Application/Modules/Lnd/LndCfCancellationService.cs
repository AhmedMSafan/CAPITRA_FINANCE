using System.Globalization;
using System.Security.Cryptography;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

/// <summary>What cancelling the finance today gives: back to the customer, kept, owed by the supplier, and reversed.</summary>
public sealed record LndCfCancelFiguresDto(decimal InsuranceBack, decimal DownPaymentBack, decimal FeesKept, bool IsSupplierPaid, decimal SupplierOwes,
    decimal CommissionClawedBack, decimal InterestReversed, decimal ProvisionReleased, int PapersToHandBack);

public sealed record LndCfCancellationDto(long CancellationId, string StatusCode, string ReasonCode, DateOnly ReturnDate, string? Notes, string RequestedBy,
    DateTime RequestedAt, string? DecidedBy, DateTime? DecidedAt, string? DecisionNotes, DateOnly? CancelledDate, decimal SupplierRefundAmount,
    decimal SupplierRefundPaidAmount, string? GlTranSetIds, string? FileName, string? MimeType, string? Waiting, LndCfCancelDoneDto? Done = null,
    decimal RefundedAmount = 0, string? RefundTo = null, string? RefundGlTranSetId = null);

/// <summary>A payment source the customer's money went back to: how much, the balance after, and what was refunded from it since.</summary>
public sealed record LndCfBackSourceDto(string SourceNumber, DateOnly Date, decimal Amount, decimal BalanceAfter, decimal RefundedAmount);

/// <summary>A part of the supplier's refund, paid from one of its payment sources.</summary>
public sealed record LndCfSupplierRefundPartDto(DateOnly Date, string SourceNumber, decimal Amount, string? GlTranSetId);

/// <summary>What an approved cancellation did (28 Dec 2026): the claim given back, the sources credited, each reversal with its GL, the supplier's side.</summary>
public sealed record LndCfCancelDoneDto(decimal InsuranceBack, decimal DownPaymentBack, decimal FeesKept, string? ClaimGlTranSetId, string? ClaimNote,
    IReadOnlyList<LndCfBackSourceDto> Sources, string? BookingGlTranSetId, decimal InterestReversed, decimal LateFeeReversed, string? AccrualGlTranSetId,
    decimal ProvisionReleased, string? ProvisionGlTranSetId, bool IsSupplierPaid, decimal CommissionClawedBack, string? CommissionGlTranSetId,
    IReadOnlyList<LndCfSupplierRefundPartDto> SupplierPayments);

/// <summary>The finance page's Cancel finance: whether it can be asked now (or why not), what it would do, and the requests.</summary>
public sealed record LndCfCancelPageDto(bool CanRequest, string? Blocked, LndCfCancelFiguresDto? Figures, IReadOnlyList<LndCfCancellationDto> Requests,
    ColRefundOptionsDto? Refund = null);

/// <summary>A cancellation asked: why, when the goods went back, and how the customer is paid back (our account, theirs) when anything goes back.</summary>
public sealed record LndCfCancelRequestDto(string? ReasonCode, DateOnly ReturnDate, string? Notes, long? PayFromAccountId = null, long? CustomerBankAccountId = null,
    string? ToBankName = null, string? ToAccountNo = null);

/// <summary>
/// Cancel a consumer finance after delivery (Ahmed, 28 Dec 2026; RFP 4.F.8 cooling-off, 4.G.7 merchant return after payout): the customer gave the
/// goods back. Asked on the finance page (LND.LOAN.EDIT) with the supplier's return note, approved in the Inbox (LND_CF_CANCELLATION, never by
/// the maker). On approval, in one transaction: the delivery booking reversed (CF_DELIVERY, debit and credit swapped); when the supplier was
/// paid, its commission clawed back (CF_SUPPLIER_PAYMENT's payable and commission lines swapped), so it owes the net it was paid; interest and
/// late fees accrued reversed (LND_EOD); the provision released; the claim's insurance and down payment back with the customer, fees kept;
/// the workflow ended; the schedule and finance CANCELLED; papers can be handed back. Refused when an instalment was paid (reverse it first)
/// or the finance is in non-accrual. The supplier's refund is a due of the supplier in Pay Customer Dues (Kind RET).
/// </summary>
public sealed class LndCfCancellationService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, IServiceProvider services, BusinessDay businessDay,
    LndCfChargesPlanner planner, ProductActionPosting posting, AdmProductEventRuleService rules)
{
    public const string Approval = "LND_CF_CANCELLATION";
    public const long MaxFileBytes = 20 * 1024 * 1024;
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public static readonly string[] Reasons = ["COOLING_OFF", "FAULTY", "NOT_DELIVERED"];

    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "image/tiff",
        "application/msword", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text/plain",
    };

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    public async Task<LndCfCancelPageDto> GetAsync(long loanId, bool canRequest, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var rows = await db.Set<LndCfCancellation>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.CancellationId).ToListAsync(ct);
        var inbox = await Approvals.OpenOfTypeAsync(Approval, ct);
        var blocked = await BlockedAsync(loan, ct) ?? (rows.Any(x => x.StatusCode == Pending) ? "A cancellation is waiting for approval." : null);
        var figures = loan.StatusCode == St.Active && loan.DeliveryGlTranSetId is not null ? await FiguresAsync(loan, ct) : null;
        var done = rows.FirstOrDefault(x => x.StatusCode == Approved) is { } a ? await DoneAsync(loan, a, ct) : null;
        var refund = figures is not null && figures.InsuranceBack + figures.DownPaymentBack > 0
            ? await services.GetRequiredService<ColCustomerRefundService>().OptionsAsync(loan.ClientId, ct) : null;
        return new(canRequest && blocked is null, blocked, figures, [.. rows.Select(r => Dto(r, r.StatusCode != Pending ? null
            : inbox.TryGetValue(r.CancellationId, out var with) ? $"In the Inbox · with {with}" : "Waiting for approval") with { Done = r.StatusCode == Approved ? done : null })],
            refund);
    }

    /// <summary>What the approved cancellation did: from what it kept, the claim's give-back event and its customer account movements, and the supplier's payments.</summary>
    private async Task<LndCfCancelDoneDto> DoneAsync(LndLoan loan, LndCfCancellation c, CancellationToken ct)
    {
        var claim = await db.Set<LndLoanEvent>().AsNoTracking()
            .Where(x => x.LoanId == loan.LoanId && (x.EventCode == "CF_CLAIM_GIVEN_BACK" || x.EventCode == "CF_CLAIM_CANCELLED"))
            .OrderByDescending(x => x.LoanEventId).Select(x => new { x.GlTranSetId, x.Notes }).FirstOrDefaultAsync(ct);
        var sources = new List<LndCfBackSourceDto>();
        if (claim?.GlTranSetId is { } gl)
        {
            var moves = await (from m in db.Set<ColCustomerAccountMovement>().AsNoTracking()
                               join t in db.Set<ColRepaymentTransaction>().AsNoTracking() on m.RepaymentTxnId equals t.RepaymentTxnId into ts
                               from t in ts.DefaultIfEmpty()
                               where m.SourceCode == ColCustomerAccountBook.CfClaimGivenBack && m.GlTranSetId == gl
                               orderby m.MovementId
                               select new { m.MovementId, m.RepaymentTxnId, Number = t == null ? m.SourceRef ?? "-" : t.RepaymentNumber, m.MovementDate, m.Amount, m.BalanceAfterAmount })
                .ToListAsync(ct);
            // refunded to the customer from that source after the money went back (29 Dec 2026), not the source's earlier refunds
            var txnIds = moves.Where(x => x.RepaymentTxnId != null).Select(x => x.RepaymentTxnId!.Value).ToList();
            var refunds = await db.Set<ColCustomerAccountMovement>().AsNoTracking()
                .Where(x => x.SourceCode == ColCustomerAccountBook.CustomerRefund && x.RepaymentTxnId != null && txnIds.Contains(x.RepaymentTxnId.Value))
                .Select(x => new { x.MovementId, x.RepaymentTxnId, x.Amount }).ToListAsync(ct);
            sources.AddRange(moves.Select(m => new LndCfBackSourceDto(m.Number, m.MovementDate, m.Amount, m.BalanceAfterAmount,
                -refunds.Where(r => r.RepaymentTxnId == m.RepaymentTxnId && r.MovementId > m.MovementId).Sum(r => r.Amount))));
        }
        var paid = await (from p in db.Set<LndCfCancellationPayment>().AsNoTracking()
                          join t in db.Set<ColRepaymentTransaction>().AsNoTracking() on p.RepaymentTxnId equals t.RepaymentTxnId
                          where p.CancellationId == c.CancellationId
                          orderby p.CancellationPaymentId
                          select new LndCfSupplierRefundPartDto(p.PaymentDate, t.RepaymentNumber, p.PaymentAmount, p.GlTranSetId)).ToListAsync(ct);
        // a cancellation approved before these were kept (28 Dec 2026): the claim's payments say what was paid
        var (ins, down, fees) = (c.InsuranceBackAmount, c.DownPaymentBackAmount, c.FeesKeptAmount);
        if (ins + down + fees == 0)
        {
            var cp = await db.Set<LndCfClaimPayment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && !x.IsReversed && x.RepaymentSourceId != null).ToListAsync(ct);
            (ins, down, fees) = (cp.Sum(x => x.InsuranceAmount), cp.Sum(x => x.DownPaymentAmount), cp.Sum(x => x.ChargesAmount));
        }
        return new(ins, down, fees, claim?.GlTranSetId, claim?.Notes, sources, c.BookingGlTranSetId,
            c.InterestReversedAmount, c.LateFeeReversedAmount, c.AccrualGlTranSetId, c.ProvisionReleasedAmount, c.ProvisionGlTranSetId,
            c.SupplierClientId is not null || c.SupplierRefundAmount > 0, c.CommissionAmount, c.CommissionGlTranSetId, paid);
    }

    public async Task<long> RequestAsync(long loanId, LndCfCancelRequestDto dto, string? fileName, string? mimeType, byte[]? content, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (await BlockedAsync(loan, ct) is { } why) throw new BusinessRuleException(why);
        if (await db.Set<LndCfCancellation>().AnyAsync(x => x.LoanId == loanId && x.StatusCode == Pending, ct))
            throw new BusinessRuleException("A cancellation is waiting for approval.");
        var reason = (dto.ReasonCode ?? "").Trim().ToUpperInvariant();
        var errors = new Dictionary<string, string[]>();
        if (!Reasons.Contains(reason)) errors["reasonCode"] = ["Choose why the finance is cancelled."];
        if (dto.ReturnDate > LndLoanService.CairoToday(clock) || (loan.DeliveryDate is { } d && dto.ReturnDate < d))
            errors["returnDate"] = ["Enter the day the goods went back, from the delivery day up to today."];
        if (content is not { Length: > 0 }) errors["file"] = ["Attach the supplier's return note."];
        else if (content.Length > MaxFileBytes) errors["file"] = ["The file is larger than 20 MB."];
        else if (!Mimes.Contains((mimeType ?? "").Trim())) errors["file"] = ["Attach a PDF, image, Word or text file."];
        if (dto.Notes is { Length: > 1000 }) errors["notes"] = ["The notes are longer than 1,000 characters."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        // what goes back to the customer is paid to them at approval (29 Dec 2026): where from and where to are checked now
        var fig = await FiguresAsync(loan, ct);
        var back = fig.InsuranceBack + fig.DownPaymentBack;
        string? refundTo = null;
        if (back > 0) refundTo = await services.GetRequiredService<ColCustomerRefundService>().CheckToAsync(RefundOf(loan.ClientId, dto, back, []), ct);
        var name = Path.GetFileName((fileName ?? "return-note").Trim());

        var c = new LndCfCancellation
        {
            LoanId = loanId, ClientId = loan.ClientId, ReasonCode = reason, ReturnDate = dto.ReturnDate, Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            StatusCode = Pending, RequestedBy = User, RequestedAt = clock.UtcNow, FileName = Cut(name, 260),
            RefundFromAccountId = back > 0 ? dto.PayFromAccountId : null, RefundToBankAccountId = back > 0 ? dto.CustomerBankAccountId : null,
            RefundToBankName = back > 0 ? dto.ToBankName?.Trim() : null, RefundToAccountNo = back > 0 ? dto.ToAccountNo?.Trim() : null, RefundToText = refundTo,
            MimeType = mimeType!.Trim().ToLowerInvariant(), FileSizeBytes = content!.Length, Sha256Hash = Convert.ToHexStringLower(SHA256.HashData(content)), FileBlob = content,
        };
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        db.Add(c);
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(Approval, ct))
        {
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
            await Approvals.RequestAsync(new(Approval, c.CancellationId, loan.LoanNumber, $"Cancel {loan.LoanNumber} (goods returned)", loan.PrincipalAmount, client), ct);
        }
        else await ApproveAsync(c.CancellationId, null, false, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return c.CancellationId;
    }

    /// <summary>The approver approves (the Inbox): everything is reversed and the finance cancelled, in the caller's transaction.</summary>
    internal async Task ApproveAsync(long cancellationId, string? notes, bool checkMaker, CancellationToken ct)
    {
        var c = await PendingAsync(cancellationId, ct);
        if (checkMaker && string.Equals(c.RequestedBy, User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You asked for this cancellation. Another user must approve it.");
        var loan = await db.Set<LndLoan>().SingleAsync(x => x.LoanId == c.LoanId, ct);
        if (await BlockedAsync(loan, ct) is { } why) throw new BusinessRuleException(why + " Reject the request.");
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, ct);
        var today = await businessDay.PostingDateAsync(ct);
        // figured before the claim is given back: the booking held the down payment only while the claim was paid
        var figures = await FiguresAsync(loan, ct);
        var booking = LndCfFinanceRules.BookingAmounts(loan);
        var gls = new List<string>();
        string Doc(string what) => $"Finance {loan.LoanNumber} cancelled ({Reason(c.ReasonCode)}): {what}";

        // 1. the delivery booking, debit and credit swapped
        var (_, businessLine, module, deliveryPlan, deliveryRule) = await planner.PlanAsync(loan, ct, LndCfFinanceRules.Delivery);
        if (deliveryPlan is null) throw new BusinessRuleException($"The finance's product has no active rule {deliveryRule} today: the booking cannot be reversed.");
        c.BookingGlTranSetId = await PostAsync(deliveryPlan, Swap(ProductEventPosting.Build(deliveryPlan, l => booking.GetValueOrDefault(l.AmountCode ?? "") ?? 0, null)), module,
            businessLine, "Consumer finance booking reversed", loan, Doc($"booking {loan.DeliveryGlTranSetId} reversed"), today, ct);
        gls.Add(c.BookingGlTranSetId);

        // 2. the supplier's commission clawed back: it then owes the net it was paid; a supplier not paid yet is not paid
        if (figures.IsSupplierPaid)
        {
            if (figures.CommissionClawedBack > 0)
            {
                var (_, _, _, payPlan, payRule) = await planner.PlanAsync(loan, ct, LndCfFinanceRules.SupplierPayment);
                if (payPlan is null) throw new BusinessRuleException($"The finance's product has no active rule {payRule} today: the commission cannot be clawed back.");
                var commission = figures.CommissionClawedBack;
                c.CommissionGlTranSetId = await PostAsync(payPlan, Swap(ProductEventPosting.Build(payPlan, l => l.AmountCode is "PAYABLE_AMOUNT" or "COMMISSION_AMOUNT" ? commission : 0, null)),
                    module, businessLine, "Supplier commission clawed back", loan, Doc($"supplier commission {commission:#,0.00} clawed back"), today, ct);
                gls.Add(c.CommissionGlTranSetId);
            }
            c.SupplierClientId = await db.Set<CrmCfSupplierApplication>().AsNoTracking().Where(x => x.ApplicationId == loan.SupplierApplicationId)
                .Select(x => (long?)x.ClientId).FirstOrDefaultAsync(ct);
        }
        else await services.GetRequiredService<LndCfFundingService>().ReleaseAllAsync(loan.LoanId, ct);

        // 3. interest and late fees accrued and not paid, back out of income
        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);
        var fee = LndEod.UnpaidLateFee(schedule);
        if (figures.InterestReversed + fee > 0)
        {
            var eodPlan = await rules.PlanByCodeAsync(product.ProductCode, LndEodService.RuleCode, today, ct)
                ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {LndEodService.RuleCode}: the interest accrued cannot be reversed.");
            var amounts = new Dictionary<string, decimal> { ["INTEREST_ACCRUED"] = figures.InterestReversed, ["LATE_FEE_CHARGED"] = fee };
            c.AccrualGlTranSetId = await PostAsync(eodPlan, Swap(LndGl.Lines(eodPlan, amounts, LndEodService.AmountCodes, "a cancellation")), LndProductTerms.TranSetCodeOf(product),
                product.BusinessLineCode, "Consumer finance accruals reversed", loan, Doc($"interest {figures.InterestReversed:#,0.00} and late fees {fee:#,0.00} reversed"), today, ct);
            gls.Add(c.AccrualGlTranSetId);
        }

        // 4. the provision released
        var (_, provisionGl) = await services.GetRequiredService<LndProvisionService>().TrueUpAsync(loan, product, 0, today, $"PRV-CXL-{loan.LoanNumber}", ct);
        if (provisionGl is not null) gls.Add(provisionGl);
        c.ProvisionGlTranSetId = provisionGl;
        c.ProvisionReleasedAmount = loan.ProvisionAmount;
        loan.ProvisionAmount = 0;
        c.InterestReversedAmount = figures.InterestReversed;
        c.LateFeeReversedAmount = fee;
        c.InsuranceBackAmount = figures.InsuranceBack;
        c.DownPaymentBackAmount = figures.DownPaymentBack;
        c.FeesKeptAmount = figures.FeesKept;

        // 5. the claim: insurance and down payment back with the customer, fees kept (an unpaid claim is cancelled)
        var backParts = (await db.Set<LndCfClaimPayment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && !x.IsReversed && x.RepaymentSourceId != null)
                .ToListAsync(ct))
            .Where(x => x.InsuranceAmount + x.DownPaymentAmount > 0).GroupBy(x => x.RepaymentSourceId!.Value)
            .Select(g => new ColSourcePartDto(g.Key, g.Sum(x => x.InsuranceAmount + x.DownPaymentAmount))).ToList();
        var claimNote = await services.GetRequiredService<LndCfClaimService>().CancelAsync(loan, ct);
        await db.SaveChangesAsync(ct);

        // 5b. and paid to the customer at once (29 Dec 2026): the cancellation's approval is the refund's, no second one
        if (backParts.Count > 0)
        {
            var refunds = services.GetRequiredService<ColCustomerRefundService>();
            var refund = new LndCfCancelRequestDto(c.ReasonCode, c.ReturnDate, null, c.RefundFromAccountId, c.RefundToBankAccountId, c.RefundToBankName, c.RefundToAccountNo);
            var message = await refunds.PayDoneAsync(RefundOf(loan.ClientId, refund, backParts.Sum(x => x.Amount!.Value), backParts, loan.LoanNumber), ct);
            c.RefundedAmount = backParts.Sum(x => x.Amount!.Value);
            c.RefundGlTranSetId = message.Split("GL Tran Set ID ").LastOrDefault()?.TrimEnd('.').Trim();
            if (c.RefundGlTranSetId is { } rg) gls.Add(rg);
        }

        // 6. the workflow ends, the schedule and the finance are cancelled
        await EndWorkflowAsync(loan, ct);
        foreach (var i in schedule) i.StatusCode = St.Cancelled;
        c.StatusCode = Approved;
        c.DecidedBy = User;
        c.DecidedAt = clock.UtcNow;
        c.DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        c.CancelledDate = today;
        c.CommissionAmount = figures.CommissionClawedBack;
        c.SupplierRefundAmount = figures.SupplierOwes;
        c.GlTranSetIds = string.Join(", ", gls);
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loan.LoanId, EventCode = "CF_CANCELLED", EventDate = today, EventAmount = loan.PrincipalAmount, GlTranSetId = gls[0],
            SourceDocumentType = "LND_CF_CANCELLATION", SourceDocumentId = c.CancellationId,
            Notes = Cut($"Cancelled, goods returned on {c.ReturnDate:dd MMM yyyy} ({Reason(c.ReasonCode)}). "
                + (figures.IsSupplierPaid ? $"Supplier owes {figures.SupplierOwes:#,0.00} (commission {figures.CommissionClawedBack:#,0.00} clawed back). " : "Supplier not paid. ")
                + (claimNote ?? "") + $" GL {c.GlTranSetIds}.", 1000),
        });
        // only this approved step moves an active finance to CANCELLED (not the transition table, which keeps it from any other path)
        db.Set<LndLoanStatusHist>().Add(new LndLoanStatusHist
        {
            LoanId = loan.LoanId, FromStatusCode = loan.StatusCode, ToStatusCode = St.Cancelled,
            Reason = Cut($"Cancellation {c.CancellationId}: goods returned ({Reason(c.ReasonCode)}), approved by {User}", 500),
        });
        loan.StatusCode = St.Cancelled;
        await db.SaveChangesAsync(ct);
    }

    internal async Task RejectAsync(long cancellationId, string? notes, CancellationToken ct)
    {
        var c = await PendingAsync(cancellationId, ct);
        c.StatusCode = Rejected;
        c.DecidedBy = User;
        c.DecidedAt = clock.UtcNow;
        c.DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await db.SaveChangesAsync(ct);
    }

    public async Task<WfeApprovalDetailDto> DescribeAsync(long cancellationId, CancellationToken ct)
    {
        var c = await db.Set<LndCfCancellation>().AsNoTracking().SingleOrDefaultAsync(x => x.CancellationId == cancellationId, ct)
            ?? throw new NotFoundException($"Cancellation {cancellationId} was not found.");
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleAsync(x => x.LoanId == c.LoanId, ct);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var f = loan.StatusCode == St.Active ? await FiguresAsync(loan, ct) : null;
        static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);
        var facts = new List<WfeApprovalFactDto>
        {
            new("Finance", loan.LoanNumber), new("Customer", client ?? "—"), new("Reason", Reason(c.ReasonCode)),
            new("Goods returned on", c.ReturnDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)), new("Supplier's return note", c.FileName ?? "—"),
        };
        if (f is not null)
        {
            facts.Add(new("Back to the customer", $"{N(f.InsuranceBack + f.DownPaymentBack)} (insurance {N(f.InsuranceBack)}, down payment {N(f.DownPaymentBack)})"));
            facts.Add(new("Fees kept", N(f.FeesKept)));
            facts.Add(new("Supplier owes back", f.IsSupplierPaid ? $"{N(f.SupplierOwes)} (commission {N(f.CommissionClawedBack)} clawed back)" : "Nothing: not paid yet"));
            facts.Add(new("Interest reversed", N(f.InterestReversed)));
        }
        if (c.RefundToText is { } to) facts.Add(new("Paid back to the customer", to));
        if (c.Notes is { } n) facts.Add(new("Notes", n));
        return new(facts, ["On approval the finance is cancelled: its booking, the supplier's commission and the interest are reversed, and the customer's insurance and down payment go to their balance."],
            "Open the finance", "lnd-loan", new Dictionary<string, string> { ["loanId"] = loan.LoanId.ToString(CultureInfo.InvariantCulture) });
    }

    public async Task<CrmCfDocumentFile> FileAsync(long cancellationId, CancellationToken ct)
    {
        var f = await db.Set<LndCfCancellation>().AsNoTracking().Where(x => x.CancellationId == cancellationId && x.FileBlob != null)
            .Select(x => new CrmCfDocumentFile(x.FileName!, x.MimeType!, x.Sha256Hash!, x.FileBlob!)).FirstOrDefaultAsync(ct);
        return f ?? throw new NotFoundException("The return note was not found.");
    }

    // ================================================================ the supplier's refund, in Pay Customer Dues

    /// <summary>What the supplier owes back for finances cancelled after it was paid (Kind RET, Id = the cancellation).</summary>
    public async Task<List<ColDueDto>> DuesAsync(long clientId, CancellationToken ct)
    {
        var rows = await (from c in db.Set<LndCfCancellation>().AsNoTracking()
                          join l in db.Set<LndLoan>().AsNoTracking() on c.LoanId equals l.LoanId
                          where c.SupplierClientId == clientId && c.StatusCode == Approved && c.SupplierRefundAmount > c.SupplierRefundPaidAmount
                          select new { c.CancellationId, c.CancelledDate, c.SupplierRefundAmount, c.SupplierRefundPaidAmount, l.LoanNumber, l.LoanId }).ToListAsync(ct);
        return [.. rows.Select(r => new ColDueDto("RET", r.CancellationId, $"Goods returned · {r.LoanNumber}", "Supplier refund of a cancelled finance",
            r.CancelledDate ?? DateOnly.MinValue, r.SupplierRefundAmount, r.SupplierRefundPaidAmount, r.SupplierRefundAmount - r.SupplierRefundPaidAmount,
            r.SupplierRefundPaidAmount > 0 ? "PARTIALLY_PAID" : "OPEN", r.LoanId))];
    }

    public async Task<IReadOnlyList<FctOptionDto>> CustomersAsync(CancellationToken ct)
    {
        var ids = await db.Set<LndCfCancellation>().AsNoTracking()
            .Where(x => x.SupplierClientId != null && x.StatusCode == Approved && x.SupplierRefundAmount > x.SupplierRefundPaidAmount)
            .Select(x => x.SupplierClientId!.Value).Distinct().ToListAsync(ct);
        return [.. (await db.Set<CrmClient>().AsNoTracking().Where(x => ids.Contains(x.ClientId)).Select(x => new { x.ClientId, x.ClientName }).ToListAsync(ct))
            .Select(x => new FctOptionDto(x.ClientId.ToString(CultureInfo.InvariantCulture), x.ClientName))];
    }

    /// <summary>The supplier's refund paid from its payment sources: DR customer receipts / CR the supplier payable (CF_SUPPLIER_PAYMENT's payable line).</summary>
    public async Task<string> PayAsync(long clientId, long cancellationId, IReadOnlyList<ColSourcePartDto> parts, DateOnly today, CancellationToken ct)
    {
        if (parts.Select(p => p.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        if (parts.Any(p => p.Amount is null or <= 0)) throw new BusinessRuleException("The amount to pay must be more than zero.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var c = await db.Set<LndCfCancellation>().FirstOrDefaultAsync(x => x.CancellationId == cancellationId, ct) ?? throw new NotFoundException($"Cancellation {cancellationId} was not found.");
        if (c.SupplierClientId != clientId || c.StatusCode != Approved || c.SupplierRefundPaidAmount >= c.SupplierRefundAmount)
            throw new BusinessRuleException("The supplier refund is not a due of this customer. Refresh the page.");
        var outstanding = c.SupplierRefundAmount - c.SupplierRefundPaidAmount;
        var total = parts.Sum(p => p.Amount!.Value);
        if (total > outstanding) throw new BusinessRuleException($"The amounts are more than the refund's outstanding {outstanding:#,0.00}.");
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleAsync(x => x.LoanId == c.LoanId, ct);

        var used = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var part in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == part.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {part.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != clientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED") throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount;
            if (part.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {available:#,0.00} available.");
            used.Add((source, txn, part.Amount!.Value));
        }

        var (_, businessLine, module, payPlan, payRule) = await planner.PlanAsync(loan, ct, LndCfFinanceRules.SupplierPayment);
        if (payPlan is null) throw new BusinessRuleException($"The finance's product has no active rule {payRule} today.");
        var from = string.Join(", ", used.Select(u => u.Txn.RepaymentNumber));
        var lines = new List<ProductEventPostingLine> { new(1, ColCustomerAccountBook.ReceiptsGlAccount, total, 0, "Supplier refund received") };
        lines.AddRange(Swap(ProductEventPosting.Build(payPlan, l => l.AmountCode == "PAYABLE_AMOUNT" ? total : 0, null)).Select(l => l with { JournalNo = 1 }));
        var ts = await PostAsync(payPlan, lines, module, businessLine, "Supplier refund of a cancelled finance", loan,
            $"Finance {loan.LoanNumber} cancelled: supplier refund {total:#,0.00} from {from}", today, ct);
        foreach (var (source, txn, amount) in used)
        {
            source.AllocatedAmount += amount;
            txn.AllocatedAmount += amount;
            await ColCustomerAccountBook.MoveAsync(db, clientId, today, -amount, ColCustomerAccountBook.CfSupplierRefund, txn.RepaymentTxnId, txn.RepaymentNumber,
                $"Supplier refund · cancelled finance {loan.LoanNumber}", ts, ct);
            db.Add(new LndCfCancellationPayment
            {
                CancellationId = c.CancellationId, ClientId = clientId, RepaymentSourceId = source.RepaymentSourceId, RepaymentTxnId = txn.RepaymentTxnId,
                PaymentDate = today, PaymentAmount = amount, GlTranSetId = ts,
            });
        }
        c.SupplierRefundPaidAmount += total;
        if (c.SupplierRefundPaidAmount >= c.SupplierRefundAmount) c.SupplierRefundPaidAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return c.SupplierRefundPaidAt is null
            ? $"{total:#,0.00} of the supplier refund of finance {loan.LoanNumber} was paid. GL Tran Set ID {ts}."
            : $"The supplier refund of finance {loan.LoanNumber} is paid. GL Tran Set ID {ts}.";
    }

    // ================================================================ helpers

    /// <summary>Why the finance cannot be cancelled now, or null.</summary>
    private async Task<string?> BlockedAsync(LndLoan loan, CancellationToken ct)
    {
        if (loan.SupplierApplicationId is null) return "Only a consumer finance bought from a supplier can be cancelled here.";
        if (loan.StatusCode != St.Active || loan.DeliveryGlTranSetId is null)
            return loan.StatusCode is St.InApproval or St.Approved ? "The goods are not delivered yet: reject the finance in its workflow instead." : "Only an active finance can be cancelled.";
        if (loan.IsNonAccrual) return "The finance is in non-accrual: it cannot be cancelled.";
        var paid = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId)
            .SumAsync(x => x.PrincipalPaidAmount + x.InterestPaidAmount + x.ChargesPaidAmount + x.InsurancePaidAmount + x.LateFeePaidAmount, ct);
        return paid > 0 ? "An instalment was paid: reverse the payment first (Customer Payments History › Reverse), then cancel." : null;
    }

    private async Task<LndCfCancelFiguresDto> FiguresAsync(LndLoan loan, CancellationToken ct)
    {
        var claim = await db.Set<LndCfClaimPayment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && !x.IsReversed && x.RepaymentSourceId != null)
            .GroupBy(x => 1).Select(g => new { Ins = g.Sum(x => x.InsuranceAmount), Down = g.Sum(x => x.DownPaymentAmount), Fees = g.Sum(x => x.ChargesAmount) })
            .FirstOrDefaultAsync(ct);
        var paidSupplier = loan.SupplierPaymentGlTranSetId is not null;
        var commission = paidSupplier ? loan.SupplierCommissionAmount ?? 0 : 0;
        var owes = paidSupplier ? LndCfFinanceRules.SupplierDue(loan).PayableAmount - commission : 0;
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId).ToListAsync(ct);
        var papers = await db.Set<LndCommercialPaper>().AsNoTracking().CountAsync(x => x.LoanId == loan.LoanId && x.StatusCode == LndCommercialPaperService.Held, ct);
        return new(claim?.Ins ?? 0, claim?.Down ?? 0, claim?.Fees ?? 0, paidSupplier, owes, commission, LndEod.UnpaidAccrued(schedule), loan.ProvisionAmount, papers);
    }

    private async Task<string> PostAsync(ProductEventPlan plan, IReadOnlyList<ProductEventPostingLine> lines, string module, string businessLine, string title,
        LndLoan loan, string text, DateOnly day, CancellationToken ct)
    {
        var doc = new ProductActionDocument("LND_CF_CANCELLATION", loan.LoanId.ToString(CultureInfo.InvariantCulture), $"CXL-{loan.LoanNumber}", day,
            loan.CurrencyCode, Cut(text, 240));
        try
        {
            return await posting.PostLinesAsync(plan, lines, module, title, "3100", businessLine, doc, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, the finance was not cancelled: {GlPostingApi.CleanMessage(ex.Message)}");
        }
    }

    private static List<ProductEventPostingLine> Swap(IEnumerable<ProductEventPostingLine> lines) => [.. lines.Select(l => l with { Dr = l.Cr, Cr = l.Dr })];

    /// <summary>The finance's workflow ends: its open steps and Inbox tasks are cancelled (a supplier not paid yet is no longer paid).</summary>
    private async Task EndWorkflowAsync(LndLoan loan, CancellationToken ct)
    {
        if (loan.WorkflowInstanceId is not long run) return;
        var instance = await db.Set<WfeWorkflowInstance>().FirstOrDefaultAsync(x => x.WorkflowInstanceId == run, ct);
        if (instance is null || instance.InstanceStatus is WfeRuntime.Completed or WfeRuntime.Cancelled) return;
        var now = clock.UtcNow;
        foreach (var item in await db.Set<WfeInboxItem>().Where(x => x.WorkflowInstanceId == run
                     && (x.InboxStatus == WfeRuntime.Open || x.InboxStatus == WfeRuntime.Claimed || x.InboxStatus == WfeRuntime.InProgress)).ToListAsync(ct))
        {
            item.InboxStatus = WfeRuntime.Cancelled;
            item.Outcome = "CANCELLED";
            item.CompletedAt = now;
        }
        var steps = await db.Set<WfeStepInstance>().Where(x => x.WorkflowInstanceId == run && x.StepStatus != WfeRuntime.Completed && x.StepStatus != WfeRuntime.Cancelled)
            .ToListAsync(ct);
        foreach (var s in steps)
        {
            s.StepStatus = WfeRuntime.Cancelled;
            s.Outcome = "CANCELLED";
            s.CompletedAt = now;
            s.CompletedBy = User;
        }
        var stepIds = steps.Select(s => s.StepInstanceId).ToList();
        foreach (var t in await db.Set<WfeTask>().Where(x => stepIds.Contains(x.StepInstanceId) && x.TaskStatus != WfeRuntime.Completed).ToListAsync(ct))
        {
            t.TaskStatus = WfeRuntime.Cancelled;
            t.CompletedAt = now;
        }
        instance.InstanceStatus = WfeRuntime.Cancelled;
        instance.CompletedAt = now;
        db.Set<WfeInstanceHist>().Add(new WfeInstanceHist
        {
            WorkflowInstanceId = run, EventType = "CANCELLED", ActionCode = "CANCEL", PerformedBy = User, EventAt = now,
            Details = "The finance was cancelled after delivery (goods returned).",
        });
    }

    private async Task<LndCfCancellation> PendingAsync(long id, CancellationToken ct)
    {
        var c = await db.Set<LndCfCancellation>().FirstOrDefaultAsync(x => x.CancellationId == id, ct) ?? throw new NotFoundException($"Cancellation {id} was not found.");
        return c.StatusCode == Pending ? c : throw new BusinessRuleException("The cancellation is no longer waiting for approval.");
    }

    private static LndCfCancellationDto Dto(LndCfCancellation r, string? waiting) => new(r.CancellationId, r.StatusCode, r.ReasonCode, r.ReturnDate, r.Notes,
        r.RequestedBy, r.RequestedAt, r.DecidedBy, r.DecidedAt, r.DecisionNotes, r.CancelledDate, r.SupplierRefundAmount, r.SupplierRefundPaidAmount,
        r.GlTranSetIds, r.FileName, r.MimeType, waiting, null, r.RefundedAmount, r.RefundToText, r.RefundGlTranSetId);

    private static ColRefundDto RefundOf(long clientId, LndCfCancelRequestDto d, decimal total, List<ColSourcePartDto> parts, string? loanNumber = null) =>
        new(clientId, parts.Count > 0 ? parts : [new ColSourcePartDto(0, total)], d.PayFromAccountId, d.CustomerBankAccountId,
            loanNumber is null ? "Finance cancelled, goods returned" : $"Finance {loanNumber} cancelled, goods returned", null, d.ToBankName, d.ToAccountNo);

    private static string Reason(string code) => code switch
    {
        "COOLING_OFF" => "cooling-off", "FAULTY" => "faulty goods", "NOT_DELIVERED" => "not delivered", _ => code,
    };

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;
}
