namespace Rems.Core.Access;

/// <summary>
/// The computed answer to "what may this user see and do right now?".
/// Modules drive navigation visibility; permissions drive API gates.
/// </summary>
public sealed record AccessSnapshot(
    Guid UserId,
    string Email,
    string DisplayName,
    bool IsSystemAdmin,
    IReadOnlySet<string> Modules,
    IReadOnlySet<string> Permissions,
    IReadOnlyList<string> Roles,
    IReadOnlySet<string> DeniedModules)
{
    public bool HasModule(string moduleCode) =>
        IsSystemAdmin || Modules.Contains(moduleCode);

    public bool HasPermission(string permissionCode) =>
        IsSystemAdmin || Permissions.Contains(permissionCode);
}

public interface IAccessService
{
    Task<AccessSnapshot> GetSnapshotAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasModuleAsync(Guid userId, string moduleCode, CancellationToken cancellationToken = default);
    Task<bool> HasPermissionAsync(Guid userId, string permissionCode, CancellationToken cancellationToken = default);
    void Invalidate(Guid userId);
}
