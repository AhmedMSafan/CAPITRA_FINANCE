using Capitra.Api.Security;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Fin;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Adm;

/// <summary>Administration > Company profile. Reading needs ADM.SETTINGS.VIEW; changing needs ADM.SETTINGS.EDIT (no second user: setup).</summary>
[ApiController]
[Route("api/fin/company")]
public sealed class FinCompanyController(FinCompanyService company) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<FinCompanyPageDto> Get(CancellationToken ct) => company.GetAsync(ct);

    [HttpGet("history")]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<IReadOnlyList<FinCompanyHistoryDto>> History(CancellationToken ct) => company.HistoryAsync(ct);

    [HttpPost("primary/{legalEntityId:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> MakePrimary(long legalEntityId, CancellationToken ct)
    {
        await company.MakePrimaryAsync(legalEntityId, ct);
        return await company.GetAsync(ct);
    }

    [HttpPut("profile")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> SaveProfile(FinCompanyProfileSaveDto dto, CancellationToken ct)
    {
        await company.SaveProfileAsync(dto, ct);
        return await company.GetAsync(ct);
    }

    [HttpPost("shareholders")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> AddShareholder(FinShareholderSaveDto dto, CancellationToken ct)
    {
        await company.SaveShareholderAsync(null, dto, ct);
        return await company.GetAsync(ct);
    }

    [HttpPut("shareholders/{id:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> SaveShareholder(long id, FinShareholderSaveDto dto, CancellationToken ct)
    {
        await company.SaveShareholderAsync(id, dto, ct);
        return await company.GetAsync(ct);
    }

    [HttpDelete("shareholders/{id:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> RemoveShareholder(long id, CancellationToken ct)
    {
        await company.RemoveShareholderAsync(id, ct);
        return await company.GetAsync(ct);
    }

    [HttpPost("board")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> AddBoardMember(FinBoardMemberSaveDto dto, CancellationToken ct)
    {
        await company.SaveBoardMemberAsync(null, dto, ct);
        return await company.GetAsync(ct);
    }

    [HttpPut("board/{id:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> SaveBoardMember(long id, FinBoardMemberSaveDto dto, CancellationToken ct)
    {
        await company.SaveBoardMemberAsync(id, dto, ct);
        return await company.GetAsync(ct);
    }

    [HttpDelete("board/{id:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> RemoveBoardMember(long id, CancellationToken ct)
    {
        await company.RemoveBoardMemberAsync(id, ct);
        return await company.GetAsync(ct);
    }

    [HttpPost("logo")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    [RequestSizeLimit(FinCompanyService.MaxLogoBytes + 64 * 1024)]
    public async Task<FinCompanyPageDto> SaveLogo(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > FinCompanyService.MaxLogoBytes)
            throw BusinessValidationException.For("file", "The logo is empty or larger than 512 KB.");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        await company.SaveLogoAsync(file.FileName, buffer.ToArray(), ct);
        return await company.GetAsync(ct);
    }

    [HttpDelete("logo")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public async Task<FinCompanyPageDto> RemoveLogo(CancellationToken ct)
    {
        await company.RemoveLogoAsync(ct);
        return await company.GetAsync(ct);
    }
}
