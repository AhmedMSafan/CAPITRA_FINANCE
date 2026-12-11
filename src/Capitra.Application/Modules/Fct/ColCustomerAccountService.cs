using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

public sealed record ColCustomerMovementDto(long MovementId, DateOnly MovementDate, string SourceCode, string? Description, string? SourceRef, decimal Amount,
    decimal BalanceAfterAmount, string? GlTranSetId);

/// <summary>A payment source of the customer: a bank transfer or the cheques collected in one batch.</summary>
public sealed record ColCustomerSourceDto(long RepaymentTxnId, string RepaymentNumber, string RepaymentMethod, string? Reference, DateOnly ValueDate,
    decimal Amount, decimal UsedAmount, decimal? RemainingAmount, string StatusCode);

public sealed record ColCustomerPaymentDto(DateOnly PaymentDate, string PaidFor, string? FromSource, decimal Amount, string? GlTranSetId);

/// <summary>Customer 360's Customer account box and its Payment Sources, Payments and Account history tabs (display only).</summary>
public sealed record ColCustomerCollectionDto(decimal Balance, string CurrencyCode, DateOnly? LastMovementDate, decimal TotalIn, decimal TotalOut,
    IReadOnlyList<ColCustomerMovementDto> Movements, IReadOnlyList<ColCustomerSourceDto> Sources, IReadOnlyList<ColCustomerPaymentDto> Payments);

/// <summary>The customer's account with us and what made it (agreed with Ahmed, 11 Dec 2026, customer-account-preview).</summary>
public sealed class ColCustomerAccountService(ICapitraDbContext db)
{
    public async Task<ColCustomerCollectionDto> GetAsync(long clientId, CancellationToken ct)
    {
        var account = await db.Set<ColCustomerAccount>().AsNoTracking().SingleOrDefaultAsync(x => x.ClientId == clientId, ct);
        var movements = account is null ? new List<ColCustomerMovementDto>() : await db.Set<ColCustomerAccountMovement>().AsNoTracking()
            .Where(x => x.CustomerAccountId == account.CustomerAccountId).OrderBy(x => x.MovementDate).ThenBy(x => x.MovementId)
            .Select(x => new ColCustomerMovementDto(x.MovementId, x.MovementDate, x.SourceCode, x.Description, x.SourceRef, x.Amount, x.BalanceAfterAmount, x.GlTranSetId))
            .ToListAsync(ct);

        // the payment sources: Collection's bank transfers and collected cheques
        var txns = await db.Set<ColRepaymentTransaction>().AsNoTracking()
            .Where(x => x.ClientId == clientId && x.BusinessLineCode == BusinessLines.Factoring && (x.RepaymentMethod == "BANK_TRANSFER" || x.RepaymentMethod == "CHEQUE"))
            .OrderByDescending(x => x.ValueDate).ThenByDescending(x => x.RepaymentTxnId).ToListAsync(ct);
        var ids = txns.Select(x => x.RepaymentTxnId).ToList();
        var sources = await (from s in db.Set<ColRepaymentSource>().AsNoTracking()
                             join c in db.Set<ChqCheque>() on s.ChequeId equals (long?)c.ChequeId into cs
                             from c in cs.DefaultIfEmpty()
                             where ids.Contains(s.RepaymentTxnId) && s.SourceType != "CREDIT_BALANCE"
                             select new { s.RepaymentTxnId, s.SourceAmount, s.AllocatedAmount, s.StatusCode, ChequeNo = c == null ? null : c.ChequeNo }).ToListAsync(ct);
        var accountIds = txns.Select(x => x.DepositAccountId).OfType<long>().Distinct().ToList();
        var accounts = await (from a in db.Set<Capitra.Domain.Modules.Trs.TrsBankAccount>().AsNoTracking()
                              join b in db.Set<Capitra.Domain.Modules.Trs.TrsBank>() on a.BankId equals b.BankId
                              where accountIds.Contains(a.AccountId)
                              select new { a.AccountId, Label = b.BankCode + " · No. " + a.AccountNo }).ToDictionaryAsync(x => x.AccountId, x => x.Label, ct);
        var rows = txns.Select(t =>
        {
            var mine = sources.Where(s => s.RepaymentTxnId == t.RepaymentTxnId && s.StatusCode is "ACTIVE" or "PENDING").ToList();
            var amount = mine.Sum(x => x.SourceAmount);
            var used = mine.Sum(x => x.AllocatedAmount);
            var cheques = mine.Select(x => x.ChequeNo).OfType<string>().ToList();
            var reference = t.RepaymentMethod == "CHEQUE"
                ? (cheques.Count == 1 ? $"Cheque {cheques[0]}" : $"{cheques.Count} cheques")
                : (t.DepositAccountId is long aid && accounts.TryGetValue(aid, out var label) ? label : t.BankStatementReference ?? t.ExternalReference);
            var counts = t.StatusCode is not ("PENDING_APPROVAL" or "CANCELLED" or "REVERSED");
            return new ColCustomerSourceDto(t.RepaymentTxnId, t.RepaymentNumber, t.RepaymentMethod, reference, t.ValueDate,
                counts ? amount : t.ReceiptAmount, used, counts ? amount - used : null, t.StatusCode);
        }).ToList();

        // the payments made from those sources: factoring claims and consumer finance claims
        var fct = await (from p in db.Set<FctCustomerClaimPayment>().AsNoTracking()
                         join c in db.Set<FctCustomerClaim>() on p.ClaimId equals c.ClaimId
                         join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals t.RepaymentTxnId
                         where c.ClientId == clientId
                         select new ColCustomerPaymentDto(p.PaymentDate, "Factoring claim " + c.ClaimNumber, t.RepaymentNumber, p.PaymentAmount, p.GlTranSetId))
            .ToListAsync(ct);
        var cf = await (from p in db.Set<LndCfClaimPayment>().AsNoTracking()
                        join l in db.Set<LndLoan>() on p.LoanId equals l.LoanId
                        join t in db.Set<ColRepaymentTransaction>() on p.RepaymentTxnId equals (long?)t.RepaymentTxnId
                        where l.ClientId == clientId
                        select new ColCustomerPaymentDto(p.PaymentDate, "Consumer finance " + l.LoanNumber + " · claim", t.RepaymentNumber, p.PaymentAmount, p.GlTranSetId))
            .ToListAsync(ct);
        var payments = fct.Concat(cf).OrderByDescending(x => x.PaymentDate).ToList();

        return new ColCustomerCollectionDto(account?.BalanceAmount ?? 0, account?.CurrencyCode ?? FctCollectionRepaymentService.CurrencyCode, account?.LastMovementDate,
            movements.Where(x => x.Amount > 0).Sum(x => x.Amount), -movements.Where(x => x.Amount < 0).Sum(x => x.Amount), movements, rows, payments);
    }
}
