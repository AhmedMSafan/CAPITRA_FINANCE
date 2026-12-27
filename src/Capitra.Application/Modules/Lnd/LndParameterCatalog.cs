using System.Globalization;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Domain.Modules.Lnd;

namespace Capitra.Application.Modules.Lnd;

/// <summary>A licence a Retail Lending value applies to.</summary>
public sealed record LndScopeDefinition(string Code, string Title, string Description, string Icon);

/// <summary>
/// One Retail Lending parameter. Scopes are the licences it applies to. A legal parameter needs the FRA decision it comes from.
/// Suggested is the value found in public summaries of FRA decisions, shown to help the administrator; it is never used until
/// someone enters it and a second user approves it. Source says where the suggestion comes from.
/// </summary>
public sealed record LndParameterDefinition(
    string Code, string Group, string Label, string Help, ModuleSettingType Type, IReadOnlyList<string> Scopes, bool IsLegal,
    decimal? Min = null, decimal? Max = null, string? Unit = null,
    IReadOnlyDictionary<string, string>? Suggested = null, string? Source = null);

/// <summary>
/// Consumer Finance parameters (design deck "Capitra Retail Lending", agreed with Ahmed 4 Nov 2026, decision 6: all legal figures are
/// admin settings). The suggested figures come from press summaries of FRA decisions and must be confirmed by compliance against
/// each decision before they are approved. A product may be stricter than a parameter, never looser.
/// </summary>
public static class LndParameterCatalog
{
    public const string ConsumerFinance = "CF";

    public static class Statuses
    {
        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Rejected = "REJECTED";
        public const string Withdrawn = "WITHDRAWN";
    }

    public static class Codes
    {
        public const string MaxInstalmentIncomePct = "LND.MAX_INSTALMENT_INCOME_PCT";
        public const string CashMaxAmount = "LND.CASH_MAX_AMOUNT";
        public const string CashPortfolioMaxPct = "LND.CASH_PORTFOLIO_MAX_PCT";
        public const string MaxCustomerCapitalPct = "LND.MAX_CUSTOMER_CAPITAL_PCT";
        public const string OtpAtSigning = "LND.OTP_AT_SIGNING";
        public const string OtpAtUse = "LND.OTP_AT_USE";
        public const string InsuranceMaxAge = "LND.INSURANCE_MAX_AGE";
        public const string IscoreMonthlyDays = "LND.ISCORE_MONTHLY_DAYS";
        public const string IscoreValidDays = "LND.ISCORE_VALID_DAYS";
        public const string RegisteredCollectorsOnly = "LND.REGISTERED_COLLECTORS_ONLY";
        public const string NonAccrualDays = "LND.NON_ACCRUAL_DAYS";
        public const string WriteOffDays = "LND.WRITE_OFF_DAYS";
        public const string Bucket1MaxDays = "LND.BUCKET_1_MAX_DAYS";
        public const string Bucket2MaxDays = "LND.BUCKET_2_MAX_DAYS";
        public const string Bucket3MaxDays = "LND.BUCKET_3_MAX_DAYS";
        public const string Bucket4MaxDays = "LND.BUCKET_4_MAX_DAYS";
        public const string Provision1Pct = "LND.PROVISION_BUCKET_1_PCT";
        public const string Provision2Pct = "LND.PROVISION_BUCKET_2_PCT";
        public const string Provision3Pct = "LND.PROVISION_BUCKET_3_PCT";
        public const string Provision4Pct = "LND.PROVISION_BUCKET_4_PCT";
        public const string Provision5Pct = "LND.PROVISION_BUCKET_5_PCT";

        // early payment and what can be financed (Ahmed, 21 Dec 2026; Law 18/2020 Art 1.3 and 10.6, Decree 869/2021 Cl 10, Decree 83/2021)
        public const string EarlyPayCheck = "LND.EARLY_PAY_CHECK";
        public const string EarlyPayFromInstalment = "LND.EARLY_PAY_FROM_INSTALMENT";
        public const string EarlyPayNoticeDays = "LND.EARLY_PAY_NOTICE_DAYS";
        public const string EarlyPayMaxFeePct = "LND.EARLY_PAY_MAX_FEE_PCT";
        public const string MinTermCheck = "LND.MIN_TERM_CHECK";
        public const string MinTermMonths = "LND.MIN_TERM_MONTHS";
        public const string BannedGoods = "LND.BANNED_GOODS";
        public const string BannedGoodsWarning = "LND.BANNED_GOODS_WARNING";
        public const string HardshipAllowed = "LND.HARDSHIP_ALLOWED";
        public const string HardshipMaxDays = "LND.HARDSHIP_MAX_DAYS";
        public const string HardshipStopLateFees = "LND.HARDSHIP_STOP_LATE_FEES";
        public const string HardshipStopCollection = "LND.HARDSHIP_STOP_COLLECTION";
        public const string LateFeeWaiverAllowed = "LND.LATE_FEE_WAIVER_ALLOWED";
        public const string LateFeeWaiverMaxPct = "LND.LATE_FEE_WAIVER_MAX_PCT";
        public const string LateFeeWaiverReason = "LND.LATE_FEE_WAIVER_REASON";
        public const string ProvisionPost = "LND.PROVISION_POST";
        public const string Stage2FromBucket = "LND.STAGE_2_FROM_BUCKET";
        public const string Stage3FromBucket = "LND.STAGE_3_FROM_BUCKET";
        public const string WriteOffFullProvision = "LND.WRITE_OFF_FULL_PROVISION";
        public const string WriteOffBoard = "LND.WRITE_OFF_BOARD";
        public const string WriteOffMemo = "LND.WRITE_OFF_MEMO";
    }

    public static readonly IReadOnlyList<LndScopeDefinition> Scopes =
    [
        new(ConsumerFinance, "Consumer Finance", "Values for the consumer finance licence.", "fa-shopping-cart"),
    ];

    // Microfinance was removed (Ahmed, 16 Dec 2026): Consumer Finance is the only licence
    private static readonly string[] Both = [ConsumerFinance];
    private static readonly string[] CfOnly = [ConsumerFinance];

    private static Dictionary<string, string> Cf(string v) => new() { [ConsumerFinance] = v };
    private static Dictionary<string, string> All(string v) => new() { [ConsumerFinance] = v };

    private const string StageSource = "EAS 47 Financial Instruments: more than 30 days late is the usual sign that credit risk has risen a lot, more than 90 days of credit-impaired.";

    private const string WriteOffSource = "FRA Decree 137/2025 (solvency standards): a write-off needs a board resolution, a credit department memo and a full provision.";

    private const string HardshipSource = "FRA consumer finance guide (2026): customers who fall behind are followed up, and the product's rescheduling conditions are disclosed.";

    private const string Summary = "Public summary, to be confirmed against the decision by compliance";

    /// <summary>Gold and precious metals (FRA circular, September 2026), in English and Arabic.</summary>
    public const string DefaultBannedGoods = "gold, silver, platinum, precious metals, bullion, ذهب, فضة, بلاتين, سبائك";

    public static readonly IReadOnlyList<LndParameterDefinition> Parameters =
    [
        new(Codes.MaxInstalmentIncomePct, "Financing limits", "Maximum DBR",
            "Debt burden ratio: all the customer's instalments, with the new one, cannot be more than this share of verified monthly income.",
            ModuleSettingType.Number, Both, true, 1, 100, "%", Cf("50"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.CashMaxAmount, "Financing limits", "Maximum cash financing per customer",
            "A cash advance cannot be above this amount.",
            ModuleSettingType.Number, CfOnly, true, 1, 100_000_000, "EGP", Cf("50000"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.CashPortfolioMaxPct, "Financing limits", "Maximum cash share of the portfolio",
            "Cash financing cannot be more than this share of the consumer finance portfolio.",
            ModuleSettingType.Number, CfOnly, true, 0, 100, "%", Cf("20"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.MaxCustomerCapitalPct, "Financing limits", "Maximum exposure to one customer",
            "Financing to one customer cannot be more than this share of the company's capital.",
            ModuleSettingType.Number, CfOnly, true, 0, 100, "% of capital", Cf("10"), $"FRA consumer finance guide. {Summary}."),

        new(Codes.OtpAtSigning, "Customer protection", "One-time password at signing",
            "Yes: the customer confirms the contract with a code sent to their own phone line, kept as evidence.",
            ModuleSettingType.YesNo, Both, true, Suggested: All("true"), Source: $"FRA Decision 133 of 2026. {Summary}."),
        new(Codes.OtpAtUse, "Customer protection", "One-time password when the financing is used",
            "Yes: the customer confirms again with a code before the money is paid out or the merchant is settled.",
            ModuleSettingType.YesNo, Both, true, Suggested: All("true"), Source: $"FRA Decision 133 of 2026. {Summary}."),
        new(Codes.InsuranceMaxAge, "Customer protection", "Life and disability cover up to age",
            "The customer must be covered by death and disability insurance up to this age.",
            ModuleSettingType.WholeNumber, Both, true, 18, 100, "years", All("65"), $"FRA Decisions 27 and 28 of 2026. {Summary}."),

        new(Codes.IscoreMonthlyDays, "Credit reporting", "Monthly I-Score file due within",
            "The monthly data file is sent to I-Score within this many days of month end. Live events are sent as they happen.",
            ModuleSettingType.WholeNumber, Both, true, 1, 31, "days", All("5"), $"FRA Decisions 174 and 175 of 2026. {Summary}."),

        new(Codes.IscoreValidDays, "Credit reporting", "iScore inquiry valid for",
            "Credit of a consumer finance needs an iScore inquiry on the customer not older than this.",
            ModuleSettingType.WholeNumber, CfOnly, true, 1, 365, "days", Cf("30"), "Company credit policy (27 Dec 2026). The figure is a suggestion, to be confirmed by credit risk."),

        new(Codes.RegisteredCollectorsOnly, "Collections", "Registered collection firms only",
            "Yes: a collection case can only be given to a firm and collector in the agent registry. Enter it with effective date 22 Jan 2027.",
            ModuleSettingType.YesNo, Both, true, Suggested: All("true"), Source: $"FRA Decision 139 of 2026, from 22 January 2027. {Summary}."),

        new(Codes.NonAccrualDays, "Income recognition", "Stop accruing interest after",
            "From this many days late, interest goes to suspense instead of income, and income already booked moves to suspense.",
            ModuleSettingType.WholeNumber, Both, false, 1, 3650, "days late", null, "Finance policy, to be confirmed with the auditors."),
        new(Codes.WriteOffDays, "Income recognition", "Propose write-off after",
            "From this many days late, end of day lists the loan for a write-off decision through Workflow.",
            ModuleSettingType.WholeNumber, Both, false, 1, 3650, "days late", null, "Finance policy, to be confirmed with the auditors."),

        new(Codes.Bucket1MaxDays, "Provisions", "Bucket 1 ends at",
            "Bucket 1 is from 0 to this many days late.", ModuleSettingType.WholeNumber, Both, true, 0, 3650, "days late", Cf("30"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Bucket2MaxDays, "Provisions", "Bucket 2 ends at",
            "Bucket 2 runs from the day after bucket 1 to this many days late.", ModuleSettingType.WholeNumber, Both, true, 1, 3650, "days late", Cf("90"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Bucket3MaxDays, "Provisions", "Bucket 3 ends at",
            "", ModuleSettingType.WholeNumber, Both, true, 1, 3650, "days late", Cf("120"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Bucket4MaxDays, "Provisions", "Bucket 4 ends at",
            "Bucket 5 is everything later.", ModuleSettingType.WholeNumber, Both, true, 1, 3650, "days late", Cf("180"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Provision1Pct, "Provisions", "Provision rate, bucket 1",
            "Share of the balance provided for while the loan is in this bucket.", ModuleSettingType.Number, Both, true, 0, 100, "%", Cf("1"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Provision2Pct, "Provisions", "Provision rate, bucket 2",
            "", ModuleSettingType.Number, Both, true, 0, 100, "%", Cf("10"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Provision3Pct, "Provisions", "Provision rate, bucket 3",
            "", ModuleSettingType.Number, Both, true, 0, 100, "%", Cf("30"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Provision4Pct, "Provisions", "Provision rate, bucket 4",
            "", ModuleSettingType.Number, Both, true, 0, 100, "%", Cf("50"), $"FRA consumer finance guide. {Summary}."),
        new(Codes.Provision5Pct, "Provisions", "Provision rate, bucket 5",
            "", ModuleSettingType.Number, Both, true, 0, 100, "%", Cf("100"), $"FRA consumer finance guide. {Summary}."),

        new(Codes.EarlyPayCheck, "Early payment", "Check the early payment rules",
            "Yes: Pay off and Pay and reschedule are stopped before the instalment below, or until the written notice days have passed.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: "Law 18/2020 Art 10.6; Decree 869/2021 Cl 10."),
        new(Codes.EarlyPayFromInstalment, "Early payment", "Early payment allowed from instalment",
            "Paying early is allowed once the finance has reached this instalment.",
            ModuleSettingType.WholeNumber, CfOnly, true, 1, 120, "instalment", Cf("2"), "Decree 869/2021 Cl 10."),
        new(Codes.EarlyPayNoticeDays, "Early payment", "Written notice before paying",
            "The customer's written notice is recorded on the finance; paying early is allowed this many days after it. 0: no notice needed.",
            ModuleSettingType.WholeNumber, CfOnly, true, 0, 365, "days", Cf("30"), "Decree 869/2021 Cl 10."),
        new(Codes.EarlyPayMaxFeePct, "Early payment", "Maximum early payment fee",
            "A product's prepayment and early settlement fees, as a share of the principal paid early, cannot be above this.",
            ModuleSettingType.Number, CfOnly, true, 0, 100, "%", Cf("2"), "Decree 869/2021 Cl 10. The figure is a sample, to be confirmed by compliance."),
        new(Codes.MinTermCheck, "What can be financed", "Check the minimum term",
            "Yes: New Finance and Credit approval stop a term shorter than the minimum.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: "Law 18/2020 Art 1.3."),
        new(Codes.MinTermMonths, "What can be financed", "Minimum term",
            "", ModuleSettingType.WholeNumber, CfOnly, true, 1, 120, "months", Cf("6"), "Law 18/2020 Art 1.3."),
        new(Codes.BannedGoodsWarning, "What can be financed", "Warn when the item mentions a banned good",
            "Yes: New Finance and Credit approval warn when the item's description or brand holds a word of the banned goods list; the user confirms to continue, and the confirmation is kept in the finance's history.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: "Decree 83/2021; FRA circular of September 2026."),
        new(Codes.BannedGoods, "What can be financed", "Banned goods",
            "What can be financed is the Consumer Finance Goods Categories list; a category whose name holds one of these words is flagged there, and an item that mentions one is warned about (22 Dec 2026).",
            ModuleSettingType.Text, CfOnly, true, Suggested: Cf(DefaultBannedGoods), Source: "Decree 83/2021; FRA circular of September 2026."),

        // provisioning and the write-off conditions (Ahmed, 22 Dec 2026)
        new(Codes.ProvisionPost, "Provisions", "Post the provision to GL",
            "Yes: the month-end provisioning posts the change of each finance's provision (rule LND_PROVISION). No: it is worked out and shown on the Provisions report only, for the accountants to book.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: StageSource),
        // the stages come from the provision table: the bucket each stage starts at (Ahmed, 23 Dec 2026)
        new(Codes.Stage2FromBucket, "Provisions", "Stage 2 starts at bucket",
            "A finance in this bucket or a later one is in stage 2 (credit risk risen a lot), up to stage 3. For reports only; the rate comes from its bucket.",
            ModuleSettingType.WholeNumber, CfOnly, true, 2, 5, "bucket", Cf("2"), StageSource),
        new(Codes.Stage3FromBucket, "Provisions", "Stage 3 starts at bucket",
            "A finance in this bucket or a later one is in stage 3 (credit-impaired). For reports only; the rate comes from its bucket.",
            ModuleSettingType.WholeNumber, CfOnly, true, 2, 5, "bucket", Cf("3"), StageSource),
        new(Codes.WriteOffFullProvision, "Write-off", "Full provision before write-off",
            "Yes: a finance is written off only once its provision covers all of its principal and unpaid income taken.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: WriteOffSource),
        new(Codes.WriteOffBoard, "Write-off", "Board resolution required",
            "Yes: the write-off request gives the board resolution's number, date and signed copy.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: WriteOffSource),
        new(Codes.WriteOffMemo, "Write-off", "Credit department memo required",
            "Yes: the write-off request carries the credit department's memo: the finance, what is owed, the collection done and why.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: WriteOffSource),

        // hardship and the late fee waiver (Ahmed, 22 Dec 2026)
        new(Codes.HardshipAllowed, "Hardship", "Hardship cases allowed",
            "Yes: an active finance's page offers Hardship; a case is opened once approved in the Inbox.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: HardshipSource),
        new(Codes.HardshipMaxDays, "Hardship", "Longest hardship case",
            "From its start date to its end date, both counted.",
            ModuleSettingType.WholeNumber, CfOnly, true, 1, 365, "days", Cf("90"), HardshipSource + " The figure is a suggestion, to be confirmed by compliance."),
        new(Codes.HardshipStopLateFees, "Hardship", "Stop late fees by default",
            "The Stop late fees switch of a new case starts on (Yes) or off (No). While it is on, End of Day charges no new late fees on the finance.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: HardshipSource),
        new(Codes.HardshipStopCollection, "Hardship", "Stop reminders and legal steps",
            "Yes: while a case is open, no automatic reminders are sent and no new legal step, legal fee or repossession is started on the finance.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: HardshipSource),
        new(Codes.LateFeeWaiverAllowed, "Late fee waiver", "Late fee waiver allowed",
            "Yes: Pay Customer Dues offers Waive late fees; the waiver is done once approved in the Inbox.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: HardshipSource),
        new(Codes.LateFeeWaiverMaxPct, "Late fee waiver", "Most that can be waived",
            "A share of the late fees due on the finance when the waiver is asked for.",
            ModuleSettingType.Number, CfOnly, true, 0, 100, "%", Cf("100"), HardshipSource + " The figure is a suggestion, to be confirmed by compliance."),
        new(Codes.LateFeeWaiverReason, "Late fee waiver", "Reason required",
            "Yes: a waiver is asked for only with its reason.",
            ModuleSettingType.YesNo, CfOnly, true, Suggested: Cf("true"), Source: HardshipSource),
    ];

    public static LndParameterDefinition? Find(string? code) =>
        Parameters.FirstOrDefault(x => x.Code == code?.Trim().ToUpperInvariant());

    public static LndScopeDefinition? FindScope(string? code) =>
        Scopes.FirstOrDefault(x => x.Code == code?.Trim().ToUpperInvariant());

    /// <summary>The value in its stored form, or the reason it is not valid. The rules are those of Module Settings.</summary>
    public static (string? Value, string? Error) Normalize(LndParameterDefinition d, string? raw) =>
        ModuleSettingCatalog.Normalize(new ModuleSettingDefinition("LND", d.Code, d.Group, d.Label, d.Help, d.Type, "", d.Min, d.Max, d.Unit), raw);

    /// <summary>The value in words, as the page and the history show it.</summary>
    public static string Display(LndParameterDefinition d, string? value) => value is null ? "" : d.Type switch
    {
        ModuleSettingType.YesNo => value == "true" ? "Yes" : "No",
        ModuleSettingType.Text => value,
        _ when d.Unit is null => value,
        _ when d.Unit == "%" => $"{value}%",
        _ when d.Unit == "EGP" && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var m) =>
            $"EGP {m.ToString("#,0.##", CultureInfo.InvariantCulture)}",
        _ => $"{value} {d.Unit}",
    };

    /// <summary>
    /// The value in force on a day: the approved value with the latest effective date on or before that day; when two share the date,
    /// the one approved last. Pending, rejected and withdrawn values are never used.
    /// </summary>
    public static LndParameterValue? InForce(IEnumerable<LndParameterValue> rows, string code, string scope, DateOnly day) =>
        rows.Where(x => x.ParameterCode == code && x.ScopeCode == scope && x.StatusCode == Statuses.Approved && x.EffectiveFromDate <= day)
            .OrderByDescending(x => x.EffectiveFromDate).ThenByDescending(x => x.DecidedAt).ThenByDescending(x => x.ParameterValueId)
            .FirstOrDefault();

    /// <summary>The next approved value that starts after the day, if one is already set.</summary>
    public static LndParameterValue? Next(IEnumerable<LndParameterValue> rows, string code, string scope, DateOnly day) =>
        rows.Where(x => x.ParameterCode == code && x.ScopeCode == scope && x.StatusCode == Statuses.Approved && x.EffectiveFromDate > day)
            .OrderBy(x => x.EffectiveFromDate).ThenByDescending(x => x.DecidedAt).ThenByDescending(x => x.ParameterValueId)
            .FirstOrDefault();

    /// <summary>
    /// The go-live check for a licence on a day: each parameter of the licence with no approved value in force, and each pair of values
    /// that do not fit together (buckets must rise, the group minimum cannot pass the maximum). An empty list means the licence can lend.
    /// </summary>
    public static IReadOnlyList<string> Problems(IReadOnlyCollection<LndParameterValue> rows, string scope, DateOnly day)
    {
        var problems = new List<string>();
        var values = new Dictionary<string, decimal>();
        foreach (var d in Parameters.Where(x => x.Scopes.Contains(scope)))
        {
            var v = InForce(rows, d.Code, scope, day);
            if (v is null) problems.Add($"{d.Label}: no approved value.");
            else if (d.Type is ModuleSettingType.WholeNumber or ModuleSettingType.Number)
                values[d.Code] = decimal.Parse(v.ValueText, NumberStyles.Number, CultureInfo.InvariantCulture);
        }

        string[] buckets = [Codes.Bucket1MaxDays, Codes.Bucket2MaxDays, Codes.Bucket3MaxDays, Codes.Bucket4MaxDays];
        for (var i = 1; i < buckets.Length; i++)
            if (values.TryGetValue(buckets[i - 1], out var low) && values.TryGetValue(buckets[i], out var high) && high <= low)
                problems.Add($"Bucket {i + 1} must end later than bucket {i}.");
        if (values.TryGetValue(Codes.NonAccrualDays, out var stop) && values.TryGetValue(Codes.WriteOffDays, out var writeOff) && writeOff < stop)
            problems.Add("Write-off cannot be proposed before interest stops accruing.");
        return problems;
    }
}
