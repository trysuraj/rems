using Rems.SharedKernel.Domain;

namespace Rems.Core.Domain;

public sealed class AppUser : Entity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? JobTitle { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSystemAdmin { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    public ICollection<UserRole> Roles { get; set; } = [];
    public ICollection<UserPermission> Permissions { get; set; } = [];
    public ICollection<UserModuleAccess> ModuleAccess { get; set; } = [];

    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public void RegisterSuccessfulLogin(DateTimeOffset at) => LastLoginAt = at;
}
