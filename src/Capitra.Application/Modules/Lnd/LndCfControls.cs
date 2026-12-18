using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Modules.Scr;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Lnd;

/// <summary>One line of the checklist before the supplier is paid: met or not, and what to do when not.</summary>
public sealed record LndCfCheckDto(string Code, string Label, bool Ok, string? Note);

/// <summary>What the checklist before the supplier payment is worked out from (read by <see cref="LndCfControls"/>).</summary>
public sealed record LndCfPaymentFacts(
    string ComplianceCode, string? ComplianceLabel, bool CreditApproved, string? ClaimStatusCode, bool Delivered, bool DownPaymentNeedsProof,
    bool DownPaymentConfirmed, bool SupplierActive, string? SupplierBankStatus, bool PaidBefore);

/// <summary>
/// Money-out controls of a consumer finance (Ahmed, 9 Dec 2026; APH Consumer Finance RFP 4.F.6, 4.G.1, 4.G.3, 6.B.2):
/// the checklist that must be all green before the supplier is paid, proof of a down payment the supplier took, one payment per
/// finance and per transfer reference, and (when the setting is on) segregation of duties on Credit approval and Supplier payment.
/// </summary>
public static class LndCfControlRules
{
    public const string DownPaymentReceipt = "DOWN_PAYMENT_RECEIPT";

    /// <summary>The supplier took a down payment from the customer (we did not): its receipt proves it.</summary>
    public static bool DownPaymentNeedsProof(LndLoan l) => l.DownPaymentCollectorCode != "COMPANY" && (l.DownPaymentAmount ?? 0) > 0;

    /// <summary>The checklist, in the order the page shows it. Every line must be met before the supplier is paid.</summary>
    public static List<LndCfCheckDto> PaymentChecklist(LndCfPaymentFacts f) =>
    [
        new("COMPLIANCE", "Customer compliance is clear", f.ComplianceCode is "CLEAR" or "DUE",
            f.ComplianceCode is "CLEAR" or "DUE" ? null : $"Now {(f.ComplianceLabel ?? f.ComplianceCode).ToLowerInvariant()}: Customer 360 > Compliance."),
        new("CREDIT", "Credit approved", f.CreditApproved, f.CreditApproved ? null : "Credit approval is not completed."),
        new("CLAIM", "Upfront claim paid", f.ClaimStatusCode is LndCfFinanceRules.Claim.Paid or LndCfFinanceRules.Claim.None,
            f.ClaimStatusCode is LndCfFinanceRules.Claim.Paid or LndCfFinanceRules.Claim.None ? null : "The customer has not paid the upfront claim."),
        new("DELIVERY", "Goods delivered and the finance booked", f.Delivered, f.Delivered ? null : "Delivery and customer receipt is not completed."),
        new("DOWN_PAYMENT", "Down payment confirmed", !f.DownPaymentNeedsProof || f.DownPaymentConfirmed,
            !f.DownPaymentNeedsProof || f.DownPaymentConfirmed ? null : "Upload the down payment receipt under Documents (type Down payment receipt)."),
        new("SUPPLIER", "Supplier active with a valid agreement", f.SupplierActive, f.SupplierActive ? null : "The supplier is not active, or its agreement is not valid today."),
        new("BANK_ACCOUNT", "Supplier bank account verified", f.SupplierBankStatus == CrmClientBankAccount.Verified,
            f.SupplierBankStatus is null ? "The supplier has no bank account on its agreement."
            : f.SupplierBankStatus == CrmClientBankAccount.Verified ? null : "Verify the supplier's bank account (Customer 360 > Bank Accounts)."),
        new("NOT_PAID", "Supplier not paid before for this finance", !f.PaidBefore, f.PaidBefore ? "This finance's supplier is already paid." : null),
    ];

    /// <summary>Refuses the payment while a line of the checklist is not met, naming each.</summary>
    public static void CheckPaymentChecklist(IEnumerable<LndCfCheckDto> list)
    {
        var open = list.Where(x => !x.Ok).ToList();
        if (open.Count > 0)
            throw new BusinessRuleException("The supplier cannot be paid yet: " + string.Join(" ", open.Select(x => $"{x.Label}: {x.Note}")));
    }

    /// <summary>
    /// Segregation of duties (setting LND.CF_SEGREGATION): the person who entered the finance cannot approve its credit or pay its
    /// supplier, and the person who approved the credit cannot pay the supplier.
    /// </summary>
    public static void CheckSegregation(string step, string? enteredByPerson, string? creditApprovedByPerson, string actorPerson)
    {
        if (step is not (LndCfFinanceRules.Credit or LndCfFinanceRules.SupplierPayment)) return;
        if (enteredByPerson is not null && string.Equals(enteredByPerson, actorPerson, StringComparison.Ordinal))
            throw new BusinessRuleException($"Segregation of duties: you entered this finance, so another user must do {LndCfFinanceRules.StepName(step)}.");
        if (step == LndCfFinanceRules.SupplierPayment && creditApprovedByPerson is not null
            && string.Equals(creditApprovedByPerson, actorPerson, StringComparison.Ordinal))
            throw new BusinessRuleException("Segregation of duties: you approved this finance's credit, so another user must pay the supplier.");
    }
}

/// <summary>Reads what the money-out controls need (see <see cref="LndCfControlRules"/>).</summary>
public sealed class LndCfControls(ICapitraDbContext db, IClock clock, CrmCustomer360Service customers, IModuleSettings settings, IScrUserProfiles profiles)
{
    public Task<bool> SegregationOnAsync(CancellationToken ct) => settings.BoolAsync(ModuleSettingCatalog.Codes.LndCfSegregation, ct);

    /// <summary>Schedule and contract waits until the upfront claim is paid (setting, 15 Dec 2026).</summary>
    public Task<bool> WaitForClaimAsync(CancellationToken ct) => settings.BoolAsync(ModuleSettingCatalog.Codes.LndCfWaitForClaim, ct);

    public Task<bool> DownPaymentProofOnAsync(CancellationToken ct) => settings.BoolAsync(ModuleSettingCatalog.Codes.LndCfDownPaymentProof, ct);

    /// <summary>The down payment needs its receipt confirmed at Delivery: the supplier took it, and the setting asks for proof.</summary>
    public async Task<bool> NeedsProofAsync(LndLoan loan, CancellationToken ct) =>
        LndCfControlRules.DownPaymentNeedsProof(loan) && await DownPaymentProofOnAsync(ct);

    /// <summary>The checklist before the supplier payment, for the page and for the payment itself.</summary>
    public async Task<List<LndCfCheckDto>> PaymentChecklistAsync(LndLoan loan, CancellationToken ct)
    {
        var compliance = await customers.ComplianceBadgeAsync(loan.ClientId, ct);
        var today = LndLoanService.CairoToday(clock);
        var supplierActive = loan.SupplierApplicationId is { } appId
            && await LndLoanService.ActiveSupplierAgreements(db, today).AnyAsync(x => x.ApplicationId == appId, ct);
        var bankId = loan.SupplierApplicationId is { } a
            ? await db.Set<CrmCfSupplierApplication>().AsNoTracking().Where(x => x.ApplicationId == a).Select(x => x.ClientBankAccountId).FirstOrDefaultAsync(ct)
            : null;
        var bankStatus = bankId is { } b
            ? await db.Set<CrmClientBankAccount>().AsNoTracking().Where(x => x.BankAccountId == b).Select(x => x.StatusCode).FirstOrDefaultAsync(ct)
            : null;
        var creditDone = loan.WorkflowInstanceId is { } run && await db.Set<WfeStepInstance>().AsNoTracking()
            .AnyAsync(s => s.WorkflowInstanceId == run && s.StepCode == LndCfFinanceRules.Credit && s.StepStatus == WfeRuntime.Completed, ct);
        return LndCfControlRules.PaymentChecklist(new LndCfPaymentFacts(
            compliance.Code, compliance.Label, creditDone, loan.ClaimStatusCode, loan.DeliveryDate is not null && loan.DeliveryGlTranSetId is not null,
            await NeedsProofAsync(loan, ct), loan.DownPaymentConfirmedAt is not null || await HasReceiptAsync(loan.LoanId, ct), supplierActive, bankStatus,
            loan.SupplierPaidAt is not null));
    }

    /// <summary>A down payment receipt is on the finance's documents; uploaded at any step, it confirms the down payment (Ahmed, 10 Dec 2026).</summary>
    public Task<bool> HasReceiptAsync(long loanId, CancellationToken ct) =>
        db.Set<LndLoanDocument>().AsNoTracking().AnyAsync(x => x.LoanId == loanId && x.IsActive && x.DocumentTypeCode == LndCfControlRules.DownPaymentReceipt, ct);

    /// <summary>The finance already paid with this transfer reference, if any (one reference pays one finance).</summary>
    public Task<string?> ReferenceUsedOnAsync(long loanId, string reference, CancellationToken ct)
    {
        var r = reference.Trim().ToUpper();
#pragma warning disable CA1862 // translated to SQL UPPER() by EF; StringComparison is not
        return db.Set<LndLoan>().AsNoTracking()
            .Where(x => x.LoanId != loanId && x.SupplierPaidAt != null && x.SupplierPaymentReference != null && x.SupplierPaymentReference.ToUpper() == r)
            .Select(x => x.LoanNumber).FirstOrDefaultAsync(ct);
#pragma warning restore CA1862
    }

    /// <summary>Segregation of duties on Credit approval and Supplier payment, when the setting is on.</summary>
    public async Task CheckSegregationAsync(LndLoan loan, string step, string user, CancellationToken ct)
    {
        if (!await SegregationOnAsync(ct)) return;
        var me = await PersonAsync(user, ct);
        string? creditBy = null;
        if (step == LndCfFinanceRules.SupplierPayment && loan.WorkflowInstanceId is { } run)
        {
            var who = await db.Set<WfeStepInstance>().AsNoTracking()
                .Where(s => s.WorkflowInstanceId == run && s.StepCode == LndCfFinanceRules.Credit && s.StepStatus == WfeRuntime.Completed)
                .OrderByDescending(s => s.StepInstanceId).Select(s => s.CompletedBy).FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(who)) creditBy = await PersonAsync(who, ct);
        }
        LndCfControlRules.CheckSegregation(step, loan.EnteredByPerson, creditBy, me);
    }

    private async Task<string> PersonAsync(string user, CancellationToken ct)
    {
        var profile = await profiles.ByUserNameAsync(user, ct);
        return ScrDuties.PersonKey(profile?.EmployeeNo, user);
    }
}
