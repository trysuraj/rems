using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Infrastructure.Persistence;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;

namespace Rems.Infrastructure.Access;

/// <summary>
/// Computes effective module and permission grants from roles plus direct user grants.
/// Deny always wins; permissions are intersected with the assigned modules; a short-lived
/// cache keeps the hot path cheap without letting revocation go unnoticed for long.
/// </summary>
public sealed class AccessService(RemsDbContext db, IMemoryCache cache, IClock clock) : IAccessService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(45);

    public async Task<AccessSnapshot> GetSnapshotAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"access:{userId}";
        if (cache.TryGetValue(cacheKey, out AccessSnapshot? cached) && cached is not null)
            return cached;

        var user = await db.Users.AsNoTracking()
            .AsSplitQuery()
            .Include(u => u.Roles).ThenInclude(r => r.Role!).ThenInclude(r => r.Permissions)
            .Include(u => u.Roles).ThenInclude(r => r.Role!).ThenInclude(r => r.Modules)
            .Include(u => u.Permissions)
            .Include(u => u.ModuleAccess)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User", userId);

        if (!user.IsActive)
        {
            var empty = new AccessSnapshot(user.Id, user.Email, user.DisplayName, false,
                new HashSet<string>(), new HashSet<string>(), [], new HashSet<string>());
            cache.Set(cacheKey, empty, CacheDuration);
            return empty;
        }

        var enabledModules = await db.Modules.AsNoTracking()
            .Where(m => m.IsEnabled)
            .Select(m => m.Code)
            .ToListAsync(cancellationToken);

        AccessSnapshot snapshot;

        if (user.IsSystemAdmin)
        {
            snapshot = new AccessSnapshot(
                user.Id, user.Email, user.DisplayName, true,
                new HashSet<string>(enabledModules, StringComparer.OrdinalIgnoreCase),
                new HashSet<string>(PermissionCatalog.All.Select(p => p.Code), StringComparer.OrdinalIgnoreCase),
                ["SYSTEM"],
                new HashSet<string>());
        }
        else
        {
            var now = clock.UtcNow;
            var roles = user.Roles
                .Where(r => r.Role is { IsActive: true })
                .Select(r => r.Role!)
                .ToList();

            var moduleGrants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var moduleDenies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var permissionGrants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var permissionDenies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // An explicit per-user module assignment is an allow-list: it narrows whatever the
            // role bundles would otherwise expose. This is what makes "assign only the modules
            // this person needs" true even when a role carries a wider bundle. When no explicit
            // assignment exists, the role bundle remains the source of module access.
            var explicitModules = user.ModuleAccess
                .Where(m => m.Effect == AccessEffect.Allow)
                .Select(m => m.ModuleCode)
                .ToList();
            var hasExplicitModules = explicitModules.Count > 0;

            foreach (var role in roles)
            {
                if (!hasExplicitModules)
                {
                    foreach (var module in role.Modules)
                        moduleGrants.Add(module.ModuleCode);
                }

                foreach (var permission in role.Permissions)
                    permissionGrants.Add(permission.PermissionCode);
            }

            foreach (var module in explicitModules)
                moduleGrants.Add(module);

            foreach (var direct in user.ModuleAccess)
            {
                if (direct.Effect == AccessEffect.Deny) moduleDenies.Add(direct.ModuleCode);
            }

            foreach (var direct in user.Permissions)
            {
                if (direct.ExpiresAt.HasValue && direct.ExpiresAt.Value <= now) continue;
                if (direct.Effect == AccessEffect.Deny) permissionDenies.Add(direct.PermissionCode);
                else permissionGrants.Add(direct.PermissionCode);
            }

            var enabled = new HashSet<string>(enabledModules, StringComparer.OrdinalIgnoreCase);
            var modules = ExpandModules(moduleGrants, enabled)
                .Where(m => !moduleDenies.Contains(m) && enabled.Contains(m))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var permissions = ExpandPermissions(permissionGrants)
                .Where(p => !MatchesAny(permissionDenies, p))
                .Where(p => modules.Contains(ModuleOf(p)))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            snapshot = new AccessSnapshot(
                user.Id, user.Email, user.DisplayName, false,
                modules, permissions,
                roles.Select(r => r.Code).ToArray(),
                moduleDenies);
        }

        cache.Set(cacheKey, snapshot, CacheDuration);
        return snapshot;
    }

    public async Task<bool> HasModuleAsync(Guid userId, string moduleCode, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetSnapshotAsync(userId, cancellationToken);
        return snapshot.HasModule(moduleCode);
    }

    public async Task<bool> HasPermissionAsync(Guid userId, string permissionCode, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetSnapshotAsync(userId, cancellationToken);
        return snapshot.HasPermission(permissionCode);
    }

    public void Invalidate(Guid userId) => cache.Remove($"access:{userId}");

    private static string ModuleOf(string permissionCode)
    {
        var index = permissionCode.IndexOf('.');
        return index <= 0 ? "core" : permissionCode[..index];
    }

    private static IEnumerable<string> ExpandModules(IEnumerable<string> grants, IReadOnlySet<string> enabled)
    {
        foreach (var grant in grants)
        {
            if (grant is "*")
            {
                foreach (var module in enabled) yield return module;
            }
            else if (grant.EndsWith(".*", StringComparison.Ordinal))
            {
                var prefix = grant[..^1];
                foreach (var module in enabled.Where(m => m.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    yield return module;
            }
            else
            {
                yield return grant;
            }
        }
    }

    private static IEnumerable<string> ExpandPermissions(IEnumerable<string> grants)
    {
        foreach (var grant in grants)
        {
            if (grant is "*")
            {
                foreach (var permission in PermissionCatalog.All) yield return permission.Code;
            }
            else if (grant.EndsWith(".*", StringComparison.Ordinal))
            {
                var prefix = grant[..^1];
                foreach (var permission in PermissionCatalog.All
                             .Where(p => p.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    yield return permission.Code;
                }
            }
            else
            {
                yield return grant;
            }
        }
    }

    private static bool MatchesAny(IReadOnlySet<string> patterns, string permissionCode)
    {
        if (patterns.Contains(permissionCode)) return true;
        foreach (var pattern in patterns)
        {
            if (pattern is "*") return true;
            if (pattern.EndsWith(".*", StringComparison.Ordinal) &&
                permissionCode.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
