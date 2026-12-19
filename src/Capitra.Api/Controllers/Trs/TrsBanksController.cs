using Capitra.Api.Security;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Trs;

/// <summary>Treasury Banks: each bank's default rate, GL accounts, our current accounts at it, and its facilities and tranches.</summary>
[ApiController]
[Route("api/trs/banks")]
public sealed class TrsBanksController(TrsBanksService service, TrsInterestService interest) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsBankListItemDto>> List(CancellationToken cancellationToken) => service.ListAsync(cancellationToken);

    [HttpGet("options")]
    [HasPermission(Permissions.Trs.View)]
    public Task<TrsBanksOptionsDto> Options(CancellationToken cancellationToken) => service.OptionsAsync(cancellationToken);

    [HttpGet("{bankId:long}")]
    [HasPermission(Permissions.Trs.View)]
    public Task<TrsBankDetailDto> Get(long bankId, CancellationToken cancellationToken) => service.GetAsync(bankId, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<long> Add(TrsBankFormDto dto, CancellationToken cancellationToken) => service.SaveBankAsync(null, dto, cancellationToken);

    [HttpPut("{bankId:long}")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<long> Update(long bankId, TrsBankFormDto dto, CancellationToken cancellationToken) => service.SaveBankAsync(bankId, dto, cancellationToken);

    [HttpPost("{bankId:long}/gl-accounts")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<IReadOnlyList<string>> CreateGlAccounts(long bankId, TrsCreateBankGlDto dto, CancellationToken cancellationToken) =>
        service.CreateGlAccountsAsync(bankId, dto, cancellationToken);

    [HttpGet("{bankId:long}/accounts/{accountId:long}/history")]
    [HasPermission(Permissions.Trs.View)]
    public Task<TrsAccountHistoryDto> AccountHistory(long bankId, long accountId, CancellationToken cancellationToken) =>
        service.AccountHistoryAsync(bankId, accountId, cancellationToken);

    [HttpPost("tranches/{trancheId:long}/activate")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<string> ActivateTranche(long trancheId, TrsActivateTrancheDto dto, CancellationToken cancellationToken) =>
        service.ActivateTrancheAsync(trancheId, dto, cancellationToken);

    // an activation or reversal waiting for another user (Ahmed, 19 Dec 2026)
    [HttpPost("tranches/{trancheId:long}/approve")]
    [HasPermission(Permissions.Trs.Verify)]
    public Task<string> ApproveTranche(long trancheId, CancellationToken cancellationToken) => service.ApproveTrancheAsync(trancheId, cancellationToken);

    [HttpPost("tranches/{trancheId:long}/reject")]
    [HasPermission(Permissions.Trs.Verify)]
    public Task RejectTranche(long trancheId, CancellationToken cancellationToken) => service.RejectTrancheAsync(trancheId, cancellationToken);

    [HttpGet("facilities/{facilityId:long}/fees")]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsFeeAccrualDto>> FacilityFees(long facilityId, CancellationToken cancellationToken) =>
        interest.FacilityFeesAsync(facilityId, cancellationToken);

    [HttpGet("tranches/{trancheId:long}/accruals")]
    [HasPermission(Permissions.Trs.View)]
    public Task<IReadOnlyList<TrsTrancheAccrualDto>> TrancheAccruals(long trancheId, CancellationToken cancellationToken) =>
        interest.TrancheAccrualsAsync(trancheId, cancellationToken);

    [HttpPost("tranches/{trancheId:long}/reverse")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<string> ReverseTranche(long trancheId, CancellationToken cancellationToken) => service.ReverseTrancheAsync(trancheId, cancellationToken);

    [HttpPost("{bankId:long}/accounts")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<long> AddAccount(long bankId, TrsBankAccountFormDto dto, CancellationToken cancellationToken) =>
        service.SaveAccountAsync(bankId, null, dto, cancellationToken);

    [HttpPut("{bankId:long}/accounts/{accountId:long}")]
    [HasPermission(Permissions.Trs.Edit)]
    public Task<long> UpdateAccount(long bankId, long accountId, TrsBankAccountFormDto dto, CancellationToken cancellationToken) =>
        service.SaveAccountAsync(bankId, accountId, dto, cancellationToken);
}
