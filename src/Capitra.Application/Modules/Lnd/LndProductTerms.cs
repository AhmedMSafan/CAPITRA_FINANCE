using Capitra.Application.Modules.Crm;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Lnd;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The rules of a Retail Lending product version (design deck, agreed with Ahmed 4 Nov 2026): the choices each field may take,
/// the checks before a version can be approved, and the version in force on a day. Late fees (Ahmed, 4 Nov 2026): no fee while the
/// instalment is paid in full within the grace days; once they pass, the fee is charged from day 1; no cap.
/// </summary>
/// <summary>One changed field of the lending terms: as it was and as it is.</summary>
public sealed record LndTermChangeDto(string Field, string OldValue, string NewValue);

public static class LndProductTerms
{
    public static class BusinessLines
    {
        public const string ConsumerFinance = "CONSUMER_FINANCE";
    }

    /// <summary>
    /// The product's own GL transaction set code (CAP-{code}-...; e.g. CGF for CONSUMER_GOODS_FINANCE, Ahmed, 16 Dec 2026): every product has
    /// its own, so another product of the line gets another code. LND ("Retail Lending") and CFL are no longer used.
    /// </summary>
    public static string TranSetCodeOf(Capitra.Domain.Modules.Adm.AdmProduct product) =>
        string.IsNullOrWhiteSpace(product.GlTranSetCode)
            ? throw new BusinessRuleException($"Product {product.ProductCode} has no GL transaction set code. Set it on the product in Admin > Business Lines.")
            : product.GlTranSetCode.Trim().ToUpperInvariant();

    public static class Statuses
    {
        public const string Draft = "DRAFT";
        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Rejected = "REJECTED";
    }

    /// <summary>The lending business line (Consumer Finance; Microfinance was removed 16 Dec 2026) and its licence (parameter scope).</summary>
    public static readonly IReadOnlyDictionary<string, string> Licences = new Dictionary<string, string>
    {
        [BusinessLines.ConsumerFinance] = LndParameterCatalog.ConsumerFinance,
    };

    /// <summary>The units of "repay every N" (15 Dec 2026); the frequency itself is stored as N_UNIT, see LndSchedule.Every.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> Frequencies = [new("WEEK", "Week"), new("MONTH", "Month"), new("YEAR", "Year")];

    /// <summary>The schedule types (Ahmed, 15 Dec 2026), kept in the interest method field.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> InterestMethods =
        [new("DECLINING", "Equal instalment, declining balance"), new("FLAT", "Equal instalment, equal P & I"),
         new("EQUAL_PRINCIPAL", "Fixed principal + variable interest")];

    /// <summary>Commercial papers (Decree 869/2021 Cl 4.5; 21 Dec 2026): the kind, how many, and the step that waits for them.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> PaperTypes = [new("CHEQUE", "Cheque"), new("PROMISSORY_NOTE", "Promissory note")];

    public static readonly IReadOnlyList<CrmOptionDto> PaperCounts = [new("PER_INSTALMENT", "One per instalment"), new("ONE_FOR_TOTAL", "One for the whole amount")];

    public static readonly IReadOnlyList<CrmOptionDto> PaperSteps =
        [new("CF_DELIVERY", "Delivery (before supplier payment)"), new("CF_SUPPLIER_PAYMENT", "Supplier payment")];

    /// <summary>The units of the early payment window before maturity (15 Dec 2026), stored as N_UNIT.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> WindowUnits = [new("DAY", "Days"), new("MONTH", "Months")];

    public static readonly IReadOnlyList<CrmOptionDto> DayCounts = [new("ACT_365", "Actual / 365"), new("ACT_360", "Actual / 360"), new("THIRTY_360", "30 / 360")];

    /// <summary>Late fee types (Ahmed, 15 Dec 2026): assessed once per late bill, or a yearly rate accrued each night.</summary>
    public static readonly IReadOnlyList<CrmOptionDto> LateFeeTypes =
        [new("NONE", "No late fee"), new("FLAT", "Fixed amount, assessed once"), new("PCT_ONCE", "Percentage, assessed once"), new("PCT_DAILY", "Yearly rate, accrued daily")];

    /// <summary>What a percentage late fee is calculated on (15 Dec 2026).</summary>
    public static readonly IReadOnlyList<CrmOptionDto> LateFeeBases =
        [new("TOTAL_BILL", "Total bill amount"), new("OVERDUE_INSTALMENT", "Unpaid part of the bill"), new("OVERDUE_PRINCIPAL", "Unpaid principal of the bill")];

    /// <summary>The early payment window: N days or months before maturity; null or empty is none.</summary>
    public static (int Count, string Unit)? Window(string? window)
    {
        var parts = (window ?? "").Trim().ToUpperInvariant().Split('_');
        return parts.Length == 2 && int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            && n is >= 0 and <= 999 && parts[1] is "DAY" or "MONTH" ? (n, parts[1]) : null;
    }

    /// <summary>Whether a day is inside the early payment window: N days or months before maturity, up to maturity.</summary>
    public static bool InWindow(string? window, DateOnly maturity, DateOnly day) =>
        Window(window) is { } w && day >= (w.Unit == "DAY" ? maturity.AddDays(-w.Count) : maturity.AddMonths(-w.Count));

    public static string WindowLabel(string? window) => Window(window) is { } w && w.Count > 0
        ? $"{w.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} {(w.Unit == "DAY" ? "days" : "months")} before maturity" : "None";

    /// <summary>What a payment can be applied to, in the agreed default order (Ahmed, 4 Nov 2026).</summary>
    public static readonly IReadOnlyList<CrmOptionDto> PaymentParts =
        [new("LATE_FEE", "Late fee"), new("CHARGES", "Charges"), new("INSURANCE", "Insurance"), new("INTEREST", "Interest"), new("PRINCIPAL", "Principal")];

    /// <summary>What a part prepayment changes (design deck: a product setting).</summary>
    public static readonly IReadOnlyList<CrmOptionDto> PrepaymentRecalcs =
        [new("REDUCE_INSTALMENT", "Lower instalment, same term"), new("REDUCE_TERM", "Shorter term, same instalment")];

    public static string DefaultPaymentOrder => string.Join(",", PaymentParts.Select(x => x.Value));

    public static IReadOnlyList<string> Parts(string? order) =>
        [.. (order ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.ToUpperInvariant())];

    /// <summary>A new version's terms before anything is entered: the agreed payment order and no late fee.</summary>
    public static LndProductVersion Defaults(long productId) => new()
    {
        ProductId = productId, StatusCode = Statuses.Draft,
        RepaymentFrequencyCode = "1_MONTH", InterestMethodCode = "DECLINING", AnnualRatePct = 0, DayCountCode = "ACT_365",
        LateFeeGraceDays = 0, LateFeeTypeCode = "NONE", LateFeeBaseCode = "OVERDUE_INSTALMENT", PaymentOrder = DefaultPaymentOrder,
        // a new product asks for commercial papers (Decree 869/2021 Cl 4.5; 21 Dec 2026): one cheque per instalment, checked at Delivery
        IsPapersRequired = true,
    };

    /// <summary>The checks of the terms themselves, by field. An empty result means the terms can be sent for approval.</summary>
    public static Dictionary<string, string[]> Check(LndProductVersion v)
    {
        var e = new Dictionary<string, string[]>();
        void Add(string field, string error) => e[field] = [.. (e.GetValueOrDefault(field) ?? []), error];
        static bool In(IReadOnlyList<CrmOptionDto> list, string? code) => list.Any(x => x.Value == code);

        if (!LndSchedule.IsFrequency(v.RepaymentFrequencyCode)) Add("repaymentFrequencyCode", "Enter how often the customer pays: every 1 to 99 weeks, months or years.");
        if (!In(InterestMethods, v.InterestMethodCode)) Add("interestMethodCode", "Choose the schedule type.");
        if (v.AnnualRatePct is < 0 or > 100) Add("annualRatePct", "Enter a yearly rate from 0 to 100%.");
        if (!In(DayCounts, v.DayCountCode)) Add("dayCountCode", "Choose the day count.");
        if (v.LateFeeGraceDays is < 0 or > 90) Add("lateFeeGraceDays", "Enter grace days from 0 to 90.");
        if (!In(LateFeeTypes, v.LateFeeTypeCode)) Add("lateFeeTypeCode", "Choose the late fee type.");
        if (v.LateFeeTypeCode == "FLAT" && v.LateFeeFlatAmount is not > 0) Add("lateFeeFlatAmount", "Enter the late fee amount.");
        if (v.LateFeeTypeCode is "PCT_ONCE" or "PCT_DAILY")
        {
            if (v.LateFeeRatePct is not (> 0 and <= 100)) Add("lateFeeRatePct", "Enter the late fee rate, more than 0 and up to 100%.");
            if (!In(LateFeeBases, v.LateFeeBaseCode)) Add("lateFeeBaseCode", "Choose what the late fee is calculated on.");
        }
        var parts = Parts(v.PaymentOrder);
        if (parts.Count != PaymentParts.Count || parts.Distinct().Count() != parts.Count || parts.Any(p => !In(PaymentParts, p)))
            Add("paymentOrder", "The payment order must list late fee, charges, insurance, interest and principal, each once.");
        if (v.PrepaymentFeePct is < 0 or > 100) Add("prepaymentFeePct", "Enter a Pay & reschedule fee from 0 to 100%.");
        if (!string.IsNullOrWhiteSpace(v.EarlyPaymentWindow) && Window(v.EarlyPaymentWindow) is null)
            Add("earlyPaymentWindow", "Enter the early payment window: 0 to 999 days or months.");
        if (v.EarlySettlementFeePct is < 0 or > 100) Add("earlySettlementFeePct", "Enter an early settlement fee from 0 to 100%.");
        if (!In(PaperTypes, v.PaperTypeCode)) Add("paperTypeCode", "Choose the paper type.");
        if (!In(PaperCounts, v.PaperCountCode)) Add("paperCountCode", "Choose how many papers.");
        if (!In(PaperSteps, v.PapersCheckStepCode)) Add("papersCheckStepCode", "Choose the step that waits for the papers.");
        return e;
    }

    /// <summary>
    /// What a change of terms changes (Ahmed, 27 Nov 2026: one set of terms, every change in the audit trail): each field that differs
    /// between the terms before and after, as the screen words them. Nothing before: every field is new.
    /// </summary>
    public static List<LndTermChangeDto> Diff(LndProductVersion? before, LndProductVersion after)
    {
        static string Label(IReadOnlyList<CrmOptionDto> list, string? code) => list.FirstOrDefault(x => x.Value == code)?.Label ?? code ?? "—";
        static string LateFee(LndProductVersion v) => v.LateFeeTypeCode switch
        {
            "NONE" => "No late fee",
            "FLAT" => $"EGP {v.LateFeeFlatAmount:#,0.##} per late instalment",
            "PCT_DAILY" => $"{v.LateFeeRatePct:0.####}% a year, accrued daily, on {Label(LateFeeBases, v.LateFeeBaseCode).ToLowerInvariant()}",
            _ => $"{v.LateFeeRatePct:0.####}% assessed once on {Label(LateFeeBases, v.LateFeeBaseCode).ToLowerInvariant()}",
        };
        static string Order(string? o) => string.Join(" › ", Parts(o).Select(p => Label(PaymentParts, p)));
        static string YesNo(bool b) => b ? "Yes" : "No";
        static string Papers(LndProductVersion v) => !v.IsPapersRequired ? "Not required"
            : $"{Label(PaperTypes, v.PaperTypeCode)}, {Label(PaperCounts, v.PaperCountCode).ToLowerInvariant()}, checked at {Label(PaperSteps, v.PapersCheckStepCode)}"
              + (v.IsPaperReturnOnPayment ? "; handed back when paid" : "") + (v.IsPaperReturnAtClearance ? "; all handed back at clearance" : "");
        var fields = new (string Field, Func<LndProductVersion, string> Of)[]
        {
            ("Repayment", v => LndSchedule.FrequencyLabel(v.RepaymentFrequencyCode)),
            ("Schedule type", v => Label(InterestMethods, v.InterestMethodCode)),
            ("Yearly rate", v => $"{v.AnnualRatePct:0.####}%"),
            ("Day count", v => Label(DayCounts, v.DayCountCode)),
            ("Late fee", LateFee),
            ("Grace days", v => v.LateFeeTypeCode == "NONE" ? "—" : v.LateFeeGraceDays.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Payment order", v => Order(v.PaymentOrder)),
            ("Insurance required", v => YesNo(v.IsInsuranceRequired)),
            ("Pay & reschedule", v => v.IsPrepaymentAllowed ? "Allowed" : "Not allowed"),
            ("Pay & reschedule fee", v => $"{v.PrepaymentFeePct:0.####}%"),
            ("Early settlement fee", v => $"{v.EarlySettlementFeePct:0.####}%"),
            ("Early payment window", v => WindowLabel(v.EarlyPaymentWindow)),
            ("Resale surplus", v => v.ResaleSurplusCode == "INCOME" ? "Kept as our income" : "Returned to the customer"),
            ("Commercial papers", Papers),
        };
        return [.. fields.Select(f => (f.Field, Old: before is null ? "—" : f.Of(before), New: f.Of(after)))
            .Where(x => before is null || x.Old != x.New).Select(x => new LndTermChangeDto(x.Field, x.Old, x.New))];
    }

    /// <summary>The version in force on a day: the approved version with the latest start date on or before it (the highest number on a tie).</summary>
    public static LndProductVersion? InForce(IEnumerable<LndProductVersion> versions, long productId, DateOnly day) =>
        versions.Where(x => x.ProductId == productId && x.StatusCode == Statuses.Approved && x.EffectiveFromDate <= day)
            .OrderByDescending(x => x.EffectiveFromDate).ThenByDescending(x => x.VersionNo).FirstOrDefault();
}
