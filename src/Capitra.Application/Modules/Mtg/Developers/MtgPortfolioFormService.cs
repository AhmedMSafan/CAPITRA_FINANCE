using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>A purchased portfolio's details, as FINOVA's Portfolio Details (App 105 page 202).</summary>
public sealed record MtgPortfolioFormDto(string PortfolioNo, DateOnly? RequestDate, long? ProjectId, string CurrencyCode, int? TermMonths, string? Comments,
    decimal? CoveragePct, decimal? MarginPct, decimal? ReservedPct, decimal? PvRate, decimal? LateFeeRate, decimal? AdminExpensePct,
    decimal? LegalFeePerUnit, decimal? ValuationFeePerUnit, int RowVersion);

/// <summary>A portfolio opened to change: its developer and status with its details.</summary>
public sealed record MtgPortfolioEditDto(long PortfolioId, long DeveloperId, string StatusCode, bool HasAccounts, MtgPortfolioFormDto Form);

/// <summary>
/// New purchased portfolios and their drafts (Ahmed, 1 Jan 2027), in place of FINOVA's Portfolio Details (page 202): opened from the Developer
/// Workspace. A new portfolio starts from the New portfolio defaults of Portfolio Purchasing Terms and is changed there per portfolio. Only a
/// draft without accounts is deleted; its developer and project stay once accounts are loaded.
/// </summary>
public sealed class MtgPortfolioFormService(ICapitraDbContext db, MtgPurchasedPortfolioPackage portfolios, ICurrentUser user, IClock clock,
    Wfe.WfeRuntime runtime)
{
    /// <summary>
    /// Starts PURCHASED_PORTFOLIO_WF for the portfolio (FINOVA's Start workflow, page 201): its first task, Loading Excel Data, waits in the Inbox
    /// and the Excel import completes it. Returns the first task.
    /// </summary>
    public async Task<long?> StartWorkflowAsync(long portfolioId, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var portfolio = await db.Set<MtgPurchasedPortfolio>().FirstOrDefaultAsync(p => p.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        if (portfolio.WorkflowInstanceId is not null) return portfolio.WorkflowTaskId;
        var variables = new Dictionary<string, string?>
        {
            ["ENTITY_ID"] = portfolioId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["ENTITY_REF"] = portfolio.PortfolioNo,
            ["ENTITY_TYPE"] = "PURCHASED_PORTFOLIO",
            ["MODULE_CODE"] = "MORTGAGE",
        };
        var instance = await runtime.StartAsync("PURCHASED_PORTFOLIO_WF", portfolio.PortfolioNo, variables, user.UserName ?? string.Empty, ct);
        var task = await db.Set<Domain.Modules.Wfe.WfeTask>()
            .Where(t => t.StepInstance!.WorkflowInstanceId == instance.WorkflowInstanceId && t.TaskStatus == Wfe.WfeRuntime.Open)
            .OrderBy(t => t.TaskId).Select(t => (long?)t.TaskId).FirstOrDefaultAsync(ct);
        portfolio.WorkflowInstanceId = instance.WorkflowInstanceId;
        portfolio.WorkflowTaskId = task;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return task;
    }

    /// <summary>The figures a new portfolio starts from (Portfolio Purchasing Terms).</summary>
    public async Task<MtgPortfolioFormDto> DefaultsAsync(CancellationToken ct)
    {
        var t = await db.Set<AdmProduct>().AsNoTracking().FirstOrDefaultAsync(x => x.ProductCode == AdmProduct.MortgagePortfolioPurchasingCode, ct);
        return new(string.Empty, DateOnly.FromDateTime(clock.UtcNow), null, "EGP", null, null, t?.MppCoveragePct, t?.MppMarginPct, t?.MppReservedAmountPct,
            t?.MppPvRate, t?.MppLateFeeRate, t?.MppAdminExpensePct, t?.MppLegalFeePerUnit, t?.MppValuationFeePerUnit, 0);
    }

    public async Task<MtgPortfolioEditDto> GetAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().SingleOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        var accounts = await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId, ct);
        return new(p.PortfolioId, p.DeveloperId, p.PortfolioStatusCode, accounts, new(p.PortfolioNo, p.RequestDate, p.ProjectId, p.CurrencyCode, p.TermMonths,
            p.Comments, p.CoveragePct, p.MarginPercentage, p.ReservedAmountPercent, p.PvRate, p.LateFeeRate, p.AdminExpensePercent, p.LegalFeePerUnit,
            p.ValuationFeePerUnit, p.RowVersion));
    }

    public async Task<long> CreateAsync(long developerId, MtgPortfolioFormDto dto, CancellationToken ct)
    {
        await CheckAsync(developerId, null, dto, ct);
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var p = await portfolios.CreatePortfolioAsync(developerId, dto.ProjectId!.Value, user.UserName ?? string.Empty, ct);
        p.PortfolioNo = dto.PortfolioNo.Trim();
        p.RequestDate = dto.RequestDate ?? DateOnly.FromDateTime(clock.UtcNow);
        p.ProposedPurchaseValue = 0;
        p.ExpectedReturnAmount = 0;
        p.AdminExpenseAmount = 0;
        p.CurrencyCode = dto.CurrencyCode;
        Figures(dto, p);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return p.PortfolioId;
    }

    public async Task UpdateAsync(long portfolioId, MtgPortfolioFormDto dto, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().SingleOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        if (p.RowVersion != dto.RowVersion) throw new ConflictException("Someone else changed this portfolio. Open it again.");
        await CheckAsync(p.DeveloperId, portfolioId, dto, ct);
        if (p.ProjectId != dto.ProjectId && await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId, ct))
            throw new BusinessRuleException("The project cannot be changed after the portfolio's accounts are loaded.");
        p.PortfolioNo = dto.PortfolioNo.Trim();
        p.ProjectId = dto.ProjectId!.Value;
        p.RequestDate = dto.RequestDate ?? p.RequestDate;
        p.CurrencyCode = dto.CurrencyCode;
        Figures(dto, p);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().SingleOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        if (p.PortfolioStatusCode != "DRAFT") throw new BusinessRuleException("Only a draft portfolio can be deleted.");
        if (await db.Set<MtgPurchasedPortfolioAccount>().AnyAsync(a => a.PortfolioId == portfolioId, ct))
            throw new BusinessRuleException("Remove the portfolio's accounts before deleting it.");
        db.Set<MtgPurchasedPortfolioApproval>().RemoveRange(db.Set<MtgPurchasedPortfolioApproval>().Where(x => x.PortfolioId == portfolioId));
        db.Set<MtgPurchasedPortfolioStatusHist>().RemoveRange(db.Set<MtgPurchasedPortfolioStatusHist>().Where(x => x.PortfolioId == portfolioId));
        db.Set<MtgPurchasedPortfolio>().Remove(p);
        await db.SaveChangesAsync(ct);
    }

    private async Task CheckAsync(long developerId, long? portfolioId, MtgPortfolioFormDto dto, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var no = (dto.PortfolioNo ?? "").Trim();
        if (no.Length == 0) errors["portfolioNo"] = ["Enter the portfolio number."];
#pragma warning disable CA1862 // EF Core translates ToUpper to SQL upper(): the number is unique whatever its case, in the database
        else if (await db.Set<MtgPurchasedPortfolio>().AnyAsync(x => x.PortfolioNo.ToUpper() == no.ToUpper() && x.PortfolioId != portfolioId, ct))
            errors["portfolioNo"] = ["Another portfolio has this number."];
#pragma warning restore CA1862
        var project = dto.ProjectId is null ? null
            : await db.Set<MtgProject>().AsNoTracking().Where(x => x.ProjectId == dto.ProjectId).Select(x => new { x.DeveloperId, x.IsActive }).FirstOrDefaultAsync(ct);
        if (project is null) errors["projectId"] = ["Choose the project."];
        else if (project.DeveloperId != developerId) errors["projectId"] = ["The project is not this developer's."];
        else if (!project.IsActive && portfolioId is null) errors["projectId"] = ["The project takes no new portfolios."];
        foreach (var (key, value) in new[] { ("coveragePct", dto.CoveragePct), ("reservedPct", dto.ReservedPct) })
            if (value is < 0 or > 100) errors[key] = ["Enter 0 to 100."];
        foreach (var (key, value) in new[] { ("pvRate", dto.PvRate), ("lateFeeRate", dto.LateFeeRate), ("marginPct", dto.MarginPct), ("adminExpensePct", dto.AdminExpensePct),
                     ("legalFeePerUnit", dto.LegalFeePerUnit), ("valuationFeePerUnit", dto.ValuationFeePerUnit) })
            if (value is < 0) errors[key] = ["It cannot be negative."];
        if (dto.TermMonths is < 1) errors["termMonths"] = ["Enter 1 or more."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
    }

    private static void Figures(MtgPortfolioFormDto dto, MtgPurchasedPortfolio p)
    {
        p.TermMonths = dto.TermMonths;
        p.Comments = string.IsNullOrWhiteSpace(dto.Comments) ? null : dto.Comments.Trim();
        p.CoveragePct = dto.CoveragePct;
        p.MarginPercentage = dto.MarginPct;
        p.ReservedAmountPercent = dto.ReservedPct ?? 0;
        p.PvRate = dto.PvRate ?? 0;
        p.LateFeeRate = dto.LateFeeRate ?? 0;
        p.AdminExpensePercent = dto.AdminExpensePct;
        p.LegalFeePerUnit = dto.LegalFeePerUnit;
        p.ValuationFeePerUnit = dto.ValuationFeePerUnit;
    }
}
