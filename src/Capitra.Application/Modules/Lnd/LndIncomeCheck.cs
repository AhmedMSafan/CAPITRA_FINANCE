using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

/// <summary>What New Finance needs for the income check: the customer's instalments with us and the limit in force.</summary>
public sealed record LndIncomeCheckDto(decimal OurInstalments, decimal? LimitPct, decimal? MonthlyIncomeAmount = null,
    decimal? OtherLendersInstalmentsAmount = null, DateOnly? IncomeVerifiedDate = null, int VerifyMonths = 6, bool IsVerificationOld = false,
    IReadOnlyList<LndIncomeCheckFinanceDto>? Finances = null, decimal? ThisInstalment = null, string? ThisLoanNumber = null, string? ThisProblem = null);

/// <summary>One of the customer's other finances counted in the DBR (16 Dec 2026): its instalment and, when it runs, the next one due.</summary>
public sealed record LndIncomeCheckFinanceDto(long LoanId, string LoanNumber, string StatusCode, decimal InstallmentAmount, DateOnly? NextDueDate);

/// <summary>
/// FRA income check (Ahmed, 15 Dec 2026): all of a customer's monthly finance instalments (this finance, our other finances and other
/// lenders) cannot be more than LND.MAX_INSTALMENT_INCOME_PCT of the verified monthly income. Entered on New Finance; Credit approval cannot
/// be accepted while it is over. Our other finances are those active or still in their workflow (in approval or approved).
/// </summary>
public sealed class LndIncomeCheck(ICapitraDbContext db, ILndParameters parameters, IClock clock, IModuleSettings settings, LndCfChargesPlanner planner)
{
    /// <summary>
    /// This finance's monthly instalment from its terms now (16 Dec 2026): Credit's term, rate and schedule type, on the finance amount, with
    /// the insurance part when the premium is spread over the bills. Indicative: the schedule is built at Schedule and contract.
    /// </summary>
    public static decimal IndicativeInstalment(LndLoan l, DateOnly today)
    {
        var lines = LndSchedule.Build(l.PrincipalAmount, l.TermMonths, l.RepaymentFrequencyCode, l.InterestMethodCode, l.AnnualRatePct,
            LndSchedule.DefaultFirstDueDate(today, l.RepaymentFrequencyCode));
        if (lines.Count == 0) return 0;
        var insurance = l.IsInsuranceRequired && l.InsuranceTimingCode == LndCfFinanceRules.InsuranceSpread
            ? LndCfFinanceRules.SpreadInsurance(Money.Round(l.InsurancePremiumAmount ?? 0, 2), lines.Count)[0] : 0;
        return Money.Round(lines[0].Total + insurance, 2);
    }

    /// <summary>
    /// Credit approval as Credit changes the values (16 Dec 2026): the DBR with the terms, charges and premium on the screen, nothing saved.
    /// Values that do not pass their checks leave this finance's instalment out (the check on Approve says what is wrong).
    /// </summary>
    public async Task<LndIncomeCheckDto> CreditPreviewAsync(long loanId, LndCfCompleteRequest r, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var dto = await GetAsync(loan.ClientId, loanId, ct);
        try
        {
            var productRate = await db.Set<LndProductVersion>().Where(x => x.ProductVersionId == loan.ProductVersionId).Select(x => x.AnnualRatePct).SingleAsync(ct);
            LndCfFinanceRules.ApplyTerms(loan, r.Terms ?? new LndCfTermsRequest(), productRate, r.RateMarginPct);
            var work = await planner.WorkAsync(loan, r.ChargeTimings, ct, loan.DownPaymentAmount, r.ChargeAmounts);
            // why this finance's instalment cannot be worked out yet (Ahmed, 20 Dec 2026): shown on the DBR box instead of a dash
            if (work.Problem is not null) return dto with { ThisInstalment = null, ThisProblem = work.Problem };
            loan.PrincipalAmount = work.LoanAmount;
            return dto with { ThisInstalment = IndicativeInstalment(loan, LndLoanService.CairoToday(clock)) };
        }
        catch (BusinessValidationException ex)
        {
            return dto with { ThisInstalment = null, ThisProblem = string.Join(" ", ex.Errors.Values.SelectMany(x => x)) };
        }
    }

    private static readonly string[] Counted = [St.Active, St.Approved, St.InApproval];

    /// <summary>The share of income, to one decimal.</summary>
    public static decimal Share(decimal total, decimal income) => income <= 0 ? 0 : Math.Round(total / income * 100, 1, MidpointRounding.AwayFromZero);

    /// <summary>The problem when the instalments are over the limit, else null.</summary>
    public static string? Problem(decimal thisInstalment, decimal ours, decimal others, decimal income, decimal limitPct)
    {
        var total = thisInstalment + ours + others;
        var share = Share(total, income);
        return share <= limitPct ? null
            : $"DBR {share:0.#}% is over the {limitPct:0.##}% limit (FRA): monthly instalments {total:#,0.00} against a verified monthly income of {income:#,0.00}.";
    }

    /// <summary>New Finance: our instalments, the limit, and what the customer record holds (16 Dec 2026), old when verified too long ago.</summary>
    public async Task<LndIncomeCheckDto> GetAsync(long clientId, long? loanId, CancellationToken ct)
    {
        var c = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == clientId)
            .Select(x => new { x.MonthlyIncomeAmount, x.OtherLendersInstalmentsAmount, x.IncomeVerifiedDate }).FirstOrDefaultAsync(ct);
        var months = await settings.IntAsync(ModuleSettingCatalog.Codes.LndIncomeVerifyMonths, ct);
        var old = c?.IncomeVerifiedDate is { } d && d.AddMonths(months) < LndLoanService.CairoToday(clock);
        var finances = await db.Set<LndLoan>().AsNoTracking()
            .Where(x => x.ClientId == clientId && x.LoanId != loanId && Counted.Contains(x.StatusCode))
            .OrderBy(x => x.LoanNumber)
            .Select(x => new LndIncomeCheckFinanceDto(x.LoanId, x.LoanNumber, x.StatusCode, x.InstallmentAmount,
                db.Set<LndInstallment>().Where(i => i.LoanId == x.LoanId && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled)
                    .Min(i => (DateOnly?)i.DueDate)))
            .ToListAsync(ct);
        // at Credit approval (16 Dec 2026): this finance's instalment too
        var self = loanId is null ? null : await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct);
        return new(finances.Sum(x => x.InstallmentAmount), await LimitAsync(ct), c?.MonthlyIncomeAmount, c?.OtherLendersInstalmentsAmount,
            c?.IncomeVerifiedDate, months, old, finances, self is null ? null : IndicativeInstalment(self, LndLoanService.CairoToday(clock)), self?.LoanNumber);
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

    /// <summary>The setting (16 Dec 2026): true stops New Finance and Credit approval over the limit; false warns and continues.</summary>
    public async Task<bool> StopsAsync(CancellationToken ct) =>
        await settings.TextAsync(ModuleSettingCatalog.Codes.LndDbrOverLimit, ct) != "WARN";

    /// <summary>New Finance (16 Dec 2026): the DBR with the figures entered and this finance's indicative instalment; the problem, if over.</summary>
    public async Task<string?> NewFinanceProblemAsync(long clientId, decimal thisInstalment, decimal income, decimal others, CancellationToken ct)
    {
        var limit = await LimitAsync(ct)
            ?? throw new BusinessRuleException("The parameter 'Maximum DBR' has no approved value (CF Line parameters).");
        return Problem(thisInstalment, await OursAsync(clientId, null, ct), others, income, limit);
    }

    /// <summary>
    /// Credit approval: the finance's instalment with the others, against the customer's figures in CRM now (16 Dec 2026: a corrected income
    /// counts at once); the finance keeps the figures the decision used. A finance with no income anywhere is not checked.
    /// </summary>
    public async Task<string?> CreditProblemAsync(LndLoan loan, CancellationToken ct)
    {
        var c = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId)
            .Select(x => new { x.MonthlyIncomeAmount, x.OtherLendersInstalmentsAmount }).FirstOrDefaultAsync(ct);
        if (c?.MonthlyIncomeAmount is { } crmIncome)
        {
            loan.MonthlyIncomeAmount = crmIncome;
            loan.OtherLendersInstalmentsAmount = c.OtherLendersInstalmentsAmount ?? 0;
        }
        if (loan.MonthlyIncomeAmount is not { } income) return null;
        var limit = await LimitAsync(ct)
            ?? throw new BusinessRuleException("The parameter 'Maximum DBR' has no approved value (CF Line parameters).");
        // the instalment from the terms and charges Credit is approving (16 Dec 2026), kept as the finance's indicative instalment
        loan.InstallmentAmount = IndicativeInstalment(loan, LndLoanService.CairoToday(clock));
        return Problem(loan.InstallmentAmount, await OursAsync(loan.ClientId, loan.LoanId, ct), loan.OtherLendersInstalmentsAmount ?? 0, income, limit);
    }
}
