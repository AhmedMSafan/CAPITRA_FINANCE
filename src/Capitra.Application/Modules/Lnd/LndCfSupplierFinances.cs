using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>A finance bought from the supplier: what we paid it (financed less its commission), when, and the finance's status.</summary>
public sealed record LndCfSupplierFinanceDto(long LoanId, string LoanNumber, string CustomerName, string StatusCode, decimal FinancedAmount, decimal CommissionAmount,
    decimal NetPaidAmount, DateTime? PaidAt, string? GlTranSetId);

/// <summary>What the supplier owes back for a finance cancelled after it was paid, and what it paid back.</summary>
public sealed record LndCfSupplierDueBackDto(long CancellationId, long LoanId, string LoanNumber, DateOnly? CancelledDate, decimal DueAmount, decimal PaidBackAmount);

/// <summary>Customer 360 › Consumer Finance Supplier: the finances paid to it and what it owes back, with the totals.</summary>
public sealed record LndCfSupplierBookDto(IReadOnlyList<LndCfSupplierFinanceDto> Finances, IReadOnlyList<LndCfSupplierDueBackDto> DueBack, decimal PaidTotal,
    decimal CommissionTotal, decimal DueBackLeft);

/// <summary>
/// The supplier's side of consumer finance in Customer 360 (Ahmed, 29 Dec 2026): every finance bought from it and paid (net of commission), and the
/// refunds it owes for finances cancelled after it was paid. Read only; the payments are made in the finance's workflow and Pay Customer Dues.
/// </summary>
public sealed class LndCfSupplierFinances(ICapitraDbContext db)
{
    public async Task<LndCfSupplierBookDto> GetAsync(long clientId, CancellationToken ct)
    {
        var apps = await db.Set<CrmCfSupplierApplication>().AsNoTracking().Where(x => x.ClientId == clientId).Select(x => x.ApplicationId).ToListAsync(ct);
        var rows = await (from l in db.Set<LndLoan>().AsNoTracking()
                          join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                          where l.SupplierApplicationId != null && apps.Contains(l.SupplierApplicationId.Value) && l.SupplierPaymentGlTranSetId != null
                          orderby l.SupplierPaidAt descending
                          select new { l, c.ClientName }).ToListAsync(ct);
        var finances = rows.Select(x =>
        {
            var commission = x.l.SupplierCommissionAmount ?? 0;
            return new LndCfSupplierFinanceDto(x.l.LoanId, x.l.LoanNumber, x.ClientName, x.l.StatusCode, x.l.PrincipalAmount, commission,
                LndCfFinanceRules.SupplierDue(x.l).PayableAmount - commission, x.l.SupplierPaidAt, x.l.SupplierPaymentGlTranSetId);
        }).ToList();
        var dueBack = await (from k in db.Set<LndCfCancellation>().AsNoTracking()
                          join l in db.Set<LndLoan>().AsNoTracking() on k.LoanId equals l.LoanId
                          where k.SupplierClientId == clientId && k.StatusCode == LndCfCancellationService.Approved && k.SupplierRefundAmount > 0
                          orderby k.CancellationId descending
                          select new LndCfSupplierDueBackDto(k.CancellationId, l.LoanId, l.LoanNumber, k.CancelledDate, k.SupplierRefundAmount, k.SupplierRefundPaidAmount))
            .ToListAsync(ct);
        return new(finances, dueBack, finances.Sum(x => x.NetPaidAmount), finances.Sum(x => x.CommissionAmount), dueBack.Sum(x => x.DueAmount - x.PaidBackAmount));
    }
}
