using Capitra.Domain.Common;

namespace Capitra.Domain.Modules.Adm;

/// <summary>ADM_PRODUCTS: the product catalog (FINOVA_FINANCEING ADM_PRODUCTS).</summary>
public class AdmProduct : AuditableEntity
{
    /// <summary>Code of the Mortgage Portfolio Purchasing product, the only one that uses the MPP rates.</summary>
    public const string MortgagePortfolioPurchasingCode = "MTG_PORTFOLIO_PURCHASING";

    public long ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductNameEn { get; set; } = string.Empty;

    public string? ProductNameAr { get; set; }

    public string BusinessLineCode { get; set; } = string.Empty;

    public string ProductTypeCode { get; set; } = string.Empty;

    public string? FactoringModeCode { get; set; }

    /// <summary>
    /// GL_TRAN_SET_CODE: 3 letters, unique, naming the product's GL transaction set IDs CAP-{code}-{year}-{number}
    /// (GL_TRAN_SET_SEQUENCES.MODULE_CODE). Entered once with a new product, which also creates its counter; it never changes.
    /// </summary>
    public string? GlTranSetCode { get; set; }

    /// <summary>With or without recourse; blank when it does not apply.</summary>
    public bool? IsRecourse { get; set; }

    public string? DefaultCurrencyCode { get; set; }

    public DateOnly EffectiveFromDate { get; set; }

    public DateOnly? EffectiveToDate { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// IS_CORE_MODULE (Ahmed, 14 Dec 2026): a record of a core module (Cheques Wallet, Treasury Funding) kept only for its GL rules; it is
    /// no business product and Products by Business Line does not show it.
    /// </summary>
    public bool IsCoreModule { get; set; }

    /// <summary>Mortgage Portfolio Purchasing: PV rate, in percent.</summary>
    public decimal MppPvRate { get; set; }

    /// <summary>Mortgage Portfolio Purchasing: late fee rate, in percent.</summary>
    public decimal MppLateFeeRate { get; set; }

    /// <summary>Mortgage Portfolio Purchasing: reserved amount, in percent.</summary>
    public decimal MppReservedAmountPct { get; set; }

    /// <summary>Mortgage Portfolio Purchasing: investor payment, in percent.</summary>
    public decimal MppInvestorPaymentPct { get; set; }

    // New portfolio defaults (Ahmed, 1 Jan 2027): the figures a new purchased portfolio starts from, changed there per portfolio.
    public decimal MppCoveragePct { get; set; }
    public decimal MppMarginPct { get; set; }
    public decimal MppAdminExpensePct { get; set; }
    public decimal MppLegalFeePerUnit { get; set; }
    public decimal MppValuationFeePerUnit { get; set; }
    public decimal? MppPendingCoveragePct { get; set; }
    public decimal? MppPendingMarginPct { get; set; }
    public decimal? MppPendingAdminExpensePct { get; set; }
    public decimal? MppPendingLegalFeePerUnit { get; set; }
    public decimal? MppPendingValuationFeePerUnit { get; set; }

    // Portfolio Purchasing Terms (Ahmed, 31 Dec 2026): the new terms waiting for approval (MPP_TERMS); they apply when approved.
    public decimal? MppPendingPvRate { get; set; }
    public decimal? MppPendingLateFeeRate { get; set; }
    public decimal? MppPendingReservedAmountPct { get; set; }
    public decimal? MppPendingInvestorPaymentPct { get; set; }
    public string? MppPendingReason { get; set; }
    public string? MppPendingBy { get; set; }
    public DateTime? MppPendingAt { get; set; }
}
