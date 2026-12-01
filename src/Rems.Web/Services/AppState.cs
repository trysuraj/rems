using Rems.Web.Models;

namespace Rems.Web.Services;

/// <summary>
/// Session-scoped cache of the signed-in user, navigation and branding. The API remains
/// the source of truth; this only avoids refetching on every layout render.
/// </summary>
public sealed class AppState(ApiClient api)
{
    private Task? _loading;

    public MeDto? Me { get; private set; }
    public IReadOnlyList<NavigationItem> Navigation { get; private set; } = [];
    public BrandingDto? Branding { get; private set; }
    public bool Loaded { get; private set; }

    public event Action? Changed;

    public string ProductName => Branding?.ProductName ?? "Real Estate Management System";
    public string ProductShortName => Branding?.ProductShortName ?? "REMS";
    public string PrimaryColor => Branding?.PrimaryColor ?? "#0f766e";
    public string AccentColor => Branding?.AccentColor ?? "#f59e0b";
    public string Tagline => Branding?.Tagline ?? "Developments, sales and operations in one platform.";

    public bool HasModule(string code) =>
        Me is not null && (Me.IsSystemAdmin || Me.Modules.Contains(code));

    public bool Can(string permission) =>
        Me is not null && (Me.IsSystemAdmin || Me.Permissions.Contains(permission));

    public Task LoadAsync(bool force = false)
    {
        if (Loaded && !force) return Task.CompletedTask;
        return _loading ??= LoadCoreAsync();
    }

    private async Task LoadCoreAsync()
    {
        try
        {
            Me = await api.GetAsync<MeDto>("/api/v1/core/me");
            Navigation = await api.GetAsync<List<NavigationItem>>("/api/v1/core/me/navigation");
            Branding = Me.Profile;
            Loaded = true;
            Changed?.Invoke();
        }
        finally
        {
            _loading = null;
        }
    }

    public void SetBranding(BrandingDto branding)
    {
        Branding = branding;
        Changed?.Invoke();
    }

    public void Clear()
    {
        Me = null;
        Navigation = [];
        Loaded = false;
        Changed?.Invoke();
    }
}
