using Capitra.Application.Abstractions;
using Capitra.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Infrastructure.Identity;

public sealed class UserDirectory(CapitraDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyList<DirectoryUser>> ActiveUsersAsync(CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.UserName)
            .Select(x => new { x.Id, x.UserName, x.FullName, x.Department, x.EmployeeNo }).ToListAsync(ct);
        var roles = await (from ur in db.UserRoles.AsNoTracking()
                           join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           select new { ur.UserId, r.Name }).ToListAsync(ct);
        var byUser = roles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Name!).Where(n => n != null).ToList());
        return users.Select(u => new DirectoryUser(u.Id, u.UserName ?? u.Id, u.FullName, byUser.TryGetValue(u.Id, out var r) ? r : [], u.Department, u.EmployeeNo)).ToList();
    }

    public async Task<IReadOnlyList<DirectoryUser>> UsersWithPermissionAsync(string permission, CancellationToken ct)
    {
        // given the permission itself: a role with all permissions ("*") does not make its users collectors (Ahmed, 16 Dec 2026)
        var ids = await GrantedAsync(permission, ct, withAll: false);
        return [.. (await ActiveUsersAsync(ct)).Where(u => ids.Contains(u.UserId))];
    }

    public async Task<bool> HasPermissionAsync(string userName, string permission, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(x => x.UserName == userName).Select(x => x.Id).FirstOrDefaultAsync(ct);
        return user is not null && (await GrantedAsync(permission, ct)).Contains(user);
    }

    /// <summary>The ids of the users granted the permission (or all, "*"), through a role or a claim of their own.</summary>
    private async Task<HashSet<string>> GrantedAsync(string permission, CancellationToken ct, bool withAll = true)
    {
        string[] values = withAll ? [permission, Capitra.Application.Security.Permissions.All] : [permission];
        var byRole = await (from ur in db.UserRoles.AsNoTracking()
                            join rc in db.RoleClaims.AsNoTracking() on ur.RoleId equals rc.RoleId
                            where rc.ClaimType == "permission" && values.Contains(rc.ClaimValue)
                            select ur.UserId).ToListAsync(ct);
        var direct = await db.UserClaims.AsNoTracking().Where(x => x.ClaimType == "permission" && values.Contains(x.ClaimValue))
            .Select(x => x.UserId).ToListAsync(ct);
        return [.. byRole.Concat(direct)];
    }

    public async Task<IReadOnlyList<string>> RoleNamesAsync(CancellationToken ct) =>
        (await db.Roles.AsNoTracking().Select(x => x.Name).ToListAsync(ct)).OfType<string>().OrderBy(x => x).ToList();
}
