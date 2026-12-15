using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

/// <summary>What New Finance needs for the income check: the customer's instalments with us and the limit in force.</summary>
public sealed record LndIncomeCheckDto(decimal OurInstalments, decimal? LimitPct, decimal? MonthlyIncomeAmount = null,
    decimal? OtherLendersInstalmentsAmount = null, DateOnly? IncomeVerifiedDate = null, int VerifyMonths = 6, bool IsVerificationOld = false);

/// <summary>
/// FRA income check (Ahmed, 15 Dec 2026): all of a customer's monthly finance instalments (this finance, our other finances and other
/// lenders) cannot be more than LND.MAX_INSTALMENT_INCOME_PCT of the verified monthly income. Entered on New Finance; Credit approval cannot
/// be accepted while it is over. Our other finances are those active or still in their workflow (in approval or approved).
/// </summary>
public sealed class LndIncomeCheck(ICapitraDbContext db, ILndParameters parameters, IClock clock, IModuleSettings settings)
{
    private static readonly string[] Counted = [St.Active, St.Approved, St.InApproval];

    /// <summary>The share of income, to one decimal.</summary>
    public static decimal Share(decimal total, decimal income) => income <= 0 ? 0 : Math.Round(total / income * 100, 1, MidpointRounding.AwayFromZero);

    /// <summary>The problem when the instalments are over the limit, else null.</summary>
    public static string? Problem(decimal thisInstalment, decimal ours, decimal others, decimal income, decimal limitPct)
    {
        var total = thisInstalment + ours + others;
        var share = Share(total, income);
        return share <= limitPct ? null
            : $"The customer's monthly instalments ({total:#,0.00}) are {share:0.#}% of the verified monthly income ({income:#,0.00}), over the {limitPct:0.##}% limit (FRA).";
    }

    /// <summary>New Finance: our instalments, the limit, and what the customer record holds (16 Dec 2026), old when verified too long ago.</summary>
    public async Task<LndIncomeCheckDto> GetAsync(long clientId, long? loanId, CancellationToken ct)
    {
        var c = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == clientId)
            .Select(x => new { x.MonthlyIncomeAmount, x.OtherLendersInstalmentsAmount, x.IncomeVerifiedDate }).FirstOrDefaultAsync(ct);
        var months = await settings.IntAsync(ModuleSettingCatalog.Codes.LndIncomeVerifyMonths, ct);
        var old = c?.IncomeVerifiedDate is { } d && d.AddMonths(months) < LndLoanService.CairoToday(clock);
        return new(await OursAsync(clientId, loanId, ct), await LimitAsync(ct), c?.MonthlyIncomeAmount, c?.OtherLendersInstalmentsAmount, c?.IncomeVerifiedDate,
            months, old);
    }

    /// <summary>
    /// New Finance saves the figures it used back to the customer record (16 Dec 2026), verified today: the officer confirmed them for this
    /// finance, so the record's next warning counts from today.
    /// </summary>
    public async Task SaveToCustomerAsync(long clientId, decimal income, decimal others, CancellationToken ct)
    {
        var c = await db.Set<CrmClient>().FirstOrDefaultAsync(x => x.ClientId == clientId, ct);
        if (c is null) return;
        c.MonthlyIncomeAmount = income;
        c.OtherLendersInstalmentsAmount = others;
        c.IncomeVerifiedDate = LndLoanService.CairoToday(clock);
    }

    private Task<decimal> OursAsync(long clientId, long? loanId, CancellationToken ct) =>
        db.Set<LndLoan>().AsNoTracking().Where(x => x.ClientId == clientId && x.LoanId != loanId && Counted.Contains(x.StatusCode))
            .SumAsync(x => x.InstallmentAmount, ct);

    private Task<decimal?> LimitAsync(CancellationToken ct) =>
        parameters.NumberAsync(LndParameterCatalog.Codes.MaxInstalmentIncomePct, LndParameterCatalog.ConsumerFinance, LndLoanService.CairoToday(clock), ct);

    /// <summary>Credit approval: the finance's instalment with the others, against its verified income. A finance entered before the check has none.</summary>
    public async Task<string?> CreditProblemAsync(LndLoan loan, CancellationToken ct)
    {
        if (loan.MonthlyIncomeAmount is not { } income) return null;
        var limit = await LimitAsync(ct)
            ?? throw new BusinessRuleException("The parameter 'Maximum instalments to income' has no approved value (CF Line parameters).");
        return Problem(loan.InstallmentAmount, await OursAsync(loan.ClientId, loan.LoanId, ct), loan.OtherLendersInstalmentsAmount ?? 0, income, limit);
    }
}
