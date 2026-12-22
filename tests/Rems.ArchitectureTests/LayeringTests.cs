using System.Reflection;
using Rems.Core.Access;
using Rems.Modules.Accounting;
using Rems.Modules.Budgeting;
using Rems.Modules.Assets;
using Rems.Modules.Crm;
using Rems.Modules.Customers;
using Rems.Modules.Documents;
using Rems.Modules.Hr;
using Rems.Modules.Inventory;
using Rems.Modules.Investment;
using Rems.Modules.Messaging;
using Rems.Modules.Marketing;
using Rems.Modules.Workspace;
using Rems.Modules.HelpDesk;
using Rems.Modules.Reports;
using Rems.Modules.Settings;
using Rems.Modules.Procurement;
using Rems.Modules.Properties;
using Rems.Modules.Sales;
using Rems.SharedKernel.Domain;

namespace Rems.ArchitectureTests;

public class LayeringTests
{
    private static readonly Assembly SharedKernel = typeof(Entity).Assembly;
    private static readonly Assembly Core = typeof(ModuleCatalog).Assembly;
    private static readonly Assembly Properties = typeof(PropertiesModule).Assembly;
    private static readonly Assembly Crm = typeof(CrmModule).Assembly;
    private static readonly Assembly Customers = typeof(CustomersModule).Assembly;
    private static readonly Assembly Sales = typeof(SalesModule).Assembly;
    private static readonly Assembly Accounting = typeof(AccountingModule).Assembly;
    private static readonly Assembly Procurement = typeof(ProcurementModule).Assembly;
    private static readonly Assembly Inventory = typeof(InventoryModule).Assembly;
    private static readonly Assembly Investment = typeof(InvestmentModule).Assembly;
    private static readonly Assembly Budgeting = typeof(BudgetingModule).Assembly;
    private static readonly Assembly Assets = typeof(AssetsModule).Assembly;
    private static readonly Assembly Hr = typeof(HrModule).Assembly;
    private static readonly Assembly Documents = typeof(DocumentsModule).Assembly;
    private static readonly Assembly Messaging = typeof(MessagingModule).Assembly;
    private static readonly Assembly Marketing = typeof(MarketingModule).Assembly;
    private static readonly Assembly Workspace = typeof(WorkspaceModule).Assembly;
    private static readonly Assembly HelpDesk = typeof(HelpDeskModule).Assembly;
    private static readonly Assembly Reports = typeof(ReportsModule).Assembly;
    private static readonly Assembly Settings = typeof(SettingsModule).Assembly;

    private static readonly Assembly[] BusinessModules =
        [Properties, Crm, Customers, Sales, Accounting, Procurement, Inventory, Investment, Budgeting, Assets, Hr, Documents, Messaging, Marketing, Workspace, HelpDesk, Reports, Settings];

    private static readonly string[] ModuleNames =
    [
        "Rems.Modules.Properties", "Rems.Modules.Crm", "Rems.Modules.Customers",
        "Rems.Modules.Sales", "Rems.Modules.Accounting", "Rems.Modules.Procurement",
        "Rems.Modules.Inventory", "Rems.Modules.Investment", "Rems.Modules.Budgeting",
        "Rems.Modules.Assets", "Rems.Modules.Hr", "Rems.Modules.Documents", "Rems.Modules.Messaging",
        "Rems.Modules.Marketing", "Rems.Modules.Workspace", "Rems.Modules.HelpDesk",
        "Rems.Modules.Reports", "Rems.Modules.Settings"
    ];

    private static string[] References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();

    [Fact]
    public void SharedKernel_has_no_platform_dependencies()
    {
        var references = References(SharedKernel);

        Assert.DoesNotContain("Rems.Core", references);
        Assert.DoesNotContain("Rems.Infrastructure", references);
        Assert.DoesNotContain("Rems.Api", references);
        Assert.All(ModuleNames, name => Assert.DoesNotContain(name, references));
    }

    [Fact]
    public void Core_does_not_depend_on_infrastructure_or_modules()
    {
        var references = References(Core);

        Assert.DoesNotContain("Rems.Infrastructure", references);
        Assert.DoesNotContain("Rems.Api", references);
        Assert.All(ModuleNames, name => Assert.DoesNotContain(name, references));
    }

    [Fact]
    public void Modules_do_not_depend_on_each_other_or_infrastructure()
    {
        foreach (var module in BusinessModules)
        {
            var references = References(module);
            var ownName = module.GetName().Name;

            Assert.DoesNotContain("Rems.Infrastructure", references);
            Assert.DoesNotContain("Rems.Api", references);
            Assert.All(ModuleNames.Where(name => name != ownName),
                name => Assert.DoesNotContain(name, references));
        }
    }

    [Fact]
    public void There_is_no_repository_layer()
    {
        var offenders = new[] { SharedKernel, Core }
            .Concat(BusinessModules)
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Name.EndsWith("Repository", StringComparison.OrdinalIgnoreCase)
                        || t.Name.EndsWith("Repository`1", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.FullName)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Handlers_never_take_a_concrete_db_context()
    {
        var offenders = new[] { Core }
            .Concat(BusinessModules)
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Name.EndsWith("Handler", StringComparison.Ordinal))
            .SelectMany(t => t.GetConstructors())
            .SelectMany(c => c.GetParameters())
            .Where(p => p.ParameterType.Name is "RemsDbContext" or "DbContext")
            .Select(p => $"{p.Member.DeclaringType?.FullName}.{p.Name}")
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Every_module_ships_a_registration_entry_point()
    {
        var moduleTypes = BusinessModules
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => t.Name.EndsWith("Module", StringComparison.Ordinal) && t.IsAbstract && t.IsSealed)
            .ToArray();

        Assert.Equal(18, moduleTypes.Length);
        Assert.All(moduleTypes, t => Assert.Contains(t.GetMethods(BindingFlags.Public | BindingFlags.Static),
            m => m.Name.EndsWith("Endpoints", StringComparison.Ordinal)));
    }
}
