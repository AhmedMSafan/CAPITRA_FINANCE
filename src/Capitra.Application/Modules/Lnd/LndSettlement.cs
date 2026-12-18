using Capitra.Domain.Modules.Lnd;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// The figures of a Collections settlement of a finance (Ahmed, 17 Dec 2026, Preview 10): what is on the books on the day, part by part
/// (as a write-off: all principal not paid, the interest and late fees charged and not paid, the charges and insurance of the bills due),
/// how a payment of the amount still to pay is spread over the parts (what is not waived first), and what is then waived.
/// </summary>
public static class LndSettlement
{
    /// <summary>The finance's product rule that posts what a settlement waives.</summary>
    public const string RuleCode = "LND_SETTLEMENT_WAIVER";

    public static readonly IReadOnlyList<string> AmountCodes =
    [
        "PRINCIPAL_WAIVED", "INTEREST_WAIVED", "INTEREST_SUSPENSE_WAIVED", "LATE_FEE_WAIVED", "LATE_FEE_SUSPENSE_WAIVED", "CHARGES_WAIVED",
        "INSURANCE_WAIVED",
    ];

    public sealed record Parts(decimal Principal, decimal Interest, decimal LateFee, decimal Charges, decimal Insurance)
    {
        public decimal Total => Principal + Interest + LateFee + Charges + Insurance;

        public decimal Of(string part) => part switch
        {
            "PRINCIPAL" => Principal, "INTEREST" => Interest, "LATE_FEE" => LateFee, "CHARGES" => Charges, _ => Insurance,
        };
    }

    /// <summary>What the settlement waives of each part (charges and insurance together, as on the screen).</summary>
    public sealed record Waives(decimal Principal, decimal Interest, decimal LateFee, decimal ChargesAndInsurance);

    /// <summary>A payment of a settlement: the lines it pays, then what is waived of each part (and how much of it was in suspense).</summary>
    public sealed record Result(IReadOnlyList<LndAllocationLine> Paid, Parts Waived, decimal InterestSuspenseWaived, decimal LateFeeSuspenseWaived)
    {
        public decimal Used => Paid.Sum(l => l.Amount);
    }

    /// <summary>The order a settlement payment pays the parts in.</summary>
    private static readonly string[] Order = ["PRINCIPAL", "INTEREST", "LATE_FEE", "INSURANCE", "CHARGES"];

    private static IEnumerable<LndInstallment> Live(IEnumerable<LndInstallment> schedule) =>
        schedule.Where(i => i.StatusCode != LndEod.Rescheduled).OrderBy(i => i.InstallmentNo);

    /// <summary>One instalment's part on the books on the day.</summary>
    private static decimal Open(LndInstallment i, string part, DateOnly day) => part switch
    {
        "PRINCIPAL" => i.PrincipalDueAmount - i.PrincipalPaidAmount,
        "INTEREST" => Math.Max(0, i.InterestAccruedAmount - i.InterestPaidAmount),
        "LATE_FEE" => i.LateFeeDueAmount - i.LateFeePaidAmount,
        "CHARGES" => i.DueDate <= day ? i.ChargesDueAmount - i.ChargesPaidAmount : 0,
        _ => i.DueDate <= day ? i.InsuranceDueAmount - i.InsurancePaidAmount : 0,
    };

    /// <summary>The finance's parts on the books on the day.</summary>
    public static Parts Outstanding(IReadOnlyList<LndInstallment> schedule, DateOnly day)
    {
        var live = Live(schedule).ToList();
        decimal Sum(string part) => live.Sum(i => Math.Max(0, Open(i, part, day)));
        return new Parts(Sum("PRINCIPAL"), Sum("INTEREST"), Sum("LATE_FEE"), Sum("CHARGES"), Sum("INSURANCE"));
    }

    /// <summary>
    /// Spreads a payment of toPay over the parts on the books: first up to what is not waived of each part (principal, interest, late fees,
    /// insurance, charges), then, if anything is left, over what was to be waived in the same order; never more than is on the books. The rest
    /// of each part is waived; the waived interest and late fees come first out of suspense.
    /// </summary>
    public static Result Plan(LndLoan loan, IReadOnlyList<LndInstallment> schedule, Waives waive, decimal toPay, DateOnly day)
    {
        var have = Outstanding(schedule, day);
        var insuranceCap = Math.Max(0, Math.Min(have.Insurance, have.Charges + have.Insurance - waive.ChargesAndInsurance));
        var caps = new Dictionary<string, decimal>
        {
            ["PRINCIPAL"] = Math.Max(0, have.Principal - waive.Principal),
            ["INTEREST"] = Math.Max(0, have.Interest - waive.Interest),
            ["LATE_FEE"] = Math.Max(0, have.LateFee - waive.LateFee),
            ["INSURANCE"] = insuranceCap,
            ["CHARGES"] = Math.Max(0, have.Charges + have.Insurance - waive.ChargesAndInsurance - insuranceCap),
        };
        var pay = Order.ToDictionary(p => p, _ => 0m);
        var left = Math.Max(0, toPay);
        foreach (var p in Order)
        {
            var take = Math.Min(left, caps[p]);
            pay[p] += take;
            left -= take;
        }
        foreach (var p in Order)
        {
            var take = Math.Min(left, have.Of(p) - pay[p]);
            pay[p] += take;
            left -= take;
        }

        // each part's amount over the instalments, oldest first
        var lines = new List<LndAllocationLine>();
        var live = Live(schedule).ToList();
        foreach (var p in Order)
        {
            var rest = pay[p];
            foreach (var i in live)
            {
                if (rest <= 0) break;
                var take = Math.Min(rest, Math.Max(0, Open(i, p, day)));
                if (take <= 0) continue;
                lines.Add(new LndAllocationLine(i.InstallmentId, i.InstallmentNo, p, take));
                rest -= take;
            }
        }

        var waived = new Parts(have.Principal - pay["PRINCIPAL"], have.Interest - pay["INTEREST"], have.LateFee - pay["LATE_FEE"],
            have.Charges - pay["CHARGES"], have.Insurance - pay["INSURANCE"]);
        return new Result(lines, waived, Math.Min(Math.Max(0, loan.InterestSuspenseAmount), waived.Interest),
            Math.Min(Math.Max(0, loan.LateFeeSuspenseAmount), waived.LateFee));
    }

    public static IReadOnlyDictionary<string, decimal> Amounts(Result r) => new Dictionary<string, decimal>
    {
        ["PRINCIPAL_WAIVED"] = r.Waived.Principal, ["INTEREST_WAIVED"] = r.Waived.Interest - r.InterestSuspenseWaived,
        ["INTEREST_SUSPENSE_WAIVED"] = r.InterestSuspenseWaived, ["LATE_FEE_WAIVED"] = r.Waived.LateFee - r.LateFeeSuspenseWaived,
        ["LATE_FEE_SUSPENSE_WAIVED"] = r.LateFeeSuspenseWaived, ["CHARGES_WAIVED"] = r.Waived.Charges, ["INSURANCE_WAIVED"] = r.Waived.Insurance,
    };

    /// <summary>
    /// The schedule after the payment (changed in place): the lines paid, then every instalment closed at what is paid on it (the waived
    /// parts, the interest of the periods not over and the charges and insurance of the bills not due are no longer owed) and PAID; the
    /// waived suspense leaves the finance's suspense (the rest is released by End of Day, as for any closed finance).
    /// </summary>
    public static void Close(LndLoan loan, IReadOnlyList<LndInstallment> schedule, Result r, DateOnly day)
    {
        var byId = schedule.ToDictionary(i => i.InstallmentId);
        foreach (var l in r.Paid) LndReplay.Pay(byId[l.InstallmentId], l.PartCode, l.Amount);
        foreach (var i in Live(schedule))
        {
            i.PrincipalDueAmount = i.PrincipalPaidAmount;
            i.InterestDueAmount = i.InterestPaidAmount;
            i.InterestAccruedAmount = Math.Min(i.InterestAccruedAmount, i.InterestPaidAmount);
            i.LateFeeDueAmount = i.LateFeePaidAmount;
            i.ChargesDueAmount = i.ChargesPaidAmount;
            i.InsuranceDueAmount = i.InsurancePaidAmount;
            i.StatusCode = "PAID";
            i.PaidDate ??= day;
        }
        loan.InterestSuspenseAmount -= r.InterestSuspenseWaived;
        loan.LateFeeSuspenseAmount -= r.LateFeeSuspenseWaived;
    }
}
