using Rems.SharedKernel.Domain;

namespace Rems.Core.Domain;

public sealed class ModuleDefinition : Entity
{
    public string Code { get; set; } = string.Empty;
    public string ShortCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsCore { get; set; }
}

public sealed class PermissionDefinition : Entity
{
    public string Code { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public string Resource { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSensitive { get; set; }
}

public sealed class AppRole : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<RolePermission> Permissions { get; set; } = [];
    public ICollection<RoleModule> Modules { get; set; } = [];
    public ICollection<UserRole> Users { get; set; } = [];
}

public sealed class RolePermission : Entity
{
    public Guid RoleId { get; set; }
    public string PermissionCode { get; set; } = string.Empty;
    public AppRole? Role { get; set; }
}

public sealed class RoleModule : Entity
{
    public Guid RoleId { get; set; }
    public string ModuleCode { get; set; } = string.Empty;
    public AppRole? Role { get; set; }
}

public sealed class UserRole : Entity
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public AppUser? User { get; set; }
    public AppRole? Role { get; set; }
}

public enum AccessEffect
{
    Allow = 0,
    Deny = 1
}

public sealed class UserPermission : Entity
{
    public Guid UserId { get; set; }
    public string PermissionCode { get; set; } = string.Empty;
    public AccessEffect Effect { get; set; } = AccessEffect.Allow;
    public string? Reason { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public AppUser? User { get; set; }
}

/// <summary>Per-user module shield. Deny always wins over a role-derived grant.</summary>
public sealed class UserModuleAccess : Entity
{
    public Guid UserId { get; set; }
    public string ModuleCode { get; set; } = string.Empty;
    public AccessEffect Effect { get; set; } = AccessEffect.Allow;
    public string? Reason { get; set; }
    public AppUser? User { get; set; }
}
