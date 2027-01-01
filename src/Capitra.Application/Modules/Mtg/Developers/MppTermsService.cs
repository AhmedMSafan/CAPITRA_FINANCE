using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The four rates of the Portfolio Purchasing product, in percent.</summary>
public sealed record MppRatesDto(decimal PvRate, decimal LateFeeRate, decimal ReservedAmountPct, decimal InvestorPaymentPct,
    decimal CoveragePct = 0, decimal MarginPct = 0, decimal AdminExpensePct = 0, decimal LegalFeePerUnit = 0, decimal ValuationFeePerUnit = 0);

/// <summary>Portfolio Purchasing Terms: the rates in force and the new rates waiting for approval.</summary>
public sealed record MppTermsDto(long ProductId, string ProductCode, string ProductName, bool IsActive, MppRatesDto Rates, MppRatesDto? Pending,
    string? PendingReason, string? PendingBy, DateTime? PendingAt, int RowVersion);

public sealed record MppTermsRequestDto(decimal? PvRate, decimal? LateFeeRate, decimal? ReservedAmountPct, decimal? InvestorPaymentPct, string? Reason, int RowVersion,
    decimal? CoveragePct = null, decimal? MarginPct = null, decimal? AdminExpensePct = null, decimal? LegalFeePerUnit = null, decimal? ValuationFeePerUnit = null);

/// <summary>
/// Administration › Mortgage › Portfolio Purchasing Terms (Ahmed, 31 Dec 2026), as Consumer Finance Terms: new rates wait for approval in the
/// Inbox (MPP_TERMS, any admin, not the one who asked) and apply when approved; with the approval off they apply at once.
/// </summary>
public sealed class MppTermsService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, IServiceProvider services)
{
    public const string TermsApproval = "MPP_TERMS";

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private Task<AdmProduct?> ProductAsync(CancellationToken ct) =>
        db.Set<AdmProduct>().FirstOrDefaultAsync(x => x.ProductCode == AdmProduct.MortgagePortfolioPurchasingCode, ct);

    public async Task<MppTermsDto> GetAsync(CancellationToken ct)
    {
        var p = await ProductAsync(ct) ?? throw new NotFoundException($"Create product {AdmProduct.MortgagePortfolioPurchasingCode} in the product catalog first.");
        return ToDto(p);
    }

    private static MppTermsDto ToDto(AdmProduct p) => new(p.ProductId, p.ProductCode, p.ProductNameEn, p.IsActive,
        new(p.MppPvRate, p.MppLateFeeRate, p.MppReservedAmountPct, p.MppInvestorPaymentPct, p.MppCoveragePct, p.MppMarginPct, p.MppAdminExpensePct,
            p.MppLegalFeePerUnit, p.MppValuationFeePerUnit),
        p.MppPendingPvRate is null ? null : new(p.MppPendingPvRate.Value, p.MppPendingLateFeeRate ?? 0, p.MppPendingReservedAmountPct ?? 0, p.MppPendingInvestorPaymentPct ?? 0,
            p.MppPendingCoveragePct ?? p.MppCoveragePct, p.MppPendingMarginPct ?? p.MppMarginPct, p.MppPendingAdminExpensePct ?? p.MppAdminExpensePct,
            p.MppPendingLegalFeePerUnit ?? p.MppLegalFeePerUnit, p.MppPendingValuationFeePerUnit ?? p.MppValuationFeePerUnit),
        p.MppPendingReason, p.MppPendingBy, p.MppPendingAt, p.RowVersion);

    public async Task<MppTermsDto> RequestAsync(MppTermsRequestDto dto, CancellationToken ct)
    {
        var p = await ProductAsync(ct) ?? throw new NotFoundException($"Create product {AdmProduct.MortgagePortfolioPurchasingCode} in the product catalog first.");
        if (dto.RowVersion != p.RowVersion) throw new ConflictException("Someone else changed the terms. Open them again.");
        if (p.MppPendingPvRate is not null) throw new BusinessRuleException("New terms already wait for approval.");
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, label, value) in new[]
                 {
                     ("pvRate", "PV rate", dto.PvRate), ("lateFeeRate", "Late fee rate", dto.LateFeeRate),
                     ("reservedAmountPct", "Reserved amount", dto.ReservedAmountPct), ("investorPaymentPct", "Investor payment", dto.InvestorPaymentPct),
                     ("coveragePct", "Coverage", dto.CoveragePct), ("marginPct", "Margin", dto.MarginPct), ("adminExpensePct", "Admin expense", dto.AdminExpensePct),
                 })
            if (value is null or < 0 or > 100) errors[key] = [$"{label}: enter 0 to 100."];
        foreach (var (key, label, value) in new[] { ("legalFeePerUnit", "Legal fees per unit", dto.LegalFeePerUnit), ("valuationFeePerUnit", "Valuation expense per unit", dto.ValuationFeePerUnit) })
            if (value is null or < 0) errors[key] = [$"{label}: enter 0 or more."];
        if (string.IsNullOrWhiteSpace(dto.Reason)) errors["reason"] = ["Say why."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        p.MppPendingPvRate = dto.PvRate;
        p.MppPendingLateFeeRate = dto.LateFeeRate;
        p.MppPendingReservedAmountPct = dto.ReservedAmountPct;
        p.MppPendingInvestorPaymentPct = dto.InvestorPaymentPct;
        p.MppPendingCoveragePct = dto.CoveragePct;
        p.MppPendingMarginPct = dto.MarginPct;
        p.MppPendingAdminExpensePct = dto.AdminExpensePct;
        p.MppPendingLegalFeePerUnit = dto.LegalFeePerUnit;
        p.MppPendingValuationFeePerUnit = dto.ValuationFeePerUnit;
        p.MppPendingReason = dto.Reason!.Trim();
        p.MppPendingBy = User;
        p.MppPendingAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(TermsApproval, ct))
            await Approvals.RequestAsync(new(TermsApproval, p.ProductId, p.ProductCode, "New Portfolio Purchasing terms", null), ct);
        else await DecideAsync(p.ProductId, true, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToDto(p);
    }

    /// <summary>The Inbox: the new rates apply (approved) or are dropped (rejected).</summary>
    internal async Task DecideAsync(long productId, bool approve, CancellationToken ct)
    {
        var p = await db.Set<AdmProduct>().SingleAsync(x => x.ProductId == productId, ct);
        if (p.MppPendingPvRate is null) throw new BusinessRuleException("No new terms wait for approval.");
        if (approve)
        {
            p.MppPvRate = p.MppPendingPvRate.Value;
            p.MppLateFeeRate = p.MppPendingLateFeeRate ?? p.MppLateFeeRate;
            p.MppReservedAmountPct = p.MppPendingReservedAmountPct ?? p.MppReservedAmountPct;
            p.MppInvestorPaymentPct = p.MppPendingInvestorPaymentPct ?? p.MppInvestorPaymentPct;
            p.MppCoveragePct = p.MppPendingCoveragePct ?? p.MppCoveragePct;
            p.MppMarginPct = p.MppPendingMarginPct ?? p.MppMarginPct;
            p.MppAdminExpensePct = p.MppPendingAdminExpensePct ?? p.MppAdminExpensePct;
            p.MppLegalFeePerUnit = p.MppPendingLegalFeePerUnit ?? p.MppLegalFeePerUnit;
            p.MppValuationFeePerUnit = p.MppPendingValuationFeePerUnit ?? p.MppValuationFeePerUnit;
        }
        p.MppPendingPvRate = null;
        p.MppPendingLateFeeRate = null;
        p.MppPendingReservedAmountPct = null;
        p.MppPendingInvestorPaymentPct = null;
        p.MppPendingCoveragePct = null;
        p.MppPendingMarginPct = null;
        p.MppPendingAdminExpensePct = null;
        p.MppPendingLegalFeePerUnit = null;
        p.MppPendingValuationFeePerUnit = null;
        p.MppPendingReason = null;
        p.MppPendingBy = null;
        p.MppPendingAt = null;
        await db.SaveChangesAsync(ct);
    }

    internal async Task<WfeApprovalDetailDto> DescribeAsync(long productId, CancellationToken ct)
    {
        var p = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == productId, ct);
        static string Amt(decimal? v) => v is { } x ? x.ToString("#,0.00", CultureInfo.InvariantCulture) : "—";
        static string Pct(decimal? v) => v is { } x ? x.ToString("0.######", CultureInfo.InvariantCulture) + "%" : "—";
        return new(
        [
            new("Product", $"{p.ProductCode} · {p.ProductNameEn}"),
            new("PV rate", $"{Pct(p.MppPvRate)} → {Pct(p.MppPendingPvRate)}"),
            new("Late fee rate", $"{Pct(p.MppLateFeeRate)} → {Pct(p.MppPendingLateFeeRate)}"),
            new("Reserved amount", $"{Pct(p.MppReservedAmountPct)} → {Pct(p.MppPendingReservedAmountPct)}"),
            new("Investor payment", $"{Pct(p.MppInvestorPaymentPct)} → {Pct(p.MppPendingInvestorPaymentPct)}"),
            new("Coverage", $"{Pct(p.MppCoveragePct)} → {Pct(p.MppPendingCoveragePct)}"),
            new("Margin", $"{Pct(p.MppMarginPct)} → {Pct(p.MppPendingMarginPct)}"),
            new("Admin expense", $"{Pct(p.MppAdminExpensePct)} → {Pct(p.MppPendingAdminExpensePct)}"),
            new("Legal fees per unit", $"{Amt(p.MppLegalFeePerUnit)} → {Amt(p.MppPendingLegalFeePerUnit)}"),
            new("Valuation expense per unit", $"{Amt(p.MppValuationFeePerUnit)} → {Amt(p.MppPendingValuationFeePerUnit)}"),
            new("Why", p.MppPendingReason ?? "—")
        ], [], "Open the terms", "adm-mpp-terms", new Dictionary<string, string>());
    }
}
