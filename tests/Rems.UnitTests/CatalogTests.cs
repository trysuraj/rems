using Rems.Core.Access;

namespace Rems.UnitTests;

public class CatalogTests
{
    [Fact]
    public void Module_catalogue_contains_every_documented_module()
    {
        Assert.Equal(19, ModuleCatalog.All.Count);

        var expected = new[]
        {
            "core", "properties", "crm", "customers", "sales", "accounting", "procurement",
            "inventory", "investment", "budgeting", "assets", "hr", "documents", "messaging",
            "marketing", "workspace", "helpdesk", "reports", "settings"
        };

        Assert.Equal(expected.Order(), ModuleCatalog.All.Select(m => m.Code).Order());
    }

    [Fact]
    public void Module_codes_routes_and_short_codes_are_unique()
    {
        Assert.Equal(ModuleCatalog.All.Count, ModuleCatalog.All.Select(m => m.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(ModuleCatalog.All.Count, ModuleCatalog.All.Select(m => m.Route).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(ModuleCatalog.All.Count, ModuleCatalog.All.Select(m => m.ShortCode).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_permission_belongs_to_a_known_module()
    {
        Assert.NotEmpty(PermissionCatalog.All);

        foreach (var permission in PermissionCatalog.All)
        {
            Assert.True(ModuleCatalog.ByCode.ContainsKey(permission.ModuleCode),
                $"Permission {permission.Code} references unknown module {permission.ModuleCode}.");
            Assert.StartsWith($"{permission.ModuleCode}.{permission.Resource}.", permission.Code);
        }
    }

    [Fact]
    public void Permission_codes_are_unique()
    {
        var duplicates = PermissionCatalog.All
            .GroupBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();

        Assert.Empty(duplicates);
    }

    [Fact]
    public void Core_permissions_gate_administration()
    {
        var core = PermissionCatalog.CodesForModule("core");

        Assert.Contains("core.users.read", core);
        Assert.Contains("core.roles.assign", core);
        Assert.Contains("core.audit.verify", core);
        Assert.Contains("core.settings.configure", core);
    }
}
