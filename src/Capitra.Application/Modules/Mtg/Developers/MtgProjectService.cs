using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>A developer's project, as FINOVA's Projects Details (App 105 page 106).</summary>
public sealed record MtgProjectFormDto(string ProjectCode, string ProjectNameAr, string? ProjectNameEn, string? LocationText, decimal? LandArea,
    string? TitleDeedNo, string? BuildingLicenseNo, DateOnly? BuildingLicenseDate, decimal? ProjectCompletionPct, string? ProjectStatus, bool IsActive,
    int RowVersion);

/// <summary>
/// Projects of a real estate developer (Ahmed, 1 Jan 2027), in place of FINOVA's Projects and Projects Details pages (105, 106): opened from
/// the Developer Workspace. Its status decides whether it takes new portfolios. A project with portfolios or units is not deleted but closed.
/// </summary>
public sealed class MtgProjectService(ICapitraDbContext db)
{
    /// <summary>
    /// The project statuses (Ahmed, 1 Jan 2027), a list in place of FINOVA's free text: a project takes new portfolios (is active) while it is
    /// planned, under construction or completed; on hold or closed it does not.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, bool> Statuses = new Dictionary<string, bool>
    {
        ["PLANNED"] = true, ["UNDER_CONSTRUCTION"] = true, ["COMPLETED"] = true, ["ON_HOLD"] = false, ["CLOSED"] = false,
    };

    public async Task<MtgProjectFormDto> GetAsync(long projectId, CancellationToken ct)
    {
        var p = await db.Set<MtgProject>().AsNoTracking().SingleOrDefaultAsync(x => x.ProjectId == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} was not found.");
        return new(p.ProjectCode, p.ProjectNameAr, p.ProjectNameEn, p.LocationText, p.LandArea, p.TitleDeedNo, p.BuildingLicenseNo,
            p.BuildingLicenseDate, p.ProjectCompletionPct, p.ProjectStatus, p.IsActive, p.RowVersion);
    }

    public async Task<long> CreateAsync(long developerId, MtgProjectFormDto dto, CancellationToken ct)
    {
        if (!await db.Set<MtgDeveloper>().AnyAsync(x => x.DeveloperId == developerId, ct)) throw new NotFoundException($"Developer {developerId} was not found.");
        var p = new MtgProject { DeveloperId = developerId };
        await ApplyAsync(p, dto, ct);
        db.Set<MtgProject>().Add(p);
        await db.SaveChangesAsync(ct);
        return p.ProjectId;
    }

    public async Task UpdateAsync(long projectId, MtgProjectFormDto dto, CancellationToken ct)
    {
        var p = await db.Set<MtgProject>().SingleOrDefaultAsync(x => x.ProjectId == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} was not found.");
        if (p.RowVersion != dto.RowVersion) throw new ConflictException("Someone else changed this project. Open it again.");
        await ApplyAsync(p, dto, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Deletes the project, or makes it inactive when it has portfolios or units: true when deleted.</summary>
    public async Task<bool> DeleteAsync(long projectId, CancellationToken ct)
    {
        var p = await db.Set<MtgProject>().SingleOrDefaultAsync(x => x.ProjectId == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} was not found.");
        var used = await db.Set<MtgPurchasedPortfolio>().AnyAsync(x => x.ProjectId == projectId, ct)
            || await db.Set<MtgProjectUnit>().AnyAsync(x => x.ProjectId == projectId, ct);
        if (used)
        {
            p.IsActive = false;
            p.ProjectStatus = "CLOSED";
            await db.SaveChangesAsync(ct);
            return false;
        }
        db.Set<MtgProject>().Remove(p);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task ApplyAsync(MtgProject p, MtgProjectFormDto dto, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var code = (dto.ProjectCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) errors["projectCode"] = ["Enter the project code."];
        else if (code.Length > 30) errors["projectCode"] = ["The code is at most 30 characters."];
        else if (await db.Set<MtgProject>().AnyAsync(x => x.ProjectCode == code && x.ProjectId != p.ProjectId, ct)) errors["projectCode"] = ["Another project has this code."];
        if (string.IsNullOrWhiteSpace(dto.ProjectNameAr)) errors["projectNameAr"] = ["Enter the Arabic name."];
        if (dto.ProjectStatus is null || !Statuses.ContainsKey(dto.ProjectStatus)) errors["projectStatus"] = ["Choose the project status."];
        if (dto.ProjectCompletionPct is < 0 or > 100) errors["projectCompletionPct"] = ["Enter 0 to 100."];
        if (dto.LandArea is < 0) errors["landArea"] = ["The land area cannot be negative."];
        if (errors.Count > 0) throw new BusinessValidationException(errors);
        p.ProjectCode = code;
        p.ProjectNameAr = dto.ProjectNameAr.Trim();
        p.ProjectNameEn = Clean(dto.ProjectNameEn);
        p.LocationText = Clean(dto.LocationText);
        p.LandArea = dto.LandArea;
        p.TitleDeedNo = Clean(dto.TitleDeedNo);
        p.BuildingLicenseNo = Clean(dto.BuildingLicenseNo);
        p.BuildingLicenseDate = dto.BuildingLicenseDate;
        p.ProjectCompletionPct = dto.ProjectCompletionPct;
        p.ProjectStatus = dto.ProjectStatus;
        p.IsActive = Statuses[dto.ProjectStatus!];
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
