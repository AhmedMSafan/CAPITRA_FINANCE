using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Trs;
using Capitra.Domain.Modules.Wfe;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

/// <summary>
/// App 150722 page 750 "Disbursement Requests": one FCT_DISBURSEMENTS row with the client's name, its limit and, once its workflow
/// has started, the open step (null when the workflow has ended).
/// </summary>
public sealed record CrmDisbursementRequestListDto(
    long DisbursementId, string DisbursementNumber, DateOnly DisbursementDate, string? ClientName, decimal GrossAmount, decimal? NetAmount,
    DateOnly? RepaymentStartDate, int? TenorMonth, string? DisbursementRef, string? DisbursementType, bool WorkflowStarted,
    long? LimitId, string? LimitNumber, string? CurrencyCode, string? WorkflowStepName, string? GlTranSetId,
    IReadOnlyList<CrmCompletedStepDto>? CompletedSteps = null);

/// <summary>A completed human step of the request's workflow: its page (the task's route), opened view-only from the customer's list.
/// GlTranSetIds: the GL transaction sets the step posted (Invoice Upload: charges and claim payments; Treasury Disburse: drawdown,
/// payment and supplier transfers).</summary>
public sealed record CrmCompletedStepDto(string? StepCode, string? StepName, string? Route, DateTime? CompletedAt, string? CompletedBy,
    IReadOnlyList<string>? GlTranSetIds = null);

/// <summary>App 150722 page 751 "Disbursement Request Detail".</summary>
public sealed record CrmDisbursementRequestDto(
    long DisbursementId, string DisbursementNumber, DateOnly DisbursementDate, long ClientId, string? ClientName, long? LimitId, long CurrencyId,
    decimal GrossAmount, string? Remarks, long? AgreementId, bool WorkflowStarted, string? GlTranSetId);

/// <summary>The page 751 items the user fills.</summary>
public sealed record CrmDisbursementRequestSaveDto(
    DateOnly? DisbursementDate, long? ClientId, long? LimitId, long? CurrencyId, decimal? GrossAmount, string? Remarks);

/// <summary>The "Application Summary" region of page 751: the agreement behind the chosen limit.</summary>
public sealed record CrmAgreementSummaryDto(
    long AgreementId, string AgreementNumber, string ClientName, string CurrencyCode, decimal FacilityLimit, DateTime? ApplicationAt,
    string? RelationshipManager, string? StatusCode);

public sealed record CrmDisbursementRequestSavedDto(long DisbursementId, string DisbursementNumber, string Message);

/// <summary>
/// Customer Disbursement Request (APEX App 150722 pages 750 and 751). Saving a new request numbers it DISB-yyyy-id and adds its
/// invoice batch; Initialize Workflow Cycle starts DISBURSEMENT_REQUEST_WF (FCT_DISBURSEMENT_REQUEST), after which the request is
/// read-only.
/// </summary>
public sealed class CrmDisbursementRequestService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, WfeRuntime runtime, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay)
{
    public const string WorkflowCode = "DISBURSEMENT_REQUEST_WF";

    /// <summary>
    /// Page 750 lists the requests not started (IS_ACTIVE N); this app lists them all, started ones marked. The Disbursements tab of
    /// the Factoring Customer Workspace passes its customer.
    /// </summary>
    public async Task<IReadOnlyList<CrmDisbursementRequestListDto>> ListAsync(long? clientId, CancellationToken cancellationToken)
    {
        var rows = await (
            from d in db.Set<FctDisbursement>().AsNoTracking()
            where clientId == null || d.ClientId == clientId
            join c in db.Set<CrmClient>().AsNoTracking() on d.ClientId equals c.ClientId into cs
            from c in cs.DefaultIfEmpty()
            join l in db.Set<FctCreditLimit>().AsNoTracking() on d.LimitId equals l.CreditLimitId into ls
            from l in ls.DefaultIfEmpty()
            join cu in db.Set<CrmLkpCurrency>().AsNoTracking() on d.CurrencyId equals cu.CurrencyId into cus
            from cu in cus.DefaultIfEmpty()
            orderby d.DisbursementId descending
            select new { d, ClientName = c != null ? c.ClientName : null, LimitNumber = l != null ? l.LimitNumber : null,
                CurrencyCode = cu != null ? cu.CurrencyCode : null })
            .ToListAsync(cancellationToken);
        var steps = await CurrentStepsAsync(rows.Where(x => x.d.IsActive).Select(x => Reference(x.d.DisbursementId)), cancellationToken);
        var done = await CompletedStepsAsync(rows.Where(x => x.d.IsActive).Select(x => Reference(x.d.DisbursementId)), cancellationToken);
        var sets = await StepTranSetsAsync([.. rows.Where(x => x.d.IsActive).Select(x => x.d.DisbursementId)], cancellationToken);
        foreach (var (reference, list) in done.ToList())
        {
            var id = long.Parse(reference[5..], CultureInfo.InvariantCulture);
            done[reference] = [.. list.Select(x => x with { GlTranSetIds = sets.GetValueOrDefault((id, x.StepCode ?? string.Empty)) ?? [] })];
        }
        return [.. rows.Select(x => new CrmDisbursementRequestListDto(
            x.d.DisbursementId, x.d.DisbursementNumber, x.d.DisbursementDate, x.ClientName, x.d.GrossAmount, x.d.NetAmount,
            x.d.RepaymentStartDate, x.d.TenorMonth, x.d.DisbursementRef, x.d.DisbursementType, x.d.IsActive,
            x.d.LimitId, x.LimitNumber, x.CurrencyCode, steps.GetValueOrDefault(Reference(x.d.DisbursementId)), x.d.GlTranSetId,
            done.GetValueOrDefault(Reference(x.d.DisbursementId)) ?? []))];
    }

    /// <summary>Per business reference, the completed human steps of its DISBURSEMENT_REQUEST_WF instances that have a page, in order.</summary>
    private async Task<Dictionary<string, IReadOnlyList<CrmCompletedStepDto>>> CompletedStepsAsync(IEnumerable<string> references,
        CancellationToken cancellationToken)
    {
        var refs = references.Distinct().ToList();
        if (refs.Count == 0)
            return [];

        var rows = await (
            from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
            join w in db.Set<WfeWorkflowDefinition>().AsNoTracking() on i.WorkflowDefinitionId equals w.WorkflowDefinitionId
            join s in db.Set<WfeStepInstance>().AsNoTracking() on i.WorkflowInstanceId equals s.WorkflowInstanceId
            join t in db.Set<WfeTask>().AsNoTracking() on s.StepInstanceId equals t.StepInstanceId
            where w.WorkflowCode == WorkflowCode && i.BusinessReference != null && refs.Contains(i.BusinessReference)
                  && s.StepStatus == WfeRuntime.Completed && t.Route != null
            select new { Reference = i.BusinessReference!, s.StepInstanceId, s.StepCode, s.StepName, t.Route, s.CompletedAt, s.CompletedBy })
            .ToListAsync(cancellationToken);
        // a step done twice (returned and done again) shows once, at its last completion
        return rows.GroupBy(x => x.Reference).ToDictionary(g => g.Key, g => (IReadOnlyList<CrmCompletedStepDto>)[.. g
            .GroupBy(x => x.StepCode ?? x.StepName).Select(x => x.OrderByDescending(y => y.StepInstanceId).First())
            .OrderBy(x => x.StepInstanceId).Select(x => new CrmCompletedStepDto(x.StepCode, x.StepName, x.Route, x.CompletedAt, x.CompletedBy))]);
    }

    /// <summary>The GL transaction sets one step of a request posted (shown on its view-only page).</summary>
    public async Task<IReadOnlyList<string>> StepTranSetIdsAsync(long disbursementId, string stepCode, CancellationToken cancellationToken) =>
        (await StepTranSetsAsync([disbursementId], cancellationToken)).GetValueOrDefault((disbursementId, stepCode.Trim().ToUpperInvariant())) ?? [];

    /// <summary>
    /// Per disbursement and step code, the GL transaction sets the step posted: INVOICE_UPLOAD the charges posting and the claim
    /// payments; TREASURY_DISBURSE the funding lines (drawdown, payment) and the reverse factoring supplier transfers.
    /// </summary>
    private async Task<Dictionary<(long, string), List<string>>> StepTranSetsAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<(long, string), List<string>>();
        if (ids.Count == 0)
            return result;
        void Add(long id, string step, string? set)
        {
            if (string.IsNullOrWhiteSpace(set)) return;
            if (!result.TryGetValue((id, step), out var list)) result[(id, step)] = list = [];
            if (!list.Contains(set)) list.Add(set);
        }
        const string upload = "INVOICE_UPLOAD", treasury = "TREASURY_DISBURSE";
        foreach (var x in await db.Set<FctDisbursement>().AsNoTracking().Where(x => ids.Contains(x.DisbursementId) && x.GlTranSetId != null)
                     .Select(x => new { x.DisbursementId, x.GlTranSetId }).ToListAsync(cancellationToken))
            Add(x.DisbursementId, upload, x.GlTranSetId);
        foreach (var x in await (from p in db.Set<FctCustomerClaimPayment>().AsNoTracking()
                                 join c in db.Set<FctCustomerClaim>() on p.ClaimId equals c.ClaimId
                                 where ids.Contains(c.DisbursementId) && p.GlTranSetId != null
                                 orderby p.ClaimPaymentId
                                 select new { c.DisbursementId, p.GlTranSetId }).ToListAsync(cancellationToken))
            Add(x.DisbursementId, upload, x.GlTranSetId);
        foreach (var x in await db.Set<TrsDisbursementFunding>().AsNoTracking().Where(x => ids.Contains(x.DisbursementId) && x.GlTranSetId != null)
                     .OrderBy(x => x.FundingId).Select(x => new { x.DisbursementId, x.GlTranSetId }).ToListAsync(cancellationToken))
            Add(x.DisbursementId, treasury, x.GlTranSetId);
        foreach (var x in await db.Set<TrsSupplierTransfer>().AsNoTracking().Where(x => ids.Contains(x.DisbursementId) && x.GlTranSetId != null)
                     .OrderBy(x => x.TransferId).Select(x => new { x.DisbursementId, x.GlTranSetId }).ToListAsync(cancellationToken))
            Add(x.DisbursementId, treasury, x.GlTranSetId);
        return result;
    }

    /// <summary>The workflow's business reference of a request, DISB-id.</summary>
    private static string Reference(long disbursementId) => $"DISB-{disbursementId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Per business reference, the name of the newest step of its DISBURSEMENT_REQUEST_WF instance that is not completed yet.</summary>
    private async Task<Dictionary<string, string?>> CurrentStepsAsync(IEnumerable<string> references, CancellationToken cancellationToken)
    {
        var refs = references.Distinct().ToList();
        if (refs.Count == 0)
            return [];

        var open = await (
            from i in db.Set<WfeWorkflowInstance>().AsNoTracking()
            join w in db.Set<WfeWorkflowDefinition>().AsNoTracking() on i.WorkflowDefinitionId equals w.WorkflowDefinitionId
            join s in db.Set<WfeStepInstance>().AsNoTracking() on i.WorkflowInstanceId equals s.WorkflowInstanceId
            where w.WorkflowCode == WorkflowCode && i.BusinessReference != null && refs.Contains(i.BusinessReference)
                  && s.StepStatus != WfeRuntime.Completed && s.ElementType != "startEvent"
            select new { Reference = i.BusinessReference!, s.StepInstanceId, s.StepName })
            .ToListAsync(cancellationToken);
        return open.GroupBy(x => x.Reference)
            .ToDictionary(g => g.Key, g => (string?)g.OrderByDescending(x => x.StepInstanceId).First().StepName);
    }

    public async Task<CrmDisbursementRequestDto> GetAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var d = await db.Set<FctDisbursement>().AsNoTracking().FirstOrDefaultAsync(x => x.DisbursementId == disbursementId, cancellationToken)
            ?? throw new NotFoundException($"Disbursement request {disbursementId} was not found.");
        var clientName = await db.Set<CrmClient>().AsNoTracking()
            .Where(x => x.ClientId == d.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
        return new CrmDisbursementRequestDto(
            d.DisbursementId, d.DisbursementNumber, d.DisbursementDate, d.ClientId, clientName, d.LimitId, d.CurrencyId, d.GrossAmount, d.Remarks,
            d.AgreementId, d.IsActive, d.GlTranSetId);
    }

    /// <summary>P751_CLIENT_ID: the clients that are not prospects, by name.</summary>
    public async Task<IReadOnlyList<CrmOptionDto>> ClientsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Set<CrmClient>().AsNoTracking()
            .Where(x => x.ClientType == null || x.ClientType != "PROSPECT")
            .OrderBy(x => x.ClientName)
            .Select(x => new { x.ClientId, x.ClientName })
            .ToListAsync(cancellationToken);
        return rows.Select(x => new CrmOptionDto(x.ClientId.ToString(CultureInfo.InvariantCulture), $"{x.ClientName} -- {x.ClientId}")).ToList();
    }

    /// <summary>P751_LIMIT_ID: the client's active credit limits, shown by available amount, largest first.</summary>
    public async Task<IReadOnlyList<CrmOptionDto>> LimitsAsync(long clientId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<FctCreditLimit>().AsNoTracking()
            .Where(x => x.ClientId == clientId && x.IsActive)
            .OrderByDescending(x => x.AvailableAmount)
            .Select(x => new { x.CreditLimitId, x.AvailableAmount })
            .ToListAsync(cancellationToken);
        return rows.Select(x => new CrmOptionDto(
            x.CreditLimitId.ToString(CultureInfo.InvariantCulture),
            x.AvailableAmount is { } amount ? Math.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("#,##0", CultureInfo.InvariantCulture) : string.Empty))
            .ToList();
    }

    /// <summary>P751_CURRENCY_ID: LOV LKP_CURRENCIES.CURRENCY_CODE.</summary>
    public async Task<IReadOnlyList<CrmOptionDto>> CurrenciesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Set<CrmLkpCurrency>().AsNoTracking()
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new { x.CurrencyId, x.CurrencyCode })
            .ToListAsync(cancellationToken);
        return rows.Select(x => new CrmOptionDto(x.CurrencyId.ToString(CultureInfo.InvariantCulture), x.CurrencyCode)).ToList();
    }

    /// <summary>The FetchDetails action: the limit's agreement, shown in the Application Summary; null when there is none.</summary>
    public async Task<CrmAgreementSummaryDto?> AgreementSummaryAsync(long limitId, CancellationToken cancellationToken)
    {
        var agreementId = await db.Set<FctCreditLimit>().AsNoTracking()
            .Where(x => x.CreditLimitId == limitId).Select(x => x.AgreementId).FirstOrDefaultAsync(cancellationToken);
        return agreementId is { } id ? await SummaryAsync(id, cancellationToken) : null;
    }

    public async Task<CrmAgreementSummaryDto?> SummaryAsync(long agreementId, CancellationToken cancellationToken)
    {
        return await (
            from a in db.Set<FctAgreement>().AsNoTracking()
            join c in db.Set<CrmClient>().AsNoTracking() on a.ClientId equals c.ClientId
            join cu in db.Set<CrmLkpCurrency>().AsNoTracking() on a.CurrencyId equals cu.CurrencyId
            where a.AgreementId == agreementId
            select new CrmAgreementSummaryDto(
                a.AgreementId, a.AgreementNumber, c.ClientName, cu.CurrencyCode, a.FacilityLimit, a.ApplicationAt, a.RelationshipManager, a.StatusCode))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>CREATE: the form insert with the page's hidden defaults, then GENERATE_DISBURSEMENT_NUMBER and Create Invoice Batch.</summary>
    public async Task<CrmDisbursementRequestSavedDto> CreateAsync(CrmDisbursementRequestSaveDto dto, CancellationToken cancellationToken)
    {
        Validate(dto);
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var today = await businessDay.TodayAsync(cancellationToken);
        var d = new FctDisbursement
        {
            DisbursementNumber = "TMP-" + clock.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture),
            DisbursementType = "ADVANCE",
            PaymentMethod = "CHEQUE",
            PaymentStatus = "PENDING",
            StatusId = 1,
            FundingRequestId = 1,
            NetAmount = 0,
            IsActive = false,
        };
        await ApplyAsync(d, dto, cancellationToken);
        db.Add(d);
        await db.SaveChangesAsync(cancellationToken);

        d.DisbursementNumber = Number(d.DisbursementId, today);
        await AddInvoiceBatchAsync(d, today, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new CrmDisbursementRequestSavedDto(d.DisbursementId, d.DisbursementNumber, "Action Processed.");
    }

    /// <summary>SAVE (Apply Changes): the form update, then GENERATE_DISBURSEMENT_NUMBER.</summary>
    public async Task<CrmDisbursementRequestDto> UpdateAsync(long disbursementId, CrmDisbursementRequestSaveDto dto, CancellationToken cancellationToken)
    {
        Validate(dto);
        var d = await EditableAsync(disbursementId, cancellationToken);
        await ApplyAsync(d, dto, cancellationToken);
        d.DisbursementNumber = Number(d.DisbursementId, GlTime.Today(clock));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(disbursementId, cancellationToken);
    }

    /// <summary>DELETE: the request with its invoice batches (FK_IBATCH_AGRMT would refuse the request alone).</summary>
    public async Task DeleteAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var d = await EditableAsync(disbursementId, cancellationToken);
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        var batches = await db.Set<FctInvoiceBatch>().Where(x => x.DisbursementId == disbursementId).ToListAsync(cancellationToken);
        db.Set<FctInvoiceBatch>().RemoveRange(batches);
        db.Set<FctDisbursement>().Remove(d);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// START (Initialize Workflow Cycle): UPDATE_STATUS (IS_ACTIVE Y), the form update, GENERATE_DISBURSEMENT_NUMBER, then START_WF,
    /// which is FCT_DISBURSEMENT_REQUEST / WFE_OPERATIONS_PKG.SUBMIT_DISBURSEMENT_REQUEST.
    /// </summary>
    public async Task<CrmDisbursementRequestSavedDto> StartWorkflowAsync(long disbursementId, CrmDisbursementRequestSaveDto dto, CancellationToken cancellationToken)
    {
        Validate(dto);
        var d = await EditableAsync(disbursementId, cancellationToken);
        await using var tx = await db.BeginTransactionAsync(cancellationToken);
        d.IsActive = true;
        await ApplyAsync(d, dto, cancellationToken);
        d.DisbursementNumber = Number(d.DisbursementId, GlTime.Today(clock));
        await db.SaveChangesAsync(cancellationToken);

        var clientName = await db.Set<CrmClient>().AsNoTracking()
            .Where(x => x.ClientId == d.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
        var id = d.DisbursementId.ToString(CultureInfo.InvariantCulture);
        var reference = Reference(d.DisbursementId);
        var variables = new Dictionary<string, string?>
        {
            ["entity_id"] = id,
            ["entity_type"] = "DISBURSEMENT_REQUEST",
            ["entity_ref"] = reference,
            ["function_code"] = "NEW_DISBURSEMENT_REQUEST",
            ["client_id"] = d.ClientId.ToString(CultureInfo.InvariantCulture),
            ["client_name"] = clientName,
            ["amount"] = d.GrossAmount.ToString("0.00", CultureInfo.InvariantCulture),
            ["currency_code"] = "EGP",
            ["module_code"] = "FACTORING",
        };
        await runtime.StartAsync(WorkflowCode, reference, variables, currentUser.UserName ?? "SYSTEM", cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new CrmDisbursementRequestSavedDto(d.DisbursementId, d.DisbursementNumber,
            $"Disbursement request {d.DisbursementNumber} saved and workflow {WorkflowCode} started successfully.");
    }

    /// <summary>The required items of page 751.</summary>
    private static void Validate(CrmDisbursementRequestSaveDto dto)
    {
        var errors = new Dictionary<string, string[]>();
        if (dto.DisbursementDate is null) errors["disbursementDate"] = ["Disbursement Date must have some value."];
        if (dto.ClientId is null) errors["clientId"] = ["Client Id must have some value."];
        if (dto.LimitId is null) errors["limitId"] = ["Limit must have some value."];
        if (dto.CurrencyId is null) errors["currencyId"] = ["Currency Id must have some value."];
        if (dto.GrossAmount is null) errors["grossAmount"] = ["Invoices Gross Amount must have some value."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
    }

    private async Task<FctDisbursement> EditableAsync(long disbursementId, CancellationToken cancellationToken)
    {
        var d = await db.Set<FctDisbursement>().FirstOrDefaultAsync(x => x.DisbursementId == disbursementId, cancellationToken)
            ?? throw new NotFoundException($"Disbursement request {disbursementId} was not found.");
        if (d.IsActive)
            throw new BusinessRuleException($"The workflow of disbursement request {d.DisbursementNumber} has started; it can no longer be changed.");
        return d;
    }

    /// <summary>The form items, with the agreement values FetchDetails takes from a newly chosen limit.</summary>
    private async Task ApplyAsync(FctDisbursement d, CrmDisbursementRequestSaveDto dto, CancellationToken cancellationToken)
    {
        // a request is made from one of the customer's active limits (Factoring Customer Workspace, Limits tab)
        if (dto.LimitId != d.LimitId
            && !await db.Set<FctCreditLimit>().AnyAsync(x => x.CreditLimitId == dto.LimitId && x.ClientId == dto.ClientId && x.IsActive, cancellationToken))
            throw BusinessValidationException.For("limitId", "The limit is not an active limit of this customer.");
        if (dto.LimitId is { } limitId && limitId != d.LimitId)
        {
            var agreementId = await db.Set<FctCreditLimit>().AsNoTracking()
                .Where(x => x.CreditLimitId == limitId).Select(x => (long?)x.AgreementId).FirstOrDefaultAsync(cancellationToken)
                ?? throw BusinessValidationException.For("limitId", "The selected limit was not found.");
            var agreement = await db.Set<FctAgreement>().AsNoTracking()
                .Where(x => x.AgreementId == agreementId)
                .Select(x => new { x.ApprovedAdvRate, x.SpreadPct, x.RecommendedTenorMth })
                .FirstOrDefaultAsync(cancellationToken);
            d.AgreementId = agreementId;
            d.AdvanceRatePct = agreement?.ApprovedAdvRate;
            d.SpreadRate = agreement?.SpreadPct;
            d.TenorMonth = agreement?.RecommendedTenorMth;
        }

        d.DisbursementDate = dto.DisbursementDate!.Value;
        d.ClientId = dto.ClientId!.Value;
        d.LimitId = dto.LimitId;
        d.CurrencyId = dto.CurrencyId!.Value;
        d.GrossAmount = dto.GrossAmount!.Value;
        d.Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
    }

    /// <summary>GENERATE_DISBURSEMENT_NUMBER: DISB-yyyy-id, the id padded to three digits.</summary>
    private static string Number(long id, DateOnly today) =>
        $"DISB-{today.Year.ToString(CultureInfo.InvariantCulture)}-{id.ToString(CultureInfo.InvariantCulture).PadLeft(3, '0')}";

    /// <summary>Create Invoice Batch: the client's next batch, BTCH-id-n, holding the request's gross amount.</summary>
    private async Task AddInvoiceBatchAsync(FctDisbursement d, DateOnly today, CancellationToken cancellationToken)
    {
        var n = await db.Set<FctInvoiceBatch>().CountAsync(x => x.ClientId == d.ClientId, cancellationToken) + 1;
        var clientName = await db.Set<CrmClient>().AsNoTracking()
            .Where(x => x.ClientId == d.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken)
            ?? throw BusinessValidationException.For("clientId", $"Client {d.ClientId} was not found.");
        db.Add(new FctInvoiceBatch
        {
            BatchNumber = $"BTCH-{d.DisbursementId}-{n}",
            BatchRef = $"REF-{n}",
            BatchName = $"{clientName} - Batch-{n}",
            ClientId = d.ClientId,
            BatchDate = today,
            BatchType = "BULK",
            CurrencyId = 1,
            TotalGrossAmount = d.GrossAmount,
            StatusId = 1,
            IsActive = true,
            DisbursementId = d.DisbursementId,
        });
    }
}
