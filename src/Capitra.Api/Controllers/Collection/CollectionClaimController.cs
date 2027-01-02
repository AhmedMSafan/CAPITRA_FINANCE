using Capitra.Api.Security;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Collection;

/// <summary>Customer Payments: customer claims paid from the customer's payment sources. Reading needs COLLECTION.VIEW; paying needs COLLECTION.EDIT.</summary>
[ApiController]
[Route("api/collection/claims")]
public sealed class CollectionClaimController(FctCustomerClaimService claims, LndCfClaimService cfClaims, ColCustomerDuesService dues,
    LndDuesPaymentService finances, ColPaymentReversalService reversals, ColPendingActions pending, ColCustomerRefundService refunds) : ControllerBase
{
    /// <summary>What reversing a payment would undo (Customer Payments History, 15 Dec 2026), and why it cannot when it cannot.</summary>
    [HttpGet("payments/reversal-preview")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColReversalPreviewDto> ReversalPreview(string? kind, string? gl, CancellationToken cancellationToken) =>
        reversals.PreviewAsync(kind, gl, cancellationToken);

    /// <summary>Asks to reverse a payment: through the Inbox when Collection Settings ask for approval, otherwise at once.</summary>
    [HttpPost("payments/reversals")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> RequestReversal(ColReversalRequestDto dto, CancellationToken cancellationToken) =>
        new(await reversals.RequestAsync(dto, cancellationToken));

    /// <summary>Customer Payments: every open due of the customer, oldest first, the customer account and the payment sources.</summary>
    [HttpGet("dues/{clientId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColDuesDto> Dues(long clientId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        dues.GetAsync(clientId, cancellationToken, from, to);

    /// <summary>Every bill of a finance with its parts, what is paid and what is left (18 Dec 2026).</summary>
    [HttpGet("dues/finance-bills/{loanId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<LndFinanceBillDto>> FinanceBills(long loanId, CancellationToken cancellationToken) => finances.BillsAsync(loanId, cancellationToken);

    /// <summary>How an amount would pay a finance: Pay bills, Pay &amp; reschedule or Pay off, nothing saved.</summary>
    [HttpPost("dues/finance-plan")]
    [HasPermission(Permissions.Collection.View)]
    public Task<LndFinancePlanDto> FinancePlan(LndFinancePlanRequest request, CancellationToken cancellationToken) => finances.PlanAsync(request, cancellationToken);

    /// <summary>Pays a finance from the customer's payment sources: one GL entry.</summary>
    [HttpPost("dues/pay-finance")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColDuesPaidDto> PayFinance(LndPayFinanceDto dto, CancellationToken cancellationToken)
    {
        // through the Inbox when Collection Settings ask for approval (20 Dec 2026): the money is held until then
        var message = await pending.IsNeededAsync(ColPendingActions.PayDue, cancellationToken)
            ? await pending.WaitFinanceAsync(dto, cancellationToken)
            : await finances.PayAsync(dto, cancellationToken);
        return new ColDuesPaidDto(message, await dues.GetAsync(dto.ClientId, cancellationToken));
    }

    /// <summary>Pay one due from one or more payment sources, one GL entry.</summary>
    [HttpPost("dues/pay")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColDuesPaidDto> PayDues(ColPayDueDto dto, CancellationToken cancellationToken) =>
        await pending.IsNeededAsync(ColPendingActions.PayDue, cancellationToken)
            ? new(await pending.WaitDueAsync(dto, cancellationToken), await dues.GetAsync(dto.ClientId, cancellationToken))
            : await dues.PayAsync(dto, cancellationToken);

    /// <summary>Refund to the customer (25 Dec 2026): our accounts, the customer's bank accounts, and whether another user approves it.</summary>
    [HttpGet("dues/refund-options/{clientId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColRefundOptionsDto> RefundOptions(long clientId, CancellationToken cancellationToken) => refunds.OptionsAsync(clientId, cancellationToken);

    /// <summary>The customer's refunds, newest first, with their status.</summary>
    [HttpGet("dues/refunds/{clientId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<List<ColRefundRowDto>> Refunds(long clientId, CancellationToken cancellationToken) => refunds.RefundsAsync(clientId, cancellationToken);

    /// <summary>Refund the customer's money from their payment sources: through the Inbox when its approval is on (the money held until then).</summary>
    [HttpPost("dues/refund")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColDuesPaidDto> Refund(ColRefundDto dto, CancellationToken cancellationToken) =>
        new(await refunds.RequestAsync(dto, cancellationToken), await dues.GetAsync(dto.ClientId, cancellationToken));

    /// <summary>Customer Payments History: every payment of a due between the dates, newest first.</summary>
    [HttpGet("payments")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<ColPaymentHistoryDto>> Payments(DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        dues.HistoryAsync(from, to, cancellationToken);

    [HttpGet]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctClaimRowDto>> List(long? clientId, bool openOnly, CancellationToken cancellationToken) =>
        claims.ListAsync(clientId, openOnly, cancellationToken);

    /// <summary>The customers that have claims to pay: factoring and consumer finance.</summary>
    [HttpGet("customers")]
    [HasPermission(Permissions.Collection.View)]
    public async Task<IReadOnlyList<FctOptionDto>> Customers(CancellationToken cancellationToken) =>
        (await claims.CustomersWithOpenClaimsAsync(cancellationToken)).Concat(await cfClaims.CustomersWithOpenClaimsAsync(cancellationToken))
            .Concat(await dues.CustomersWithInstalmentsAsync(cancellationToken)).Concat(await dues.CustomersWithChequeChargesAsync(cancellationToken))
            .Concat(await dues.CustomersWithLegalFeesAsync(cancellationToken)).Concat(await dues.CustomersWithSupplierRefundsAsync(cancellationToken))
            // with money not used and nothing due: reached for a refund (25 Dec 2026)
            .Concat(await dues.CustomersWithMoneyAsync(cancellationToken))
            .DistinctBy(x => x.Value).OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>A customer's open consumer finance claims (Ahmed, 27 Nov 2026: paid here like the factoring claims).</summary>
    [HttpGet("cf")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctClaimRowDto>> CfList(long clientId, CancellationToken cancellationToken) => cfClaims.OpenClaimsAsync(clientId, cancellationToken);

    [HttpGet("cf/{loanId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<FctClaimDto> CfGet(long loanId, CancellationToken cancellationToken) => cfClaims.CollectionClaimAsync(loanId, cancellationToken);

    [HttpPost("cf/{loanId:long}/pay")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<FctClaimPaidDto> CfPay(long loanId, FctClaimPayDto dto, CancellationToken cancellationToken)
    {
        await NoApprovalAsync(cancellationToken);
        return await cfClaims.PayFromSourceAsync(loanId, dto, cancellationToken);
    }

    /// <summary>A claim paid on its own goes through Pay Customer Dues when paying dues needs approval (20 Dec 2026).</summary>
    private async Task NoApprovalAsync(CancellationToken cancellationToken)
    {
        if (await pending.IsNeededAsync(ColPendingActions.PayDue, cancellationToken))
            throw new Capitra.Application.Common.Exceptions.BusinessRuleException("Paying dues needs approval: pay it from Pay Customer Dues.");
    }

    [HttpGet("{claimId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<FctClaimDto> Get(long claimId, CancellationToken cancellationToken) => claims.GetAsync(claimId, cancellationToken);

    /// <summary>The customer's payment sources with balance left.</summary>
    [HttpGet("sources/{clientId:long}")]
    [HasPermission(Permissions.Collection.View)]
    public Task<IReadOnlyList<FctClaimSourceDto>> Sources(long clientId, CancellationToken cancellationToken) =>
        claims.SourcesAsync(clientId, cancellationToken);

    [HttpPost("{claimId:long}/pay")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<FctClaimPaidDto> Pay(long claimId, FctClaimPayDto dto, CancellationToken cancellationToken)
    {
        await NoApprovalAsync(cancellationToken);
        return await claims.PayAsync(claimId, dto, cancellationToken);
    }
}
