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
    LndDuesPaymentService finances, ColPaymentReversalService reversals) : ControllerBase
{
    /// <summary>What reversing a payment would undo (Customer Payments History, 15 Dec 2026), and why it cannot when it cannot.</summary>
    [HttpGet("payments/reversal-preview")]
    [HasPermission(Permissions.Collection.View)]
    public Task<ColReversalPreviewDto> ReversalPreview(string? kind, string? gl, CancellationToken cancellationToken) =>
        reversals.PreviewAsync(kind, gl, cancellationToken);

    /// <summary>Asks to reverse a payment; another user approves it.</summary>
    [HttpPost("payments/reversals")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> RequestReversal(ColReversalRequestDto dto, CancellationToken cancellationToken)
    {
        await reversals.RequestAsync(dto, cancellationToken);
        return new ColMessageDto("Reversal sent for approval. Another user must approve it.");
    }

    [HttpPost("payments/reversals/{id:long}/approve")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> ApproveReversal(long id, ColReversalDecisionDto dto, CancellationToken cancellationToken) =>
        new(await reversals.ApproveAsync(id, dto, cancellationToken));

    [HttpPost("payments/reversals/{id:long}/reject")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> RejectReversal(long id, ColReversalDecisionDto dto, CancellationToken cancellationToken) =>
        new(await reversals.RejectAsync(id, dto, cancellationToken));

    [HttpPost("payments/reversals/{id:long}/withdraw")]
    [HasPermission(Permissions.Collection.Edit)]
    public async Task<ColMessageDto> WithdrawReversal(long id, CancellationToken cancellationToken) =>
        new(await reversals.WithdrawAsync(id, cancellationToken));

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
        var message = await finances.PayAsync(dto, cancellationToken);
        return new ColDuesPaidDto(message, await dues.GetAsync(dto.ClientId, cancellationToken));
    }

    /// <summary>Pay one due from one or more payment sources, one GL entry.</summary>
    [HttpPost("dues/pay")]
    [HasPermission(Permissions.Collection.Edit)]
    public Task<ColDuesPaidDto> PayDues(ColPayDueDto dto, CancellationToken cancellationToken) => dues.PayAsync(dto, cancellationToken);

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
            .Concat(await dues.CustomersWithLegalFeesAsync(cancellationToken))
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
    public Task<FctClaimPaidDto> CfPay(long loanId, FctClaimPayDto dto, CancellationToken cancellationToken) =>
        cfClaims.PayFromSourceAsync(loanId, dto, cancellationToken);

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
    public Task<FctClaimPaidDto> Pay(long claimId, FctClaimPayDto dto, CancellationToken cancellationToken) =>
        claims.PayAsync(claimId, dto, cancellationToken);
}
