using System.Globalization;
using Capitra.Application.Common;
using Capitra.Application.Modules.Crm;

namespace Capitra.Application.Modules.Adm.Settings;

/// <summary>The kind of value: yes / no, a whole number, a number with decimals, or one of a list.</summary>
public enum ModuleSettingType
{
    YesNo,
    WholeNumber,
    Number,
    Choice,

    /// <summary>A list of words, separated by commas (CF Line parameters: the banned goods, 21 Dec 2026).</summary>
    Text,
}

/// <summary>
/// One setting of Administration > Module Settings. ShownWhen names a yes/no setting of the same module: the setting is shown, and
/// used, only while that one is Yes (the waiting days only matter when there is a waiting period).
/// </summary>
public sealed record ModuleSettingDefinition(
    string ModuleCode, string Code, string Group, string Label, string Help, ModuleSettingType Type, string Default,
    decimal? Min = null, decimal? Max = null, string? Unit = null, IReadOnlyList<CrmOptionDto>? Choices = null, string? ShownWhen = null,
    string? Source = null);

public sealed record ModuleDefinition(string Code, string Title, string Description, string Icon);

/// <summary>
/// The module settings (Ahmed, 7 Nov 2026: the fixed rules of CRM, Treasury and Factoring become settings an administrator can change;
/// each change needs a second user's approval). Defaults are the rules as they were before, so nothing changes until a setting is changed.
/// </summary>
public static class ModuleSettingCatalog
{
    public static class Codes
    {
        public const string CrmBankAccountWaiting = "CRM.BANK_ACCOUNT_WAITING";
        public const string LndConsentsBeforeCredit = "LND.CONSENTS_BEFORE_CREDIT";
        public const string CrmIscoreMode = "CRM.ISCORE_MODE";
        public const string CrmIscoreValidDays = "CRM.ISCORE_VALID_DAYS";
        public const string CrmComplaintDecideDays = "CRM.COMPLAINT_DECIDE_DAYS";
        public const string LndIscoreBeforeCredit = "LND.ISCORE_BEFORE_CREDIT";
        public const string CrmBankAccountWaitingDays = "CRM.BANK_ACCOUNT_WAITING_DAYS";
        public const string CrmKycExpiryWarningDays = "CRM.KYC_EXPIRY_WARNING_DAYS";
        public const string CrmReviewMonthsLow = "CRM.REVIEW_MONTHS_LOW";
        public const string CrmReviewMonthsMedium = "CRM.REVIEW_MONTHS_MEDIUM";
        public const string CrmReviewMonthsHigh = "CRM.REVIEW_MONTHS_HIGH";

        public const string TrsSuggestOrder = "TRS.SUGGEST_ORDER";

        // the company profile's checks (Ahmed, 21 Dec 2026): each a switch with its figure
        public const string FinCheckPaidCapital = "FIN.CHECK_PAID_CAPITAL";
        public const string FinMinPaidCapital = "FIN.MIN_PAID_CAPITAL";
        public const string FinCheckLegalPersons = "FIN.CHECK_LEGAL_PERSONS";
        public const string FinMinLegalPersonsPct = "FIN.MIN_LEGAL_PERSONS_PCT";
        public const string FinCheckFinInstitutions = "FIN.CHECK_FIN_INSTITUTIONS";
        public const string FinMinFinInstitutionsPct = "FIN.MIN_FIN_INSTITUTIONS_PCT";
        public const string FinCheckBoardWomen = "FIN.CHECK_BOARD_WOMEN";
        public const string FinMinBoardWomenPct = "FIN.MIN_BOARD_WOMEN_PCT";
        public const string FinCheckOwnerFra = "FIN.CHECK_OWNER_FRA";
        public const string FinOwnerNoticePct = "FIN.OWNER_NOTICE_PCT";
        public const string FinOwnerApprovalPct = "FIN.OWNER_APPROVAL_PCT";
        public const string FinCheckScreening = "FIN.CHECK_SCREENING";

        public const string FctMinAdvancePct = "FCT.MIN_ADVANCE_PCT";
        public const string FctMultipleOpenOffers = "FCT.MULTIPLE_OPEN_OFFERS";

        public const string LndCfSegregation = "LND.CF_SEGREGATION";
        public const string LndCfDownPaymentProof = "LND.CF_DOWN_PAYMENT_PROOF";
        public const string LndClearancePapersBack = "LND.CLEARANCE_PAPERS_BACK";
        public const string LndCfMinAge = "LND.CF_MIN_AGE";
        public const string LndCfMaxAgeAtEnd = "LND.CF_MAX_AGE_AT_END";
        public const string LndCfBlockOverdue = "LND.CF_BLOCK_OVERDUE";
        public const string LndCfWaitForClaim = "LND.CF_WAIT_FOR_CLAIM";
        public const string LndCfDefaultSource = "LND.CF_DEFAULT_SOURCE";
        public const string LndReturnedChequeCharge = "LND.RETURNED_CHEQUE_CHARGE";
        public const string LndIncomeVerifyMonths = "LND.INCOME_VERIFY_MONTHS";
        public const string LndDbrOverLimit = "LND.DBR_OVER_LIMIT";
        public const string LndColCallFromHour = "LND.COL_CALL_FROM_HOUR";
        public const string LndColCallToHour = "LND.COL_CALL_TO_HOUR";
        public const string LndColMaxCallsDay = "LND.COL_MAX_CALLS_DAY";
        public const string LndColMaxContactsWeek = "LND.COL_MAX_CONTACTS_WEEK";
        public const string LndColRemindDays = "LND.COL_REMIND_DAYS";
        public const string LndReturnedChequeRecover = "LND.RETURNED_CHEQUE_RECOVER";

        public const string GlAutoOpenPeriod = "GL.AUTO_OPEN_PERIOD";

        // Purchased Portfolio (Ahmed, 31 Dec 2026): what a developer's limit counts
        public const string MppDeveloperLimitBasis = "MPP.DEVELOPER_LIMIT_BASIS";

        public const string EodHolidayInterest = "EOD.HOLIDAY_INTEREST";
        public const string EodHolidayPosting = "EOD.HOLIDAY_POSTING";

        public const string ColProofOfPayment = "COL.PROOF_OF_PAYMENT";
        public const string ColAutoRemindDueSoon = "COL.AUTO_REMIND_DUE_SOON";
        public const string ColAutoRemindOverdue = "COL.AUTO_REMIND_OVERDUE";
        public const string ColAutoRemindRepeatDays = "COL.AUTO_REMIND_REPEAT_DAYS";
        public const string ColAutoRemindStopDays = "COL.AUTO_REMIND_STOP_DAYS";
        public const string ColAssignMoveOnChange = "COL.ASSIGN_MOVE_ON_CHANGE";
    }

    public static readonly IReadOnlyList<ModuleDefinition> Modules =
    [
        new("CRM", "CRM", "Customer compliance, bank accounts and reviews.", "fa-users"),
        new("FIN", "Company", "The checks of the company profile: capital, owners, board and screening.", "fa-building"),
        new("TRS", "Treasury", "The source of funds; who approves limits, tranches, bank rules and postings (Approvals).", "fa-university"),
        new("FCT", "Factoring", "The pricing calculator and the client's offers.", "fa-file-text-o"),
        new("LND", "Consumer finance", "Who may take a finance, who may approve and pay it, and the down payment proof.", "fa-shopping-cart"),
        new("COL", "Collection", "Bank transfers, returned cheques, the rules for contacting customers and the automatic reminders.", "fa-money"),
        new("CHW", "Cheques Wallet", "The settings of the clients' cheques in custody (none yet).", "fa-folder-open-o"),
        new("GL", "General ledger", "How accounting periods open.", "fa-book"),
        new("EOD", "End of Day", "How the night batch covers weekends and holidays.", "fa-moon-o"),
        new("MPP", "Mortgage", "The settings of the whole mortgage line: what a developer's limit counts, the approvals and the reference lists.", "fa-building-o"),
    ];

    public static readonly IReadOnlyList<ModuleSettingDefinition> All =
    [
        // "Bank transfer needs a second user's approval" moved to Collection Settings > Approvals (the Inbox, 20 Dec 2026)
        new("COL", Codes.ColProofOfPayment, "Bank transfers", "Proof of payment is required",
            "Yes: a transfer cannot be saved without the deposit slip or bank advice.",
            ModuleSettingType.YesNo, "true"),
        // returned cheques (Ahmed, 15 Dec 2026; moved to Collection Settings 16 Dec 2026): the bank's charge is ours; the customer may be asked to pay it back
        new("COL", Codes.LndReturnedChequeCharge, "Returned cheques", "Returned cheque charge",
            "The bank's charge for a cheque that comes back bounced or rejected, booked as our bank charge when the result is applied. 0: no charge.",
            ModuleSettingType.Number, "50", 0, 100000, "EGP"),
        new("COL", Codes.LndReturnedChequeRecover, "Returned cheques", "Recover the returned cheque charge from the customer",
            "Yes: the charge is also a due of the customer in Pay Customer Dues. No: it stays our expense.",
            ModuleSettingType.YesNo, "true"),
        // contacting customers (Ahmed, 16 Dec 2026, consumer protection; moved to Collection Settings the same day): a contact outside them is refused
        new("COL", Codes.LndColCallFromHour, "Contacting customers", "Calls allowed from",
            "The first hour of the day a customer may be called or visited (Cairo time).", ModuleSettingType.WholeNumber, "9", 0, 23, "o'clock"),
        new("COL", Codes.LndColCallToHour, "Contacting customers", "Calls allowed until",
            "Calls and visits must end before this hour (Cairo time).", ModuleSettingType.WholeNumber, "21", 1, 24, "o'clock"),
        new("COL", Codes.LndColMaxCallsDay, "Contacting customers", "Calls a day per customer",
            "The most calls to one customer in a day.", ModuleSettingType.WholeNumber, "3", 1, 20, "calls"),
        new("COL", Codes.LndColMaxContactsWeek, "Contacting customers", "Contacts a week per customer",
            "The most contacts with one customer in 7 days (calls, SMS, WhatsApp and visits; letters are not counted).",
            ModuleSettingType.WholeNumber, "10", 1, 50, "contacts"),
        new("COL", Codes.LndColRemindDays, "Contacting customers", "Remind before the instalment date",
            "The customer is shown on the Collections Worklist (Due soon) this many days before the instalment date, to be "
            + "reminded. 0: only overdue finances are shown.", ModuleSettingType.WholeNumber, "3", 0, 30, "days"),
        // automatic email reminders by End of Day (Ahmed, 17 Dec 2026, Preview 12)
        new("COL", Codes.ColAutoRemindDueSoon, "Automatic reminders (email)", "Email a reminder before the instalment date",
            "Sent by End of Day to customers whose instalment is Due soon (the \"Remind before the instalment date\" days). Customers with no email in "
            + "CRM are skipped.", ModuleSettingType.YesNo, "true"),
        new("COL", Codes.ColAutoRemindOverdue, "Automatic reminders (email)", "Email a reminder when a bill is overdue",
            "Sent by End of Day the day after the due date.", ModuleSettingType.YesNo, "true"),
        new("COL", Codes.ColAutoRemindRepeatDays, "Automatic reminders (email)", "Repeat the overdue reminder every",
            "Days between two overdue reminders while the finance stays late. 0: once only.", ModuleSettingType.WholeNumber, "7", 0, 60, "days"),
        new("COL", Codes.ColAutoRemindStopDays, "Automatic reminders (email)", "Stop automatic reminders after",
            "Days late after which only collectors contact the customer (and none once the finance is in legal).",
            ModuleSettingType.WholeNumber, "60", 1, 365, "days late"),
        // automatic assignment (Collections Phase 3 A, Ahmed, 18 Dec 2026)
        new("COL", Codes.ColAssignMoveOnChange, "Automatic assignment", "Move a finance when its conditions change",
            "Yes: a finance the rules assigned moves to another rule's collectors when it matches that rule later (more days late, a larger amount). "
            + "No: it stays with its collector and a supervisor moves it by hand. Finances assigned by hand are never moved.",
            ModuleSettingType.YesNo, "true"),
        new("EOD", Codes.EodHolidayInterest, "Weekends and holidays", "Interest of weekends and holidays",
            "The business day that accrues the interest and fees of the days the business is closed. Days of the next month are always accrued in that month.",
            ModuleSettingType.Choice, "BEFORE",
            Choices: [new("BEFORE", "On the last business day before (Thursday accrues Thu, Fri and Sat)"),
                new("AFTER", "On the first business day after (Sunday accrues Fri, Sat and Sun)")]),
        new("EOD", Codes.EodHolidayPosting, "Weekends and holidays", "Postings on weekends and holidays",
            "Stopped: on a weekend or holiday nobody can save, approve or post anything that posts to the GL. Allowed: postings go through, dated with the business date (the next business day), as T24.",
            ModuleSettingType.Choice, "BLOCKED",
            Choices: [new("BLOCKED", "Stopped"), new("ALLOWED", "Allowed, dated the next business day")]),
        new("GL", Codes.GlAutoOpenPeriod, "Accounting periods", "The current month opens by itself",
            "Yes: a month not opened yet opens by itself with the first payment, receipt or journal dated in it while it is the current month. Closing stays manual. No: someone must open each month on the Accounting periods page.",
            ModuleSettingType.YesNo, "true"),

        new("CRM", Codes.CrmKycExpiryWarningDays, "Compliance", "Warn before KYC expires",
            "A customer whose KYC expires within this many days shows Due for review.",
            ModuleSettingType.WholeNumber, "30", 0, 365, "days"),
        new("CRM", Codes.CrmReviewMonthsLow, "Compliance", "Review cycle, low risk",
            "When a compliance profile is verified without a next review date, the next review is set this many months ahead.",
            ModuleSettingType.WholeNumber, "36", 1, 120, "months"),
        new("CRM", Codes.CrmReviewMonthsMedium, "Compliance", "Review cycle, medium risk",
            "Also used when the customer has no risk grade.",
            ModuleSettingType.WholeNumber, "24", 1, 120, "months"),
        new("CRM", Codes.CrmReviewMonthsHigh, "Compliance", "Review cycle, high risk", "",
            ModuleSettingType.WholeNumber, "12", 1, 120, "months"),
        new("CRM", Codes.CrmBankAccountWaiting, "Bank accounts", "Wait after a bank account change",
            "Yes: a new or changed bank account cannot be paid until the waiting days have passed, even once verified.",
            ModuleSettingType.YesNo, "true"),
        new("CRM", Codes.CrmBankAccountWaitingDays, "Bank accounts", "Waiting days",
            "How many days after the last change the account can be paid.",
            ModuleSettingType.WholeNumber, "2", 1, 90, "days", ShownWhen: Codes.CrmBankAccountWaiting),

        // the company profile's checks (Ahmed, 21 Dec 2026): Law 18/2020 Art 9 and Decree 53/2018; each shows on the Checks tab
        new("FIN", Codes.FinCheckPaidCapital, "Capital", "Check the paid capital",
            "Yes: the Checks tab warns when the paid capital is below the minimum.", ModuleSettingType.YesNo, "true"),
        new("FIN", Codes.FinMinPaidCapital, "Capital", "Minimum paid capital", "",
            ModuleSettingType.Number, "75000000", 0, 100_000_000_000, "EGP", ShownWhen: Codes.FinCheckPaidCapital,
            Source: "Law 18/2020 Art 9 (at least EGP 10 million); FRA Decision 56/2020 Art 2, amended by Decision 94/2023 (EGP 75 million, in cash)"),
        new("FIN", Codes.FinCheckLegalPersons, "Owners", "Check the legal persons' share",
            "Yes: the Checks tab warns when companies and financial institutions own less than the minimum.", ModuleSettingType.YesNo, "true"),
        new("FIN", Codes.FinMinLegalPersonsPct, "Owners", "Legal persons own at least", "",
            ModuleSettingType.Number, "50", 0, 100, "%", ShownWhen: Codes.FinCheckLegalPersons, Source: "Law 18/2020 Art 9"),
        new("FIN", Codes.FinCheckFinInstitutions, "Owners", "Check the financial institutions' share",
            "Yes: the Checks tab warns when financial institutions own less than the minimum.", ModuleSettingType.YesNo, "true"),
        new("FIN", Codes.FinMinFinInstitutionsPct, "Owners", "Financial institutions own at least", "",
            ModuleSettingType.Number, "25", 0, 100, "%", ShownWhen: Codes.FinCheckFinInstitutions, Source: "Law 18/2020 Art 9"),
        new("FIN", Codes.FinCheckOwnerFra, "Owners", "Check the FRA notice and approval of stakes",
            "Yes: the Checks tab warns when an owner at the notice share has no FRA notice, or at the approval share has no FRA approval.",
            ModuleSettingType.YesNo, "true"),
        new("FIN", Codes.FinOwnerNoticePct, "Owners", "FRA notice from", "A stake from this share needs the FRA told.",
            ModuleSettingType.Number, "5", 0, 100, "%", ShownWhen: Codes.FinCheckOwnerFra, Source: "FRA Board Decision 53/2018, ownership rules (to be confirmed by compliance)"),
        new("FIN", Codes.FinOwnerApprovalPct, "Owners", "FRA approval from", "A stake from this share needs the FRA's approval.",
            ModuleSettingType.Number, "10", 0, 100, "%", ShownWhen: Codes.FinCheckOwnerFra, Source: "FRA Board Decision 53/2018, ownership rules (to be confirmed by compliance)"),
        new("FIN", Codes.FinCheckBoardWomen, "Board", "Check the women on the board",
            "Yes: the Checks tab warns when women are fewer than the minimum share of the board.", ModuleSettingType.YesNo, "true"),
        new("FIN", Codes.FinMinBoardWomenPct, "Board", "Women on the board at least", "",
            ModuleSettingType.Number, "25", 0, 100, "%", ShownWhen: Codes.FinCheckBoardWomen, Source: "FRA Board Decision 53/2018 (to be confirmed by compliance)"),
        new("FIN", Codes.FinCheckScreening, "Screening", "Check the screening of owners and board",
            "Yes: the Checks tab warns when an owner or board member is not screened or is a match.", ModuleSettingType.YesNo, "true"),

        // Treasury's approvals are approval types now (Treasury Settings, Approvals tab; Ahmed, 19 Dec 2026)
        new("MPP", Codes.MppDeveloperLimitBasis, "Developer limit", "Developer limit counts",
            "What is counted against a developer's limit when a purchased portfolio is approved. Current outstanding: what is still due on the developer's paid portfolios, plus the approved ones not paid yet; repayments free the limit again. Total purchased amount: everything paid or approved for the developer; repayments do not free it.",
            ModuleSettingType.Choice, "OUTSTANDING",
            Choices: [new("OUTSTANDING", "Current outstanding"), new("TOTAL", "Total purchased amount")]),
        new("TRS", Codes.TrsSuggestOrder, "Source of funds", "Suggest fills first",
            "The order the Suggest button on Treasury Disburse uses to share the net amount.",
            ModuleSettingType.Choice, "BANK_FIRST",
            Choices: [new("BANK_FIRST", "Bank lines first, then own funds"), new("OWN_FIRST", "Own funds first, then bank lines")]),

        new("FCT", Codes.FctMinAdvancePct, "Pricing", "Minimum advance rate",
            "The pricing calculator never gives an advance rate below this, whatever the dilution and risk buffer.",
            ModuleSettingType.Number, "50", 0, 100, "%"),
        new("FCT", Codes.FctMultipleOpenOffers, "Offers", "A client can have several open offers",
            "Yes: Use In Offer always creates a new offer. No: a client has one open offer at a time (draft, submitted or accepted); Use In Offer loads the open draft.",
            ModuleSettingType.YesNo, "false"),

        // customer consents (26 Dec 2026, RFP 4.B.2): a consumer finance rule (moved from CRM, 27 Dec 2026); the consent types are in CRM
        // iScore belongs to the customer, for every module (27 Dec 2026): how it is asked and how long an inquiry counts
        new("CRM", Codes.CrmIscoreMode, "iScore", "How iScore is asked",
            "By hand: the user asks the iScore portal and uploads the report. Test: CAPITRA's simulator answers by the national ID's last digit, for testing only. Live: iScore's service, once connected.",
            ModuleSettingType.Choice, "MANUAL",
            Choices: [new("MANUAL", "By hand, report uploaded"), new("TEST", "Test simulator (testing only)"), new("LIVE", "Live iScore service")]),
        new("CRM", Codes.CrmIscoreValidDays, "iScore", "iScore inquiry valid for",
            "A module that waits for an iScore inquiry takes one not older than this. The figure is a suggestion, to be confirmed by credit risk.",
            ModuleSettingType.WholeNumber, "30", 1, 365, "days"),
        // customer complaints (28 Dec 2026, RFP 4.I.2): FRA Decision 204/2020 asks for a decision within two weeks of the complaint having its documents
        new("CRM", Codes.CrmComplaintDecideDays, "Complaints", "A complaint is decided within",
            "Days from the day the complaint has all its documents. A complaint not answered by then shows red. FRA Decision 204/2020 sets two weeks.",
            ModuleSettingType.WholeNumber, "14", 1, 60, "days"),
        new("LND", Codes.LndConsentsBeforeCredit, "Consents", "Credit waits for the required consents",
            "Yes: Credit of a consumer finance cannot be accepted until the customer has given, on their current version, every consent marked Required for a finance.",
            ModuleSettingType.YesNo, "true"),
        // iScore credit inquiry (27 Dec 2026, RFP 7.A.1): the consumer finance rule; how iScore is asked is a CRM setting (for every module)
        new("LND", Codes.LndIscoreBeforeCredit, "iScore", "Credit waits for an iScore inquiry",
            "Yes: Credit of a consumer finance cannot be accepted without an iScore inquiry on the customer within the days of the CRM setting iScore inquiry valid for.",
            ModuleSettingType.YesNo, "true"),
        new("LND", Codes.LndCfSegregation, "Segregation of duties", "The person who entered a finance cannot approve or pay it",
            "Yes: the person who entered a finance cannot do its Credit approval or its Supplier payment, and the person who approved its credit cannot pay the supplier. No: anyone holding a step's role does it.",
            ModuleSettingType.YesNo, "false"),
        new("LND", Codes.LndClearancePapersBack, "Final clearance", "All commercial papers handed back before clearance",
            "Yes: a finance is cleared only when none of its customer's cheques or promissory notes is still held. No: clearance is asked for while papers are held; the approver sees them.",
            ModuleSettingType.YesNo, "true"),
        new("LND", Codes.LndCfDownPaymentProof, "Down payment", "Down payment taken by the supplier needs its receipt",
            "Yes: when the supplier takes the down payment, Delivery needs the receipt uploaded and confirmed before the finance is booked, and the supplier is paid only after that. No: no receipt is asked for.",
            ModuleSettingType.YesNo, "true"),
        new("LND", Codes.LndCfMinAge, "Eligibility", "Minimum age",
            "A customer younger than this today cannot take a consumer finance. The age comes from the national ID.",
            ModuleSettingType.WholeNumber, "21", 18, 99, "years"),
        new("LND", Codes.LndCfMaxAgeAtEnd, "Eligibility", "Maximum age at the last instalment",
            "A customer older than this on the finance's last instalment cannot take it.",
            ModuleSettingType.WholeNumber, "65", 18, 99, "years"),
        new("LND", Codes.LndCfBlockOverdue, "Eligibility", "No new finance while one is overdue",
            "Yes: a customer with an active finance that is overdue with us cannot take a new one. No: allowed.",
            ModuleSettingType.YesNo, "true"),
        new("LND", Codes.LndCfWaitForClaim, "Controls", "Wait for the claim before the schedule",
            "Yes: Schedule and contract waits until the upfront claim (charges, insurance, down payment) is paid. No: it goes on; the claim stays a customer due.",
            ModuleSettingType.YesNo, "true"),
        // the supplier payment's source of funds (Ahmed, 19 Dec 2026): what it starts with; the user can change it on each payment
        new("LND", Codes.LndCfDefaultSource, "Supplier payment", "Default source of funds",
            "What the supplier payment starts with. Bank limit: a bank limit pays, checked against its tranches and the business line's share. Our own funds: one of our current accounts, no limit checks. The user can change it on each payment.",
            ModuleSettingType.Choice, "OWN_FUNDS",
            Choices: [new("BANK", "Bank limit"), new("OWN_FUNDS", "Our own funds")]),
        // FRA income check (Ahmed, 16 Dec 2026)
        new("LND", Codes.LndIncomeVerifyMonths, "Controls", "Verify the income again after",
            "New Finance warns when the customer's income was verified longer ago than this.",
            ModuleSettingType.WholeNumber, "6", 1, 60, "months"),
        new("LND", Codes.LndDbrOverLimit, "Controls", "When DBR is over the limit",
            "New Finance and Credit approval: stop, or warn and continue (the warning goes to the finance's history).",
            ModuleSettingType.Choice, "STOP",
            Choices: [new("STOP", "Stop the workflow"), new("WARN", "Warn and continue")]),
    ];

    public static ModuleSettingDefinition? Find(string code) => All.FirstOrDefault(x => x.Code == code);

    /// <summary>The value in its stored form, or the reason it is not valid.</summary>
    public static (string? Value, string? Error) Normalize(ModuleSettingDefinition d, string? raw)
    {
        var s = raw?.Trim() ?? "";
        switch (d.Type)
        {
            case ModuleSettingType.YesNo:
                return s.ToLowerInvariant() switch { "true" or "yes" => ("true", null), "false" or "no" => ("false", null), _ => (null, "Choose Yes or No.") };
            case ModuleSettingType.WholeNumber:
                if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return (null, "Enter a whole number.");
                return InRange(d, i) ?? (i.ToString(CultureInfo.InvariantCulture), null);
            case ModuleSettingType.Number:
                if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var m)) return (null, "Enter a number.");
                m = Money.Round(m, 4);
                return InRange(d, m) ?? (m.ToString("0.####", CultureInfo.InvariantCulture), null);
            case ModuleSettingType.Text:
                var words = s.Split([',', '،', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (words.Count == 0) return (null, "Enter at least one word.");
                var joined = string.Join(", ", words);
                return joined.Length > 200 ? (null, "The list is longer than 200 characters.") : (joined, null);
            default:
                var c = s.ToUpperInvariant();
                return d.Choices?.Any(x => x.Value == c) == true ? (c, null) : (null, "Choose from the list.");
        }
    }

    private static (string?, string?)? InRange(ModuleSettingDefinition d, decimal v) =>
        (d.Min is { } min && v < min) || (d.Max is { } max && v > max)
            ? (null, $"Enter a value from {d.Min:0.##} to {d.Max:0.##}.")
            : null;

    /// <summary>The kind as the page knows it: BOOL, INT, DECIMAL, CHOICE or TEXT.</summary>
    public static string TypeCode(ModuleSettingType t) => t switch
    {
        ModuleSettingType.YesNo => "BOOL",
        ModuleSettingType.WholeNumber => "INT",
        ModuleSettingType.Number => "DECIMAL",
        ModuleSettingType.Text => "TEXT",
        _ => "CHOICE",
    };

    /// <summary>The value in words, as the page and the history show it.</summary>
    public static string Display(ModuleSettingDefinition d, string? value) => value is null ? "" : d.Type switch
    {
        ModuleSettingType.YesNo => value == "true" ? "Yes" : "No",
        ModuleSettingType.Choice => d.Choices?.FirstOrDefault(x => x.Value == value)?.Label ?? value,
        ModuleSettingType.Text => value,
        _ => d.Unit is null ? value : d.Unit == "%" ? $"{value}%" : $"{value} {d.Unit}",
    };
}
