using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// One due of a customer (Ahmed, 12 Dec 2026, dues-preview): a factoring claim (FCT), a consumer finance claim (CF), an instalment (INST)
/// a returned cheque charge (CHQ) or a legal fee charged to the customer (LGL). Id is the claim's (FCT), the finance's (CF), the instalment's,
/// the charge's (CHQ) or the fee's (LGL).
/// </summary>
public sealed record ColDueDto(string Kind, long Id, string Reference, string? Detail, DateOnly DueDate, decimal Amount, decimal PaidAmount,
    decimal OutstandingAmount, string StatusCode, long? LoanId = null, DateOnly? InterestDate = null);

public sealed record ColDuesDto(decimal CustomerBalance, IReadOnlyList<ColDueDto> Dues, IReadOnlyList<FctClaimSourceDto> Sources,
    IReadOnlyList<ColDueSettlementDto>? Settlements = null, IReadOnlyList<ColDueFinanceDto>? Finances = null);

/// <summary>A finance of the customer on the list: its product, for the details popup (17 Dec 2026).</summary>
/// <summary>A finance of the customer: its product, and (active ones) the payoff today, shown on its Dues line (18 Dec 2026).</summary>
public sealed record ColDueFinanceDto(long LoanId, string LoanNumber, string ProductName, decimal? PayoffToday = null);

/// <summary>A Collections settlement of one of the customer's finances, waiting for approval or approved (shown on the finance's line, 17 Dec 2026).</summary>
public sealed record ColDueSettlementDto(long LoanId, string StatusCode, decimal SettlementAmount, decimal WaiveAmount, DateOnly PayByDate,
    DateOnly ProposedDate, string? ProposedByName = null, string? DecidedByName = null, DateTime? DecidedAt = null, string? PaidInCode = null,
    string? Reason = null, decimal PrincipalDue = 0, decimal PrincipalWaive = 0, decimal InterestDue = 0, decimal InterestWaive = 0, decimal LateFeeDue = 0,
    decimal LateFeeWaive = 0, decimal ChargesDue = 0, decimal ChargesWaive = 0);

/// <summary>Pay one due (Kind FCT or CF, Id) from one or more of the customer's payment sources, an amount from each.</summary>
public sealed record ColPayDueDto(long ClientId, string Kind, long Id, IReadOnlyList<ColSourcePartDto>? Sources, string? PickedApprover = null);

public sealed record ColDuesPaidDto(string Message, ColDuesDto Dues);

/// <summary>One source's part of a payment: the payment source number (or the reference when paid outside the sources) and the amount.</summary>
public sealed record ColPaidFromDto(string Source, decimal Amount);

/// <summary>One payment of a due (Customer Payments History): one row per GL entry, with every source it used.</summary>
public sealed record ColPaymentHistoryDto(DateOnly PaymentDate, long ClientId, string? ClientName, string? ClientNumber, string Kind, long DueId,
    string DueReference, IReadOnlyList<ColPaidFromDto> PaidFrom, decimal Amount, bool IsPart, string? GlTranSetId,
    string? PaidWhat = null, string? ReversalStatus = null, long? ReversalId = null, string? ReversalBy = null);

/// <summary>
/// Collection › Customer Payments (Ahmed, 13 Dec 2026, alloc-preview): every open due of the customer, oldest first, and the customer's
/// payment sources. One due is paid at a time from one or more sources, an amount from each (at most what is left on it; together at most
/// the due's outstanding; part payment allowed), under one GL transaction set.
/// </summary>
public sealed class ColCustomerDuesService(ICapitraDbContext db, FctCustomerClaimService claims, LndCfClaimService cfClaims,
    Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay, ColReturnedChequeCharges returnedCharges, ColLegalService legal, IUserDirectory users,
    LndCfCancellationService cancellations)
{
    public async Task<ColDuesDto> GetAsync(long clientId, CancellationToken ct, DateOnly? from = null, DateOnly? to = null)
    {
        var dues = new List<ColDueDto>();
        // instalments of the customer's active finances (13 Dec 2026): overdue always, else due between the dates (from: today)
        var today = await businessDay.TodayAsync(ct);
        var start = from ?? today;
        var loans = await db.Set<LndLoan>().AsNoTracking().Where(x => x.ClientId == clientId && x.StatusCode == LndLoanService.Statuses.Active)
            .Select(x => new { x.LoanId, x.LoanNumber, x.InstallmentCount }).ToListAsync(ct);
        var ids = loans.Select(x => x.LoanId).ToList();
        var bills = await db.Set<LndInstallment>().AsNoTracking()
            .Where(i => ids.Contains(i.LoanId) && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled && (i.DueDate < today || (i.DueDate >= start && (to == null || i.DueDate <= to))))
            .ToListAsync(ct);
        foreach (var i in bills)
        {
            var l = loans.First(x => x.LoanId == i.LoanId);
            var owed = LndReceiptService.Owed(i);
            var total = i.PrincipalDueAmount + i.InterestDueAmount + i.ChargesDueAmount + i.InsuranceDueAmount + i.LateFeeDueAmount;
            var outstanding = owed.Values.Sum();
            var detail = $"Principal {owed["PRINCIPAL"]:#,0.00} · Interest {owed["INTEREST"]:#,0.00}"
                + (owed["LATE_FEE"] > 0 ? $" · Late fee {owed["LATE_FEE"]:#,0.00}" : "");
            dues.Add(new ColDueDto("INST", i.InstallmentId, $"{l.LoanNumber} · {i.InstallmentNo}/{l.InstallmentCount}", detail, i.DueDate, total,
                total - outstanding, outstanding, i.StatusCode, i.LoanId, LndEod.Ends(i)));
        }
        foreach (var c in await claims.ListAsync(clientId, true, ct))
        {
            var detail = await claims.GetAsync(c.ClaimId, ct);
            dues.Add(new ColDueDto("FCT", c.ClaimId, c.ClaimNumber, Lines(detail, "Disbursement " + c.DisbursementNumber), c.ClaimDate, c.TotalAmount,
                c.PaidAmount, c.OutstandingAmount, c.StatusCode));
        }
        foreach (var c in await cfClaims.OpenClaimsAsync(clientId, ct))
        {
            var detail = await cfClaims.CollectionClaimAsync(c.ClaimId, ct);
            dues.Add(new ColDueDto("CF", c.ClaimId, c.ClaimNumber, Lines(detail, null), c.ClaimDate, c.TotalAmount, c.PaidAmount, c.OutstandingAmount,
                c.StatusCode));
        }
        // returned cheque charges the customer pays back (15 Dec 2026)
        dues.AddRange(await returnedCharges.DuesAsync(clientId, ct));
        // legal fees charged to the customer (Collections, 17 Dec 2026)
        dues.AddRange(await legal.DuesAsync(clientId, ct));
        // a supplier's refund of a finance cancelled after it was paid (28 Dec 2026)
        dues.AddRange(await cancellations.DuesAsync(clientId, ct));
        var balance = await db.Set<ColCustomerAccount>().AsNoTracking().Where(x => x.ClientId == clientId).Select(x => (decimal?)x.BalanceAmount)
            .FirstOrDefaultAsync(ct) ?? 0;
        // the settlements and products of the customer's finances, for the line and its details popup (17 Dec 2026)
        var open = await db.Set<ColSettlement>().AsNoTracking()
            .Where(x => x.ClientId == clientId && (x.StatusCode == LndSettlementService.Pending || x.StatusCode == LndSettlementService.Approved)).ToListAsync(ct);
        var names = open.Count == 0 ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        var settlements = open.Select(x => new ColDueSettlementDto(x.LoanId, x.StatusCode, x.SettlementAmount, x.WaiveAmount, x.PayByDate, x.ProposedDate,
            names.GetValueOrDefault(x.CreatedBy, x.CreatedBy), x.DecidedBy is null ? null : names.GetValueOrDefault(x.DecidedBy, x.DecidedBy), x.DecidedAt,
            x.PaidInCode, x.Reason, x.PrincipalDueAmount, x.PrincipalWaiveAmount, x.InterestDueAmount, x.InterestWaiveAmount, x.LateFeeDueAmount,
            x.LateFeeWaiveAmount, x.ChargesDueAmount, x.ChargesWaiveAmount)).ToList();
        var finances = await (from l in db.Set<LndLoan>().AsNoTracking()
                              join pr in db.Set<Capitra.Domain.Modules.Adm.AdmProduct>().AsNoTracking() on l.ProductId equals pr.ProductId
                              where l.ClientId == clientId
                              select new ColDueFinanceDto(l.LoanId, l.LoanNumber, pr.ProductNameEn)).ToListAsync(ct);
        // the payoff today of each active finance: what closes it now (the same figure as Pay off)
        if (ids.Count > 0)
        {
            var full = await db.Set<LndLoan>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToListAsync(ct);
            var schedules = (await db.Set<LndInstallment>().AsNoTracking().Where(i => ids.Contains(i.LoanId)).ToListAsync(ct)).ToLookup(i => i.LoanId);
            var payoffs = full.ToDictionary(l => l.LoanId, l => LndPrepayment.Make(l, [.. schedules[l.LoanId]], LndPrepayment.Settle, null, today))
                .Where(x => x.Value.Problem is null).ToDictionary(x => x.Key, x => x.Value.TotalAmount);
            finances = [.. finances.Select(f => payoffs.TryGetValue(f.LoanId, out var p) ? f with { PayoffToday = p } : f)];
        }
        return new ColDuesDto(balance, [.. dues.OrderBy(x => x.DueDate).ThenBy(x => x.Reference, StringComparer.Ordinal)],
            await claims.SourcesAsync(clientId, ct), settlements, finances);
    }

    /// <summary>The customers with an active finance that still owes instalments, for the customer list of Pay Customer Dues.</summary>
    public async Task<IReadOnlyList<FctOptionDto>> CustomersWithInstalmentsAsync(CancellationToken ct) =>
        (await (from l in db.Set<LndLoan>().AsNoTracking()
               join c in db.Set<CrmClient>() on l.ClientId equals c.ClientId
               where l.StatusCode == LndLoanService.Statuses.Active && db.Set<LndInstallment>().Any(i => i.LoanId == l.LoanId && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled)
               select new { c.ClientId, c.ClientName }).Distinct().ToListAsync(ct))
            .Select(x => new FctOptionDto(x.ClientId.ToString(System.Globalization.CultureInfo.InvariantCulture), x.ClientName)).ToList();

    /// <summary>The customers with money not used yet on their payment sources (25 Dec 2026): reached for a refund even with nothing due.</summary>
    public async Task<IReadOnlyList<FctOptionDto>> CustomersWithMoneyAsync(CancellationToken ct) =>
        (await (from s in db.Set<ColRepaymentSource>()
                join t in db.Set<ColRepaymentTransaction>() on s.RepaymentTxnId equals t.RepaymentTxnId
                join c in db.Set<CrmClient>() on t.ClientId equals c.ClientId
                where s.StatusCode == "ACTIVE" && t.StatusCode != "REVERSED" && t.StatusCode != "CANCELLED"
                      && s.SourceAmount - s.AllocatedAmount - s.HeldAmount > 0
                group s by new { c.ClientId, c.ClientName } into g
                select new { g.Key.ClientId, g.Key.ClientName, Left = g.Sum(x => x.SourceAmount - x.AllocatedAmount - x.HeldAmount) }).ToListAsync(ct))
            .Select(x => new FctOptionDto(x.ClientId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"{x.ClientName} · {x.Left.ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture)} not used")).ToList();

    /// <summary>The customers with a returned cheque charge to pay back (15 Dec 2026).</summary>
    public Task<IReadOnlyList<FctOptionDto>> CustomersWithChequeChargesAsync(CancellationToken ct) => returnedCharges.CustomersAsync(ct);

    /// <summary>The customers with a legal fee to pay back (17 Dec 2026).</summary>
    public Task<IReadOnlyList<FctOptionDto>> CustomersWithLegalFeesAsync(CancellationToken ct) => legal.CustomersAsync(ct);

    /// <summary>The suppliers with a refund to pay for a cancelled finance (28 Dec 2026).</summary>
    public Task<IReadOnlyList<FctOptionDto>> CustomersWithSupplierRefundsAsync(CancellationToken ct) => cancellations.CustomersAsync(ct);

    /// <summary>"Admin fee 2,280.00 · Down payment 4,220.00": what the due is made of.</summary>
    private static string? Lines(FctClaimDto claim, string? fallback) =>
        claim.Lines.Count == 0 ? fallback
            : string.Join(" · ", claim.Lines.Where(l => l.OutstandingAmount > 0).Select(l => $"{l.ChargeName ?? l.ChargeCode} {l.OutstandingAmount:#,0.00}"));

    public async Task<ColDuesPaidDto> PayAsync(ColPayDueDto dto, CancellationToken ct)
    {
        var parts = (dto.Sources ?? []).Where(x => x.Amount is not null and not 0).ToList();
        if (parts.Count == 0) throw new BusinessRuleException("Enter the amount to use from at least one payment source.");
        if (parts.Any(x => x.Amount < 0)) throw new BusinessRuleException("An amount cannot be negative.");
        var kind = (dto.Kind ?? "").Trim().ToUpperInvariant();
        var now = await GetAsync(dto.ClientId, ct, DateOnly.MinValue);
        var due = now.Dues.FirstOrDefault(d => d.Kind == kind && d.Id == dto.Id)
            ?? throw new BusinessRuleException("The due is no longer open. Refresh the page.");
        if (parts.Any(p => now.Sources.All(s => s.RepaymentSourceId != p.RepaymentSourceId)))
            throw new BusinessRuleException("A payment source is not one of the customer's sources with balance. Refresh the page.");
        var message = kind switch
        {
            "CF" => (await cfClaims.PayFromSourcesAsync(due.Id, parts, ct)).Message,
            "CHQ" => await returnedCharges.PayAsync(dto.ClientId, due.Id, parts, await businessDay.PostingDateAsync(ct), ct),
            "LGL" => await legal.PayAsync(dto.ClientId, due.Id, parts, await businessDay.PostingDateAsync(ct), ct),
            "RET" => await cancellations.PayAsync(dto.ClientId, due.Id, parts, await businessDay.PostingDateAsync(ct), ct),
            _ => (await claims.PayAsync(due.Id, parts, ct)).Message,
        };
        return new ColDuesPaidDto(message, await GetAsync(dto.ClientId, ct));
    }

    /// <summary>
    /// Customer Payments History (Ahmed, 13 Dec 2026, hist-preview): every payment of a due by every customer between the dates, newest first;
    /// the parts of one payment (one GL entry) are one row. IsPart: the due was not fully paid after it.
    /// </summary>
    public async Task<IReadOnlyList<ColPaymentHistoryDto>> HistoryAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var fct = await (from p in db.Set<FctCustomerClaimPayment>().AsNoTracking()
                         join c in db.Set<FctCustomerClaim>() on p.ClaimId equals c.ClaimId
                         join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals t.RepaymentTxnId into ts
                         from t in ts.DefaultIfEmpty()
                         select new Part("FCT", c.ClaimId, c.ClaimNumber, c.ClientId, c.TotalAmount, p.ClaimPaymentId, p.PaymentDate, p.PaymentAmount,
                             t == null ? null : t.RepaymentNumber, null, p.GlTranSetId)).ToListAsync(ct);
        var cf = await (from p in db.Set<LndCfClaimPayment>().AsNoTracking()
                        join l in db.Set<LndLoan>() on p.LoanId equals l.LoanId
                        join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals t.RepaymentTxnId into ts
                        from t in ts.DefaultIfEmpty()
                        select new Part("CF", l.LoanId, l.LoanNumber, l.ClientId, (l.ClaimChargesAmount ?? 0) + (l.ClaimInsuranceAmount ?? 0) + (l.ClaimDownPaymentAmount ?? 0), p.ClaimPaymentId,
                            p.PaymentDate, p.PaymentAmount, t == null ? null : t.RepaymentNumber, p.PaymentReference ?? p.PaymentMethodCode, p.GlTranSetId))
            .ToListAsync(ct);

        // finance payments of Pay Customer Dues (15 Dec 2026): one per event, paid from the sources its customer account movements name
        string[] codes = ["RECEIPT", "RESCHEDULE", "SETTLEMENT"];
        var finEvents = await (from e in db.Set<LndLoanEvent>().AsNoTracking()
                               join l in db.Set<LndLoan>() on e.LoanId equals l.LoanId
                               where e.SourceDocumentType == "COL_REPAYMENT" && codes.Contains(e.EventCode) && e.GlTranSetId != null
                               select new { e.LoanEventId, e.EventCode, e.EventDate, e.EventAmount, e.GlTranSetId, l.LoanId, l.LoanNumber, l.ClientId }).ToListAsync(ct);
        var finGls = finEvents.Select(x => x.GlTranSetId!).ToList();
        var finFrom = await (from m in db.Set<ColCustomerAccountMovement>().AsNoTracking()
                             join t in db.Set<ColRepaymentTransaction>() on m.RepaymentTxnId equals t.RepaymentTxnId into ts
                             from t in ts.DefaultIfEmpty()
                             where m.SourceCode == ColCustomerAccountBook.FinancePayment && m.GlTranSetId != null && finGls.Contains(m.GlTranSetId)
                             select new { m.GlTranSetId, Number = t == null ? m.SourceRef : t.RepaymentNumber, m.Amount }).ToListAsync(ct);
        var fin = finEvents.Select(e => new Part("FIN", e.LoanId, e.LoanNumber, e.ClientId, e.EventAmount, -e.LoanEventId, e.EventDate, e.EventAmount, null, null,
            e.GlTranSetId) { What = e.EventCode switch { "RESCHEDULE" => "RESCHEDULE", "SETTLEMENT" => "PAYOFF", _ => "BILLS" },
            From = [.. finFrom.Where(f => f.GlTranSetId == e.GlTranSetId).Select(f => new ColPaidFromDto(f.Number ?? "-", -f.Amount))] }).ToList();
        // returned cheque charges paid back (15 Dec 2026)
        var chq = await (from p in db.Set<ColChqChargePayment>().AsNoTracking()
                         join c in db.Set<ChqBankCharge>() on p.ChargeId equals c.ChargeId
                         join q in db.Set<ChqCheque>() on c.ChequeId equals q.ChequeId
                         join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals t.RepaymentTxnId
                         select new { c.ChargeId, q.ChequeNo, p.ClientId, c.ChargeAmount, p.ChargePaymentId, p.PaymentDate, p.PaymentAmount, t.RepaymentNumber, p.GlTranSetId })
            .ToListAsync(ct);
        var chqParts = chq.Select(x => new Part("CHQ", x.ChargeId, "Cheque " + x.ChequeNo, x.ClientId, x.ChargeAmount, x.ChargePaymentId, x.PaymentDate, x.PaymentAmount,
            x.RepaymentNumber, null, x.GlTranSetId) { What = "CHQ_CHARGE" });
        // legal fees paid back (17 Dec 2026)
        var lgl = await (from p in db.Set<ColLegalFeePayment>().AsNoTracking()
                         join f in db.Set<ColLegalFee>() on p.FeeId equals f.FeeId
                         join l in db.Set<LndLoan>() on f.LoanId equals l.LoanId
                         join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals t.RepaymentTxnId
                         select new { f.FeeId, l.LoanNumber, p.ClientId, f.Amount, p.FeePaymentId, p.PaymentDate, p.PaymentAmount, t.RepaymentNumber, p.GlTranSetId })
            .ToListAsync(ct);
        var lglParts = lgl.Select(x => new Part("LGL", x.FeeId, "Legal fee · " + x.LoanNumber, x.ClientId, x.Amount, x.FeePaymentId, x.PaymentDate, x.PaymentAmount,
            x.RepaymentNumber, null, x.GlTranSetId) { What = "LEGAL_FEE" });
        var reversals = (await db.Set<ColPaymentReversal>().AsNoTracking().Where(x => x.StatusCode == ColPaymentReversalService.Pending
                || x.StatusCode == ColPaymentReversalService.Approved).OrderBy(x => x.ReversalId).ToListAsync(ct))
            .GroupBy(x => x.PaymentGlTranSetId).ToDictionary(g => g.Key, g => g.Last());

        // one payment = one GL entry of one due; paid so far after each, to know a part payment
        var payments = fct.Concat(cf).Concat(fin).Concat(chqParts).Concat(lglParts)
            .GroupBy(x => (x.Kind, x.DueId, Key: x.GlTranSetId ?? "#" + x.PaymentId))
            .Select(g => (First: g.OrderBy(x => x.PaymentId).First(), Parts: g.OrderBy(x => x.PaymentId).ToList(), Amount: g.Sum(x => x.Amount)))
            .OrderBy(x => x.First.PaymentId).ToList();
        var paid = new Dictionary<(string, long), decimal>();
        var rows = new List<(ColPaymentHistoryDto Row, long Order)>();
        foreach (var (first, parts, amount) in payments)
        {
            var key = (first.Kind, first.DueId);
            paid[key] = paid.GetValueOrDefault(key) + amount;
            if (first.Date < fromDate || first.Date > toDate) continue;
            var rev = first.GlTranSetId is { } g && reversals.TryGetValue(g, out var rv) ? rv : null;
            rows.Add((new ColPaymentHistoryDto(first.Date, first.ClientId, null, null, first.Kind, first.DueId, first.DueReference,
                first.From ?? [.. parts.Select(x => new ColPaidFromDto(x.SourceNumber ?? x.Reference ?? "-", x.Amount))], amount,
                first.Kind != "FIN" && paid[key] < first.DueTotal, first.GlTranSetId, first.What ?? "CLAIM", rev?.StatusCode, rev?.ReversalId, rev?.CreatedBy),
                first.Kind == "FIN" ? -first.PaymentId : first.PaymentId));
        }

        var ids = rows.Select(r => r.Row.ClientId).Distinct().ToList();
        var clients = await db.Set<CrmClient>().AsNoTracking().Where(x => ids.Contains(x.ClientId))
            .Select(x => new { x.ClientId, x.ClientName, x.ClientNumber }).ToDictionaryAsync(x => x.ClientId, ct);
        return [.. rows.OrderByDescending(r => r.Row.PaymentDate).ThenByDescending(r => r.Order)
            .Select(r => clients.TryGetValue(r.Row.ClientId, out var c) ? r.Row with { ClientName = c.ClientName, ClientNumber = c.ClientNumber } : r.Row)];
    }

    private sealed record Part(string Kind, long DueId, string DueReference, long ClientId, decimal DueTotal, long PaymentId, DateOnly Date, decimal Amount,
        string? SourceNumber, string? Reference, string? GlTranSetId)
    {
        /// <summary>A finance payment: Pay bills, Pay &amp; reschedule or Pay off, and the sources it used.</summary>
        public string? What { get; init; }

        public IReadOnlyList<ColPaidFromDto>? From { get; init; }
    }
}
