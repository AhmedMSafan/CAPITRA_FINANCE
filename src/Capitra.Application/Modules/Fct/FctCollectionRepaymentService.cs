using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Trs;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>App 136 page 5: one row of FNV_REPAYMENT_TRANSACTIONS with the client's name.</summary>
public sealed record FctRepaymentListDto(
    long RepaymentTxnId, string RepaymentNumber, long ClientId, string? ClientName, string RepaymentMethod, DateOnly TransactionDate,
    DateOnly ValueDate, string? CurrencyCode, decimal ReceiptAmount, decimal AllocatedAmount, string StatusCode, string? GlTranSetId = null, decimal RefundedAmount = 0);

/// <summary>App 136 page 6 "RepaymentSources" grid.</summary>
public sealed record FctRepaymentSourceDto(
    long RepaymentSourceId, string SourceType, long? ChequeId, decimal SourceAmount, decimal AllocatedAmount, string StatusCode);

/// <summary>App 136 page 6 "RepaymentAllocation" grid.</summary>
public sealed record FctRepaymentAllocationDto(
    long AllocationId, long RepaymentSourceId, string ComponentCode, long DisbursementId, decimal AllocationAmount);

/// <summary>App 136 page 6: the repayment transaction form with its sources and allocations.</summary>
public sealed record FctRepaymentFormDto(
    long RepaymentTxnId, string RepaymentNumber, long ClientId, string? ClientName, string RepaymentMethod, DateOnly TransactionDate,
    DateOnly ValueDate, decimal ReceiptAmount, string StatusCode, string? BankStatementReference, string? ExternalReference,
    string? ReversalReason, string? Notes, IReadOnlyList<FctRepaymentSourceDto> Sources, IReadOnlyList<FctRepaymentAllocationDto> Allocations,
    string? GlTranSetId = null);

/// <summary>App 136 page 7 "New Bank Transfer".</summary>
public sealed record FctBankTransferDto(
    long? ClientId, decimal? ReceiptAmount, DateOnly? TransactionDate, DateOnly? ValueDate, string? Notes, string? BankStatementReference,
    string? ExternalReference, long? DepositAccountId = null, string? PickedApprover = null);

public sealed record FctRepaymentSavedDto(long RepaymentTxnId, string RepaymentNumber, string Message);

public sealed record FctOptionDto(string Value, string Label);

/// <summary>App 136 page 712 grid: one row of FNV_DUE_CHEQUES_V joined to TRS_BANKS.</summary>
public sealed record FctDueChequeDto(
    long ChequeId, string ChequeRef, string ChequeNo, DateOnly DueDate, string IssuerBankName, string DrawerNameEn, string? CustomerId,
    string ClientName, string BankNameEn, decimal ChequeAmount, string CurrencyCode, string StatusCode, string? RejectionReasonCode,
    string? BusinessLine = null, string? DepositAccountNo = null);

/// <summary>One cheque's bank result, as page 712's applyBankResults() sends it.</summary>
/// <summary>Apply Bank Results: the message and the collection batch it made.</summary>
public sealed record FctCollectionAppliedDto(string Message, long CollectionBatchId, string BatchNo, string? GlTranSetId);

/// <summary>A collection batch: one run of Apply Bank Results.</summary>
public sealed record FctCollectionBatchDto(
    long CollectionBatchId, string BatchNo, DateOnly BatchDate, int CollectedCount, decimal CollectedAmount, int BouncedCount, decimal BouncedAmount,
    int RejectedCount, decimal RejectedAmount, int RepaymentsCount, string? GlTranSetId, string? CreatedBy, DateTime? CreatedAt,
    string? DepositedInto = null, IReadOnlyList<string>? ChargeTranSetIds = null);

/// <summary>A cheque of a collection batch.</summary>
public sealed record FctCollectionBatchLineDto(
    int LineNo, long ChequeId, string? ChequeRef, string ChequeNo, DateOnly DueDate, string? CustomerId, string? ClientName, string? BankName,
    string? AccountNo, string? GlAccount, decimal ChequeAmount, string? CurrencyCode, string ResultCode, DateOnly StatusDate,
    string? BankStatementReference, string? ReasonCode, long? RepaymentTxnId, string? RepaymentNumber,
    decimal? ChargeAmount = null, string? ChargeTranSetId = null);

public sealed record FctCollectionBatchViewDto(FctCollectionBatchDto Batch, IReadOnlyList<FctCollectionBatchLineDto> Lines);

public sealed record FctChequeResultDto(
    long? ChequeId, string? CustomerId, decimal? ChequeAmount, string? NewStatusCode, DateOnly? StatusDate, string? BankStatementReference,
    string? ReasonCode, string? Notes, long? DepositBankAccountId = null);

/// <summary>
/// Collection and Repayments (APEX App 136): customer repayment transactions (pages 5, 6, 7) and the cheques collection
/// (page 712). The rules are FNV_COLLECTION_REPAYMENT_PKG's save_repayment, update_cheque_status, apply_cheque_status and
/// create_cheque_payment_sources.
/// </summary>
public sealed class FctCollectionRepaymentService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, ProductActionPosting posting, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay,
    ColReturnedChequeCharges returnedCharges)
{
    // App 136 passes these fixed values to save_repayment (pages 7 and 712): legal entity 1, currency 1 / EGP. Its GL account (15)
    // is left empty: GL is built later (Ahmed, 29 Oct).
    public const long LegalEntityId = 1;
    public const string CurrencyCode = "EGP";

    /// <summary>The Bank Result list of page 712 (static LOV).</summary>
    public static readonly IReadOnlyList<FctOptionDto> BankResults =
    [
        new("COLLECTED", "Collected"),
        new("BOUNCED", "Bounced"),
        new("REJECTED", "Rejected"),
    ];

    private static readonly string[] DueStatuses = ["RECEIVED", "DEPOSITED", "PRESENTED", "DUE", "BOUNCED", "REJECTED"];

    private string User => string.IsNullOrWhiteSpace(currentUser.UserName) ? "SYSTEM" : currentUser.UserName!;

    // ---- page 5 ----

    public async Task<IReadOnlyList<FctRepaymentListDto>> ListAsync(CancellationToken cancellationToken) =>
        await (from r in db.Set<ColRepaymentTransaction>().AsNoTracking()
               join c in db.Set<CrmClient>().AsNoTracking() on r.ClientId equals c.ClientId into cs
               from c in cs.DefaultIfEmpty()
               join cur in db.Set<CrmLkpCurrency>().AsNoTracking() on r.CurrencyId equals cur.CurrencyId into curs
               from cur in curs.DefaultIfEmpty()
               orderby r.RepaymentTxnId descending
               select new FctRepaymentListDto(r.RepaymentTxnId, r.RepaymentNumber, r.ClientId, c == null ? null : c.ClientName,
                   r.RepaymentMethod, r.TransactionDate, r.ValueDate, cur == null ? r.CurrencyCode : cur.CurrencyCode, r.ReceiptAmount,
                   r.AllocatedAmount, r.StatusCode, r.GlTranSetId, r.RefundedAmount))
            .ToListAsync(cancellationToken);

    // ---- page 6 ----

    public async Task<FctRepaymentFormDto> GetAsync(long repaymentTxnId, CancellationToken cancellationToken)
    {
        var r = await db.Set<ColRepaymentTransaction>().AsNoTracking().FirstOrDefaultAsync(x => x.RepaymentTxnId == repaymentTxnId, cancellationToken)
            ?? throw new NotFoundException($"Repayment transaction {repaymentTxnId} was not found.");
        var clientName = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == r.ClientId).Select(x => x.ClientName)
            .FirstOrDefaultAsync(cancellationToken);
        var sources = await db.Set<ColRepaymentSource>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId)
            .OrderBy(x => x.RepaymentSourceId)
            .Select(x => new FctRepaymentSourceDto(x.RepaymentSourceId, x.SourceType, x.ChequeId, x.SourceAmount, x.AllocatedAmount, x.StatusCode))
            .ToListAsync(cancellationToken);
        var allocations = await db.Set<FctRepaymentAllocation>().AsNoTracking().Where(x => x.RepaymentTxnId == repaymentTxnId)
            .OrderBy(x => x.AllocationId)
            .Select(x => new FctRepaymentAllocationDto(x.AllocationId, x.RepaymentSourceId, x.ComponentCode, x.DisbursementId, x.AllocationAmount))
            .ToListAsync(cancellationToken);
        return new FctRepaymentFormDto(r.RepaymentTxnId, r.RepaymentNumber, r.ClientId, clientName, r.RepaymentMethod, r.TransactionDate,
            r.ValueDate, r.ReceiptAmount, r.StatusCode, r.BankStatementReference, r.ExternalReference, r.ReversalReason, r.Notes, sources, allocations,
            r.GlTranSetId);
    }

    // ---- page 7 ----

    /// <summary>Page 7 Customer ID list: clients that are not prospects, as "name -id".</summary>
    public async Task<IReadOnlyList<FctOptionDto>> CustomersAsync(CancellationToken cancellationToken) =>
        (await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientType != "PROSPECT").OrderBy(x => x.ClientName)
            .Select(x => new { x.ClientId, x.ClientName }).ToListAsync(cancellationToken))
        .Select(x => new FctOptionDto(x.ClientId.ToString(CultureInfo.InvariantCulture), $"{x.ClientName} -{x.ClientId}"))
        .ToList();

    // ---- page 712 ----

    /// <summary>The reasons a cheque can bounce or be rejected (CHQ_LKP_REJECTION_REASONS), active ones in their order.</summary>
    public async Task<IReadOnlyList<FctOptionDto>> RejectionReasonsAsync(CancellationToken cancellationToken) =>
        await db.Set<ChqLkpRejectionReason>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder).ThenBy(x => x.NameEn)
            .Select(x => new FctOptionDto(x.ReasonCode, x.NameEn)).ToListAsync(cancellationToken);

    /// <summary>Every one of our current accounts a cheque was deposited into, as "bank · No. account" (Treasury's accounts).</summary>
    public async Task<IReadOnlyList<FctOptionDto>> DepositAccountsAsync(CancellationToken cancellationToken)
    {
        var rows = await (from c in db.Set<ChqCheque>().AsNoTracking()
                          where c.DepositBankAccountId != null
                          join a in db.Set<TrsBankAccount>().AsNoTracking() on c.DepositBankAccountId equals (long?)a.AccountId
                          join b in db.Set<TrsBank>().AsNoTracking() on a.BankId equals b.BankId
                          select new { a.AccountId, b.BankCode, a.AccountNo })
            .Distinct().ToListAsync(cancellationToken);
        return rows.Select(x => new FctOptionDto(x.AccountId.ToString(CultureInfo.InvariantCulture), $"{x.BankCode} · No. {x.AccountNo}"))
            .OrderBy(x => x.Label, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The Due Cheques grid: the factoring cheques not yet collected that were deposited into the chosen account (12 Dec 2026: one
    /// account, one bank statement, at a time; a cheque with no deposit account cannot be collected, so it is not listed).
    /// </summary>
    public async Task<IReadOnlyList<FctDueChequeDto>> DueChequesAsync(
        long? depositBankAccountId, DateOnly? dueFrom, DateOnly? dueTo, CancellationToken cancellationToken)
    {
        var start = dueFrom ?? new DateOnly(1900, 1, 1);
        var end = dueTo ?? new DateOnly(2999, 12, 31);
        return await (from c in db.Set<ChqCheque>().AsNoTracking()
                      join fc in db.Set<CrmClient>().AsNoTracking() on c.CustomerId equals fc.ClientId.ToString()
                      join bk0 in db.Set<TrsBank>().AsNoTracking() on c.DepositBankId equals (long?)bk0.BankId into bks
                      from bk in bks.DefaultIfEmpty()
                      join ac0 in db.Set<TrsBankAccount>().AsNoTracking() on c.DepositBankAccountId equals (long?)ac0.AccountId into acs
                      from ac in acs.DefaultIfEmpty()
                      join bl0 in db.Set<AdmLkpBusinessLine>().AsNoTracking() on c.SourceModule equals bl0.Code into bls
                      from bl in bls.DefaultIfEmpty()
                      // a cheque not deposited yet shows under every account; the statement's account becomes its deposit account (15 Dec 2026)
                      // every business line's cheques (15 Dec 2026)
                      where DueStatuses.Contains(c.StatusCode)
                            && (depositBankAccountId == null || c.DepositBankAccountId == null || c.DepositBankAccountId == depositBankAccountId)
                            && c.DueDate >= start && c.DueDate <= end
                      orderby c.DueDate, c.ChequeId
                      select new FctDueChequeDto(c.ChequeId, c.ChequeRef, c.ChequeNo, c.DueDate, c.IssuerBankName, c.DrawerNameEn, c.CustomerId,
                          fc.ClientName, bk == null ? "" : bk.BankNameEn, c.ChequeAmount, c.CurrencyCode, c.StatusCode, c.RejectionReasonCode,
                          bl == null ? c.SourceModule : bl.NameEn, ac == null ? null : ac.AccountNo))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Apply Bank Results (apply_cheque_status): sets every cheque's result, then for each client with collected cheques
    /// makes one CHEQUE repayment transaction and one repayment request, links the cheques as its sources. The repayment
    /// workflow (wfe_operations_pkg.submit_repayment_request) is not started: no workflow for now (Ahmed, 29 Oct).
    /// The run is kept as a collection batch with its lines, and its collected cheques post one GL transaction set
    /// (DR each deposit bank account / CR customer liability), kept on the batch and its repayments (Ahmed, 1 Nov 2026).
    /// All of it succeeds or fails together.
    /// </summary>
    public async Task<FctCollectionAppliedDto> ApplyChequeResultsAsync(IReadOnlyList<FctChequeResultDto>? rows, CancellationToken cancellationToken)
    {
        if (rows is null) throw new BusinessRuleException("No cheque result rows were submitted.");
        if (rows.Count == 0) throw new BusinessRuleException("Select at least one cheque result.");

        // a bounced or rejected cheque needs its reason, one of the list (12 Dec 2026)
        var reasons = (await db.Set<ChqLkpRejectionReason>().AsNoTracking().Select(x => x.ReasonCode).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var r in rows.Where(x => x.NewStatusCode?.Trim().ToUpperInvariant() is "BOUNCED" or "REJECTED"))
            if (Trim(r.ReasonCode) is not { } why || !reasons.Contains(why))
                throw new BusinessRuleException("Choose the reason of every bounced or rejected cheque from the list.");

        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var today = await businessDay.PostingDateAsync(cancellationToken);
        var batch = new ColCollectionBatch { BatchNo = "PENDING-" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant(), BatchDate = today };
        db.Add(batch);
        await db.SaveChangesAsync(cancellationToken);
        batch.BatchNo = $"COL-{today:yyyyMMdd}-{batch.CollectionBatchId:D6}";

        var lines = new List<ColCollectionBatchLine>();
        var customers = new SortedDictionary<string, (int Count, decimal Amount)>(StringComparer.Ordinal);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var status = row.NewStatusCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(status)) throw new BusinessRuleException($"New cheque status is NULL in JSON. Row={i}");
            if (row.ChequeId is null) throw new BusinessRuleException($"No data found while updating cheque. Row={i}, Cheque ID=NULL");

            // not deposited yet: it takes the account of the statement (Ahmed, 15 Dec 2026)
            var cheque = await db.Set<ChqCheque>().FirstOrDefaultAsync(x => x.ChequeId == row.ChequeId.Value, cancellationToken);
            var before = cheque?.StatusCode;
            if (cheque is { DepositBankAccountId: null })
            {
                var account = row.DepositBankAccountId is { } accountId
                    ? await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == accountId, cancellationToken)
                    : null;
                if (account is null)
                    throw new BusinessRuleException($"Cheque {cheque.ChequeNo} was not deposited: choose the account it was deposited into (or read its statement).");
                cheque.DepositBankAccountId = account.AccountId;
                cheque.DepositBankId = account.BankId;
                await db.SaveChangesAsync(cancellationToken);
            }

            var statusDate = row.StatusDate ?? today;
            await UpdateChequeStatusAsync(row.ChequeId.Value, status, statusDate, row.BankStatementReference, Trim(row.ReasonCode),
                Trim(row.Notes), cancellationToken);
            var c = await db.Set<ChqCheque>().AsNoTracking().FirstAsync(x => x.ChequeId == row.ChequeId.Value, cancellationToken);
            // the bank's charge of a cheque that comes back (Ahmed, 15 Dec 2026)
            if (ColReturnedChequeCharges.Charges(before, status))
                await returnedCharges.ChargeAsync(c, today, batch.BatchNo, cancellationToken);
            var line = new ColCollectionBatchLine
            {
                CollectionBatchId = batch.CollectionBatchId,
                LineNo = i + 1,
                ChequeId = c.ChequeId,
                ChequeRef = c.ChequeRef,
                ChequeNo = c.ChequeNo,
                DueDate = c.DueDate,
                CustomerId = c.CustomerId,
                DepositBankAccountId = c.DepositBankAccountId,
                ChequeAmount = c.ChequeAmount,
                CurrencyCode = c.CurrencyCode,
                ResultCode = status,
                StatusDate = statusDate,
                BankStatementReference = Trim(row.BankStatementReference),
                ReasonCode = Trim(row.ReasonCode),
                Notes = Trim(row.Notes),
            };
            lines.Add(line);
            db.Add(line);

            if (status != "COLLECTED") continue;
            if (!long.TryParse(row.CustomerId?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var customerId))
                throw new BusinessRuleException($"Customer ID is NULL in JSON. Row={i}");
            if (row.ChequeAmount is null) throw new BusinessRuleException($"Cheque amount is NULL in JSON. Row={i}");
            if (row.ChequeAmount < 0) throw new BusinessRuleException($"Cheque amount cannot be negative. Row={i}");

            var key = customerId.ToString(CultureInfo.InvariantCulture);
            customers[key] = customers.TryGetValue(key, out var sum)
                ? (sum.Count + 1, sum.Amount + row.ChequeAmount.Value)
                : (1, row.ChequeAmount.Value);
        }

        await db.SaveChangesAsync(cancellationToken);
        var repayments = new List<ColRepaymentTransaction>();
        var collectedOf = new Dictionary<long, (int Count, decimal Amount)>();
        foreach (var (key, sum) in customers)
        {
            var clientId = long.Parse(key, CultureInfo.InvariantCulture);
            var txn = await SaveRepaymentAsync(clientId, "CHEQUE", today, today, 0, null, null, null, cancellationToken);
            var request = new ColRepaymentRequest
            {
                ClientId = clientId,
                ChequesCount = sum.Count,
                ChequesAmount = sum.Amount,
                RemainingAmount = sum.Amount,
                RepaymentTranNo = txn.RepaymentTxnId,
                Source = "CHEQUE",
                BankTransfer = 0,
                CreditBalance = 0,
            };
            db.Add(request);
            await db.SaveChangesAsync(cancellationToken);
            txn.AgreementId = request.RepaymentRequestId;
            await db.SaveChangesAsync(cancellationToken);

            foreach (var row in rows.Where(r => r.NewStatusCode?.Trim().ToUpperInvariant() == "COLLECTED" && r.CustomerId?.Trim() == key))
            {
                await CreateChequePaymentSourceAsync(txn, row.ChequeId!.Value, cancellationToken);
                foreach (var l in lines.Where(l => l.ChequeId == row.ChequeId))
                    l.RepaymentTxnId = txn.RepaymentTxnId;
            }

            repayments.Add(txn);
            collectedOf[txn.RepaymentTxnId] = sum;
        }

        var collected = lines.Where(l => l.ResultCode == "COLLECTED").ToList();
        batch.CollectedCount = collected.Count;
        batch.CollectedAmount = collected.Sum(l => l.ChequeAmount);
        batch.BouncedCount = lines.Count(l => l.ResultCode == "BOUNCED");
        batch.BouncedAmount = lines.Where(l => l.ResultCode == "BOUNCED").Sum(l => l.ChequeAmount);
        batch.RejectedCount = lines.Count(l => l.ResultCode == "REJECTED");
        batch.RejectedAmount = lines.Where(l => l.ResultCode == "REJECTED").Sum(l => l.ChequeAmount);
        batch.RepaymentsCount = repayments.Count;
        await db.SaveChangesAsync(cancellationToken);

        if (collected.Count > 0)
        {
            batch.GlTranSetId = await PostCollectionGlAsync(batch, collected, repayments.Count, today, cancellationToken);
            foreach (var r in repayments)
                r.GlTranSetId = batch.GlTranSetId;
            // each deposit account keeps its own balance with the GL posting (Ahmed, 11 Dec 2026)
            foreach (var g in collected.GroupBy(x => x.DepositBankAccountId!.Value))
                await TrsAccountBook.MoveAsync(db, g.Key, today, g.Sum(x => x.ChequeAmount), TrsAccountBook.ChequesCollected, batch.BatchNo,
                    $"{g.Count()} cheque(s) collected - batch {batch.BatchNo}", batch.GlTranSetId, cancellationToken);
            // and each customer's account with us (Ahmed, 11 Dec 2026)
            foreach (var r in repayments)
                await ColCustomerAccountBook.MoveAsync(db, r.ClientId, today, collectedOf[r.RepaymentTxnId].Amount, ColCustomerAccountBook.ChequesCollected,
                    r.RepaymentTxnId, r.RepaymentNumber, $"{collectedOf[r.RepaymentTxnId].Count} cheque(s) collected - batch {batch.BatchNo}", batch.GlTranSetId,
                    cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (tx is not null) await tx.CommitAsync(cancellationToken);
        var message = $"Cheque bank results were applied successfully. Collection batch {batch.BatchNo}"
                      + (batch.GlTranSetId is null ? "." : $", GL Tran Set ID {batch.GlTranSetId}.");
        return new FctCollectionAppliedDto(message, batch.CollectionBatchId, batch.BatchNo, batch.GlTranSetId);
    }

    /// <summary>
    /// The collection's GL (agreed with Ahmed, 1 Nov 2026): the money of the collected cheques is in the bank, so the rule linked to
    /// the action "Cheque collection" posts DR each deposit bank account (its GL account code) / CR customer liability, under one
    /// CAP-COL-... transaction set ID for the whole batch. The memo entry of the submission is not reversed here.
    /// A GL refusal rolls back the whole Apply Bank Results.
    /// </summary>
    private async Task<string> PostCollectionGlAsync(
        ColCollectionBatch batch, List<ColCollectionBatchLine> collected, int repayments, DateOnly today, CancellationToken cancellationToken)
    {
        if (collected.FirstOrDefault(x => x.DepositBankAccountId is null) is { } none)
            throw new BusinessRuleException($"Cheque {none.ChequeRef} has no deposit bank account, so its collection cannot be posted to GL.");
        var accountIds = collected.Select(x => x.DepositBankAccountId!.Value).Distinct().ToList();
        var accounts = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => accountIds.Contains(x.AccountId))
            .ToDictionaryAsync(x => x.AccountId, x => new { x.AccountNo, x.ErpAccountCode }, cancellationToken);

        var parts = new List<(string? BankAccount, Func<string, decimal?> AmountOf)>();
        foreach (var g in collected.GroupBy(x => x.DepositBankAccountId!.Value))
        {
            var a = accounts.GetValueOrDefault(g.Key);
            var gl = a?.ErpAccountCode?.Trim();
            var name = a?.AccountNo ?? g.Key.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(gl))
                throw new BusinessRuleException($"Bank account {name} has no GL account code. Set it in Treasury (setup-bank-gl-accounts.sql), then apply the results again.");
            // the GL takes only an enabled posting value of the natural segment: say which bank account is wrong before posting
            if (!await (from v in db.Set<GlCoaSegmentValue>()
                        join sg in db.Set<GlCoaSegment>() on v.CoaSegmentId equals sg.CoaSegmentId
                        where sg.SegmentCode == "NATURAL" && v.ValueCode == gl && v.IsEnabled && !v.IsSummary && v.IsPostingAllowed
                        select v).AnyAsync(cancellationToken))
                throw new BusinessRuleException($"Bank account {name} has GL account code {gl}, which is not an enabled posting account "
                    + "in the chart of accounts. Fix its ERP account code in Treasury or the account in GL, then apply the results again.");
            var amount = g.Sum(x => x.ChequeAmount);
            parts.Add((gl, code => code == "CHEQUE_AMOUNT" ? amount : null));
        }

        try
        {
            return await posting.PostAsync(ProductActions.ChequeCollection,
                new ProductActionDocument("FCT_COLLECTION_BATCH", batch.CollectionBatchId.ToString(CultureInfo.InvariantCulture), batch.BatchNo, today,
                    collected[0].CurrencyCode, $"Collection batch {batch.BatchNo}: {collected.Count} cheque(s) collected for {repayments} client(s)"),
                parts, cancellationToken);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, no bank result was applied: {ex.Message}");
        }
    }

    // ---- collection batches ----

    public async Task<IReadOnlyList<FctCollectionBatchDto>> BatchesAsync(CancellationToken cancellationToken)
    {
        var batches = await db.Set<ColCollectionBatch>().AsNoTracking().OrderByDescending(x => x.CollectionBatchId)
            .Select(x => new FctCollectionBatchDto(x.CollectionBatchId, x.BatchNo, x.BatchDate, x.CollectedCount, x.CollectedAmount, x.BouncedCount,
                x.BouncedAmount, x.RejectedCount, x.RejectedAmount, x.RepaymentsCount, x.GlTranSetId, x.CreatedBy, x.CreatedAt))
            .ToListAsync(cancellationToken);
        var into = await DepositedIntoAsync(null, cancellationToken);
        return [.. batches.Select(b => b with { DepositedInto = into.GetValueOrDefault(b.CollectionBatchId) })];
    }

    /// <summary>The account(s) each batch's cheques were deposited into, as "bank · No. account" (12 Dec 2026).</summary>
    private async Task<Dictionary<long, string>> DepositedIntoAsync(long? batchId, CancellationToken cancellationToken)
    {
        var rows = await (from l in db.Set<ColCollectionBatchLine>().AsNoTracking()
                          where batchId == null || l.CollectionBatchId == batchId
                          join a in db.Set<TrsBankAccount>().AsNoTracking() on l.DepositBankAccountId equals (long?)a.AccountId
                          join k in db.Set<TrsBank>().AsNoTracking() on a.BankId equals k.BankId
                          select new { l.CollectionBatchId, k.BankCode, a.AccountNo }).Distinct().ToListAsync(cancellationToken);
        return rows.GroupBy(x => x.CollectionBatchId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => $"{x.BankCode} · No. {x.AccountNo}").Order(StringComparer.Ordinal)));
    }

    public async Task<FctCollectionBatchViewDto> BatchAsync(long collectionBatchId, CancellationToken cancellationToken)
    {
        var b = await db.Set<ColCollectionBatch>().AsNoTracking().Where(x => x.CollectionBatchId == collectionBatchId)
            .Select(x => new FctCollectionBatchDto(x.CollectionBatchId, x.BatchNo, x.BatchDate, x.CollectedCount, x.CollectedAmount, x.BouncedCount,
                x.BouncedAmount, x.RejectedCount, x.RejectedAmount, x.RepaymentsCount, x.GlTranSetId, x.CreatedBy, x.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Collection batch {collectionBatchId} was not found.");
        b = b with { DepositedInto = (await DepositedIntoAsync(collectionBatchId, cancellationToken)).GetValueOrDefault(collectionBatchId) };
        var lines = await (from l in db.Set<ColCollectionBatchLine>().AsNoTracking()
                           where l.CollectionBatchId == collectionBatchId
                           join c in db.Set<CrmClient>().AsNoTracking() on l.CustomerId equals c.ClientId.ToString() into cs
                           from c in cs.DefaultIfEmpty()
                           join a in db.Set<TrsBankAccount>().AsNoTracking() on l.DepositBankAccountId equals (long?)a.AccountId into accs
                           from a in accs.DefaultIfEmpty()
                           join k in db.Set<TrsBank>().AsNoTracking() on a.BankId equals k.BankId into ks
                           from k in ks.DefaultIfEmpty()
                           join r in db.Set<ColRepaymentTransaction>().AsNoTracking() on l.RepaymentTxnId equals (long?)r.RepaymentTxnId into rs
                           from r in rs.DefaultIfEmpty()
                           orderby l.LineNo
                           select new FctCollectionBatchLineDto(l.LineNo, l.ChequeId, l.ChequeRef, l.ChequeNo, l.DueDate, l.CustomerId,
                               c == null ? null : c.ClientName, k == null ? null : k.BankNameEn, a == null ? null : a.AccountNo,
                               a == null ? null : a.ErpAccountCode, l.ChequeAmount, l.CurrencyCode, l.ResultCode, l.StatusDate,
                               l.BankStatementReference, l.ReasonCode, l.RepaymentTxnId, r == null ? null : r.RepaymentNumber))
            .ToListAsync(cancellationToken);

        // the returned cheque charges this batch made (15 Dec 2026); a charge made before its note existed belongs to its cheque's batch
        var returned = lines.Where(l => l.ResultCode is "BOUNCED" or "REJECTED").Select(l => l.ChequeId).ToList();
        var note = ColReturnedChequeCharges.BatchNote(b.BatchNo);
        var charges = await db.Set<ChqBankCharge>().AsNoTracking()
            .Where(x => x.ChargeType == ColReturnedChequeCharges.ReturnFee && returned.Contains(x.ChequeId) && (x.Notes == note || x.Notes == null))
            .OrderByDescending(x => x.Notes == note).ThenByDescending(x => x.ChargeId)
            .Select(x => new { x.ChequeId, x.ChargeAmount, x.GlJournalRef })
            .ToListAsync(cancellationToken);
        var byCheque = charges.GroupBy(x => x.ChequeId).ToDictionary(g => g.Key, g => g.First());
        lines = [.. lines.Select(l => byCheque.TryGetValue(l.ChequeId, out var c) && l.ResultCode is "BOUNCED" or "REJECTED"
            ? l with { ChargeAmount = c.ChargeAmount, ChargeTranSetId = c.GlJournalRef } : l)];
        b = b with { ChargeTranSetIds = [.. byCheque.Values.Select(x => x.GlJournalRef).OfType<string>().Distinct().Order(StringComparer.Ordinal)] };
        return new FctCollectionBatchViewDto(b, lines);
    }

    // ---- FNV_COLLECTION_REPAYMENT_PKG ----

    /// <summary>save_repayment: a new DRAFT transaction numbered RPT-yyyyMM-id; a bank transfer also gets its source and request.</summary>
    internal async Task<ColRepaymentTransaction> SaveRepaymentAsync(
        long clientId, string method, DateOnly transactionDate, DateOnly valueDate, decimal receiptAmount, string? bankStatementReference,
        string? externalReference, string? notes, CancellationToken cancellationToken, bool waitsForApproval = false)
    {
        if (method == "BANK_TRANSFER" && receiptAmount <= 0)
            throw BusinessValidationException.For("receiptAmount", "Repayment amount must be greater than zero.");

        var currencyId = await db.Set<CrmLkpCurrency>().AsNoTracking().Where(x => x.CurrencyCode == CurrencyCode)
            .Select(x => (long?)x.CurrencyId).FirstOrDefaultAsync(cancellationToken);
        var txn = new ColRepaymentTransaction
        {
            BusinessLineCode = BusinessLines.Factoring,
            RepaymentNumber = "PENDING-" + Guid.NewGuid().ToString("N").ToUpperInvariant(),
            ClientId = clientId,
            LegalEntityId = LegalEntityId,
            RepaymentMethod = method,
            TransactionDate = transactionDate,
            ValueDate = valueDate,
            CurrencyId = currencyId,
            CurrencyCode = CurrencyCode,
            ReceiptAmount = method == "CHEQUE" ? 0 : receiptAmount,
            AllocatedAmount = 0,
            BankStatementReference = bankStatementReference,
            ExternalReference = externalReference,
            StatusCode = waitsForApproval ? "PENDING_APPROVAL" : "UNALLOCATED",
            Notes = notes,
        };
        db.Add(txn);
        await db.SaveChangesAsync(cancellationToken);
        txn.RepaymentNumber = $"RPT-{GlTime.Today(clock):yyyyMM}-{txn.RepaymentTxnId:D8}";
        await db.SaveChangesAsync(cancellationToken);

        if (method != "BANK_TRANSFER") return txn;

        db.Add(new ColRepaymentSource
        {
            RepaymentTxnId = txn.RepaymentTxnId,
            // a transfer waiting for its approval cannot pay anything yet (Ahmed, 11 Dec 2026)
            StatusCode = waitsForApproval ? "PENDING" : "ACTIVE",
            SourceType = "BANK_TRANSFER",
            SourceReference = bankStatementReference ?? externalReference,
            SourceAmount = receiptAmount,
            AllocatedAmount = 0,
        });
        var request = new ColRepaymentRequest
        {
            ClientId = clientId,
            ChequesCount = 0,
            ChequesAmount = 0,
            RemainingAmount = receiptAmount,
            RepaymentTranNo = txn.RepaymentTxnId,
            Source = "BANK_TRANSFER",
            BankTransfer = receiptAmount,
            CreditBalance = 0,
        };
        db.Add(request);
        await db.SaveChangesAsync(cancellationToken);
        txn.AgreementId = request.RepaymentRequestId;
        await db.SaveChangesAsync(cancellationToken);
        return txn;
    }

    /// <summary>update_cheque_status: the bank's result on one cheque, kept in CHQ_CHEQUE_STATUS_HIST.</summary>
    private async Task UpdateChequeStatusAsync(
        long chequeId, string newStatus, DateOnly statusDate, string? bankStatementReference, string? reasonCode, string? notes,
        CancellationToken cancellationToken)
    {
        if (newStatus is not ("COLLECTED" or "BOUNCED" or "REJECTED"))
            throw new BusinessRuleException("Cheque result must be COLLECTED, BOUNCED or REJECTED.");
        var rejected = newStatus is "BOUNCED" or "REJECTED";
        if (rejected && reasonCode is null && notes is null)
            throw new BusinessRuleException("A reason code or note is required for a bounced/rejected cheque.");

        var cheque = await db.Set<ChqCheque>().FirstOrDefaultAsync(x => x.ChequeId == chequeId, cancellationToken)
            ?? throw new BusinessRuleException($"Cheque {chequeId} was not found.");
        var oldStatus = cheque.StatusCode;
        if (oldStatus is "CANCELLED" or "REPLACED" or "WITHDRAWN")
            throw new BusinessRuleException($"Cheque {chequeId} cannot be reconciled from status {oldStatus}.");
        if (oldStatus == newStatus) return;
        if (oldStatus == "COLLECTED" && rejected && await ActiveSourceExistsAsync(chequeId, null, cancellationToken))
            throw new BusinessRuleException("Reverse the linked repayment before changing this collected cheque to bounced/rejected.");

        var at = DateTime.SpecifyKind(statusDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        cheque.StatusCode = newStatus;
        if (newStatus == "COLLECTED") cheque.CollectionAt = at;
        cheque.RejectionAt = rejected ? at : null;
        cheque.RejectionReasonCode = rejected ? reasonCode : null;
        cheque.RejectionNotes = rejected ? notes : null;
        cheque.LastEventAt = clock.UtcNow;
        db.Add(new ChqChequeStatusHist
        {
            ChequeId = chequeId,
            OldStatusCode = oldStatus,
            NewStatusCode = newStatus,
            StatusDate = statusDate,
            BankStatementReference = Cut(bankStatementReference, 100),
            ReasonCode = Cut(reasonCode, 50),
            Notes = Cut(notes, 2000),
            ChangedBy = User,
            ChangedAt = clock.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>create_cheque_payment_sources: one collected cheque becomes a source of a CHEQUE transaction.</summary>
    private async Task CreateChequePaymentSourceAsync(ColRepaymentTransaction txn, long chequeId, CancellationToken cancellationToken)
    {
        if (txn.RepaymentMethod != "CHEQUE") throw new BusinessRuleException("Cheque sources require repayment method CHEQUE.");
        if (await db.Set<FctRepaymentAllocation>().AnyAsync(x => x.RepaymentTxnId == txn.RepaymentTxnId && x.StatusCode == "ACTIVE", cancellationToken))
            throw new BusinessRuleException("Cheque sources cannot be changed after allocation.");

        var cheque = await db.Set<ChqCheque>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.ChequeId == chequeId && x.StatusCode == "COLLECTED" && x.LegalEntityId == txn.LegalEntityId, cancellationToken)
            ?? throw new BusinessRuleException($"Cheque ID={chequeId} was not found, not collected, or belongs to another legal entity.");

        var disbursement = cheque.SourceRefId is null
            ? null
            : await db.Set<FctDisbursement>().AsNoTracking().Where(d => d.DisbursementId.ToString() == cheque.SourceRefId)
                .Select(d => new { d.CurrencyId, d.ClientId }).FirstOrDefaultAsync(cancellationToken);

        var clientText = txn.ClientId.ToString(CultureInfo.InvariantCulture);
        if ((cheque.CustomerId is not null && cheque.CustomerId != clientText) || (disbursement is not null && disbursement.ClientId != txn.ClientId))
            throw new BusinessRuleException($"Cheque {cheque.ChequeRef} belongs to another client.");
        if (txn.CurrencyCode is not null && cheque.CurrencyCode != txn.CurrencyCode)
            throw new BusinessRuleException("Cheque currency must match repayment currency.");
        if (txn.CurrencyId is not null && disbursement is not null && disbursement.CurrencyId != txn.CurrencyId)
            throw new BusinessRuleException("Cheque currency ID must match repayment currency ID.");
        if (await ActiveSourceExistsAsync(chequeId, txn.RepaymentTxnId, cancellationToken))
            throw new BusinessRuleException($"Cheque {cheque.ChequeRef} is already linked to another repayment.");

        db.Add(new ColRepaymentSource
        {
            RepaymentTxnId = txn.RepaymentTxnId,
            SourceType = "CHEQUE",
            ChequeId = chequeId,
            SourceReference = cheque.ChequeRef,
            SourceAmount = cheque.ChequeAmount,
            AllocatedAmount = 0,
        });
        await db.SaveChangesAsync(cancellationToken);

        txn.ReceiptAmount = await db.Set<ColRepaymentSource>()
            .Where(x => x.RepaymentTxnId == txn.RepaymentTxnId && x.SourceType == "CHEQUE" && x.StatusCode == "ACTIVE")
            .SumAsync(x => x.SourceAmount, cancellationToken);
        txn.CurrencyId ??= disbursement?.CurrencyId;
        txn.CurrencyCode ??= cheque.CurrencyCode;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>An ACTIVE source on a transaction that is not REVERSED or CANCELLED already uses the cheque.</summary>
    private Task<bool> ActiveSourceExistsAsync(long chequeId, long? exceptTxnId, CancellationToken cancellationToken) =>
        (from s in db.Set<ColRepaymentSource>()
         join t in db.Set<ColRepaymentTransaction>() on s.RepaymentTxnId equals t.RepaymentTxnId
         where s.ChequeId == chequeId && s.StatusCode == "ACTIVE" && t.StatusCode != "REVERSED" && t.StatusCode != "CANCELLED"
               && (exceptTxnId == null || t.RepaymentTxnId != exceptTxnId)
         select s).AnyAsync(cancellationToken);

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Cut(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}
