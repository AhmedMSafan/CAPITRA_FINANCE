namespace Capitra.Application.Abstractions;

/// <summary>An active user as other users see them: for picking a delegate or a next assignee.</summary>
public sealed record DirectoryUser(
    string UserId, string UserName, string? FullName, IReadOnlyList<string> Roles, string? Department = null, string? EmployeeNo = null);

/// <summary>Reads the users and their roles (the identity tables live in Infrastructure).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyList<DirectoryUser>> ActiveUsersAsync(CancellationToken ct);

    /// <summary>Every role's name, with or without members.</summary>
    Task<IReadOnlyList<string>> RoleNamesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>The active users given this permission itself, through a role or directly; a role with all permissions ("*") does not count (16 Dec 2026, collectors).</summary>
    Task<IReadOnlyList<DirectoryUser>> UsersWithPermissionAsync(string permission, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DirectoryUser>>([]);

    /// <summary>Whether a user is granted a permission, through a role or directly, or all of them.</summary>
    Task<bool> HasPermissionAsync(string userName, string permission, CancellationToken ct) => Task.FromResult(false);
}
