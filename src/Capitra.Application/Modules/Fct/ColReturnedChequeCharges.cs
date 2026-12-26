using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Trs;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// Returned cheque charge (Ahmed, 15 Dec 2026). A cheque that comes back bounced or rejected costs us the bank's charge (setting
/// LND.RETURNED_CHEQUE_CHARGE): the rule of "Returned cheque charge" posts it as our bank charge, out of the deposit account, and the
/// charge is kept in CHQ_BANK_CHARGES (type RETURN_FEE). With LND.RETURNED_CHEQUE_RECOVER Yes the customer is asked to pay it back: it is
/// a due in Pay Customer Dues (IS_RECOVERED_FROM_CUSTOMER = to be paid back by the customer, RECOVERY_AMOUNT = paid so far, RECOVERY_AT =
/// fully paid), paid from the customer's payment sources by the rule of "Returned cheque charge payment".
/// </summary>
public sealed class ColReturnedChequeCharges(ICapitraDbContext db, IModuleSettings settings, ProductActionPosting posting, IClock clock)
{
    public const string ReturnFee = "RETURN_FEE";

    /// <summary>A cheque whose result becomes bounced or rejected (it was neither before) is charged; applying the same result again is not.</summary>
    public static bool Charges(string? before, string after) =>
        after is "BOUNCED" or "REJECTED" && before is not ("BOUNCED" or "REJECTED");

    /// <summary>The note that ties a charge to the collection batch that made it.</summary>
    public static string BatchNote(string batchNo) => "Collection batch " + batchNo;

    /// <summary>Books the charge of one returned cheque; nothing when the setting is 0. Runs inside the caller's transaction.</summary>
    public async Task ChargeAsync(ChqCheque cheque, DateOnly today, string batchNo, CancellationToken ct)
    {
        var amount = await settings.DecimalAsync(ModuleSettingCatalog.Codes.LndReturnedChequeCharge, ct);
        if (amount <= 0) return;
        var recover = await settings.BoolAsync(ModuleSettingCatalog.Codes.LndReturnedChequeRecover, ct)
                      && long.TryParse(cheque.CustomerId?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        var account = cheque.DepositBankAccountId is { } id
            ? await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == id, ct)
            : null;
        var gl = account?.ErpAccountCode?.Trim();
        if (account is null || string.IsNullOrEmpty(gl))
            throw new BusinessRuleException($"Cheque {cheque.ChequeNo}: its deposit account has no GL account, so the returned cheque charge cannot be posted.");

        var charge = new ChqBankCharge
        {
            ChargeRef = "PENDING-" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant(),
            ChequeId = cheque.ChequeId,
            LegalEntityId = cheque.LegalEntityId,
            ChargeType = ReturnFee,
            ChargeDescriptionEn = $"Returned cheque charge · cheque {cheque.ChequeNo}",
            ChargeDescriptionAr = $"مصروف شيك مرتد · شيك {cheque.ChequeNo}",
            ChargeAmount = amount,
            CurrencyCode = cheque.CurrencyCode,
            ChargedByBank = account.AccountNo,
            ChargeAt = clock.UtcNow,
            IsRecoveredFromCustomer = recover,
            RecoveryAmount = 0,
            GlCreditAccount = gl,
            Notes = BatchNote(batchNo),
        };
        db.Add(charge);
        await db.SaveChangesAsync(ct);
        charge.ChargeRef = $"RCC-{today:yyyyMMdd}-{charge.ChargeId:D6}";

        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.ReturnedChequeCharge,
                new ProductActionDocument("CHQ_BANK_CHARGE", charge.ChargeId.ToString(CultureInfo.InvariantCulture), charge.ChargeRef, today,
                    cheque.CurrencyCode, $"Returned cheque charge · cheque {cheque.ChequeNo} · batch {batchNo}"),
                [(gl, code => code == "CHARGE_AMOUNT" ? amount : null)], ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting of the returned cheque charge failed, no bank result was applied: {GlPostingApi.CleanMessage(ex.Message)}");
        }
        charge.IsGlPosted = true;
        charge.GlJournalRef = ts;
        charge.GlPostAt = clock.UtcNow;
        await TrsAccountBook.MoveAsync(db, account.AccountId, today, -amount, TrsAccountBook.ReturnedChequeCharge, charge.ChargeRef,
            $"Returned cheque charge · cheque {cheque.ChequeNo}", ts, ct);
    }

    /// <summary>The customer's returned cheque charges still to be paid back, as dues (Kind CHQ, Id = the charge).</summary>
    public async Task<List<ColDueDto>> DuesAsync(long clientId, CancellationToken ct)
    {
        var customer = clientId.ToString(CultureInfo.InvariantCulture);
        var rows = await (from c in db.Set<ChqBankCharge>().AsNoTracking()
                          join q in db.Set<ChqCheque>().AsNoTracking() on c.ChequeId equals q.ChequeId
                          where c.ChargeType == ReturnFee && c.IsRecoveredFromCustomer && c.RecoveryAt == null && q.CustomerId == customer
                          select new { c.ChargeId, c.ChargeRef, c.ChargeAt, c.ChargeAmount, Paid = c.RecoveryAmount ?? 0, q.ChequeNo, q.StatusCode })
            .ToListAsync(ct);
        return [.. rows.Select(r => new ColDueDto("CHQ", r.ChargeId, $"Returned cheque charge · {r.ChequeNo}", $"{r.ChargeRef} · cheque {r.ChequeNo} {r.StatusCode.ToLowerInvariant()}",
            DateOnly.FromDateTime(r.ChargeAt), r.ChargeAmount, r.Paid, r.ChargeAmount - r.Paid, r.Paid > 0 ? "PARTIALLY_PAID" : "OPEN"))];
    }

    /// <summary>The customers with a returned cheque charge still to be paid back, for the customer list of Pay Customer Dues.</summary>
    public async Task<IReadOnlyList<FctOptionDto>> CustomersAsync(CancellationToken ct)
    {
        var ids = await (from c in db.Set<ChqBankCharge>().AsNoTracking()
                         join q in db.Set<ChqCheque>().AsNoTracking() on c.ChequeId equals q.ChequeId
                         where c.ChargeType == ReturnFee && c.IsRecoveredFromCustomer && c.RecoveryAt == null && q.CustomerId != null
                         select q.CustomerId!).Distinct().ToListAsync(ct);
        var clientIds = ids.Select(x => long.TryParse(x.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0).Where(x => x > 0).ToList();
        return [.. (await db.Set<CrmClient>().AsNoTracking().Where(x => clientIds.Contains(x.ClientId)).Select(x => new { x.ClientId, x.ClientName }).ToListAsync(ct))
            .Select(x => new FctOptionDto(x.ClientId.ToString(CultureInfo.InvariantCulture), x.ClientName))];
    }

    /// <summary>Pays a returned cheque charge back from one or more of the customer's payment sources, under one GL transaction set.</summary>
    public async Task<string> PayAsync(long clientId, long chargeId, IReadOnlyList<ColSourcePartDto> parts, DateOnly today, CancellationToken ct)
    {
        if (parts.Select(p => p.RepaymentSourceId).Distinct().Count() != parts.Count) throw new BusinessRuleException("A payment source is used twice.");
        if (parts.Any(p => p.Amount is null or <= 0)) throw new BusinessRuleException("The amount to pay must be more than zero.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var charge = await db.Set<ChqBankCharge>().FirstOrDefaultAsync(x => x.ChargeId == chargeId, ct)
            ?? throw new NotFoundException($"Returned cheque charge {chargeId} was not found.");
        var cheque = await db.Set<ChqCheque>().AsNoTracking().FirstAsync(x => x.ChequeId == charge.ChequeId, ct);
        if (charge.ChargeType != ReturnFee || !charge.IsRecoveredFromCustomer || charge.RecoveryAt is not null
            || cheque.CustomerId != clientId.ToString(CultureInfo.InvariantCulture))
            throw new BusinessRuleException("The returned cheque charge is not a due of this customer. Refresh the page.");
        var outstanding = charge.ChargeAmount - (charge.RecoveryAmount ?? 0);
        var total = parts.Sum(p => p.Amount!.Value);
        if (total > outstanding) throw new BusinessRuleException($"The amounts are more than the charge's outstanding {outstanding:#,0.00}.");

        var used = new List<(ColRepaymentSource Source, ColRepaymentTransaction Txn, decimal Amount)>();
        foreach (var part in parts)
        {
            var source = await db.Set<ColRepaymentSource>().FirstOrDefaultAsync(x => x.RepaymentSourceId == part.RepaymentSourceId, ct)
                ?? throw new NotFoundException($"Payment source {part.RepaymentSourceId} was not found.");
            var txn = await db.Set<ColRepaymentTransaction>().FirstAsync(x => x.RepaymentTxnId == source.RepaymentTxnId, ct);
            if (txn.ClientId != clientId) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} belongs to another customer.");
            if (source.StatusCode != "ACTIVE" || txn.StatusCode is "REVERSED" or "CANCELLED")
                throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} is not active.");
            var available = source.SourceAmount - source.AllocatedAmount - source.HeldAmount; // money held by a payment waiting in the Inbox is not free
            if (part.Amount > available) throw new BusinessRuleException($"Payment source {txn.RepaymentNumber} has only {available:#,0.00} available.");
            used.Add((source, txn, part.Amount!.Value));
        }

        var from = string.Join(", ", used.Select(u => u.Txn.RepaymentNumber));
        string ts;
        try
        {
            ts = await posting.PostAsync(ProductActions.ReturnedChequeChargePayment,
                new ProductActionDocument("CHQ_BANK_CHARGE", charge.ChargeId.ToString(CultureInfo.InvariantCulture), charge.ChargeRef, today,
                    charge.CurrencyCode ?? FctCollectionRepaymentService.CurrencyCode,
                    $"Returned cheque charge {charge.ChargeRef} · cheque {cheque.ChequeNo}: paid {total:#,0.00} from {from}"),
                code => code == "PAYMENT_AMOUNT" ? total : null, ct);
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was paid: {GlPostingApi.CleanMessage(ex.Message)}");
        }

        foreach (var (source, txn, amount) in used)
        {
            source.AllocatedAmount += amount;
            txn.AllocatedAmount += amount;
            await ColCustomerAccountBook.MoveAsync(db, clientId, today, -amount, ColCustomerAccountBook.ReturnedChequeChargePayment, txn.RepaymentTxnId,
                txn.RepaymentNumber, $"Returned cheque charge paid · cheque {cheque.ChequeNo}", ts, ct);
            db.Add(new ColChqChargePayment
            {
                ChargeId = charge.ChargeId, ClientId = clientId, RepaymentSourceId = source.RepaymentSourceId, RepaymentTxnId = txn.RepaymentTxnId,
                PaymentDate = today, PaymentAmount = amount, GlTranSetId = ts,
            });
        }
        charge.RecoveryAmount = (charge.RecoveryAmount ?? 0) + total;
        if (charge.RecoveryAmount >= charge.ChargeAmount) charge.RecoveryAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return charge.RecoveryAt is null
            ? $"{total:#,0.00} of the returned cheque charge of cheque {cheque.ChequeNo} was paid. GL Tran Set ID {ts}."
            : $"The returned cheque charge of cheque {cheque.ChequeNo} is paid. GL Tran Set ID {ts}.";
    }
}
