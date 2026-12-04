using System.Reflection;
using Rems.Core.Access;
using Rems.Modules.Accounting;
using Rems.Modules.Crm;
using Rems.Modules.Customers;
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

    private static string[] References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();

    [Fact]
    public void SharedKernel_has_no_platform_dependencies()
    {
        var references = References(SharedKernel);

        Assert.DoesNotContain("Rems.Core", references);
        Assert.DoesNotContain("Rems.Infrastructure", references);
        Assert.DoesNotContain("Rems.Api", references);
        Assert.DoesNotContain("Rems.Modules.Properties", references);
        Assert.DoesNotContain("Rems.Modules.Crm", references);
        Assert.DoesNotContain("Rems.Modules.Customers", references);
        Assert.DoesNotContain("Rems.Modules.Sales", references);
        Assert.DoesNotContain("Rems.Modules.Accounting", references);
    }

    [Fact]
    public void Core_does_not_depend_on_infrastructure_or_modules()
    {
        var references = References(Core);

        Assert.DoesNotContain("Rems.Infrastructure", references);
        Assert.DoesNotContain("Rems.Api", references);
        Assert.DoesNotContain("Rems.Modules.Properties", references);
        Assert.DoesNotContain("Rems.Modules.Crm", references);
        Assert.DoesNotContain("Rems.Modules.Customers", references);
        Assert.DoesNotContain("Rems.Modules.Sales", references);
        Assert.DoesNotContain("Rems.Modules.Accounting", references);
    }

    [Fact]
    public void Modules_do_not_depend_on_each_other_or_infrastructure()
    {
        var properties = References(Properties);
        var crm = References(Crm);
        var customers = References(Customers);
        var sales = References(Sales);
        var accounting = References(Accounting);

        Assert.DoesNotContain("Rems.Infrastructure", properties);
        Assert.DoesNotContain("Rems.Api", properties);
        Assert.DoesNotContain("Rems.Modules.Crm", properties);
        Assert.DoesNotContain("Rems.Modules.Customers", properties);
        Assert.DoesNotContain("Rems.Modules.Sales", properties);

        Assert.DoesNotContain("Rems.Infrastructure", crm);
        Assert.DoesNotContain("Rems.Api", crm);
        Assert.DoesNotContain("Rems.Modules.Properties", crm);
        Assert.DoesNotContain("Rems.Modules.Customers", crm);
        Assert.DoesNotContain("Rems.Modules.Sales", crm);

        Assert.DoesNotContain("Rems.Infrastructure", customers);
        Assert.DoesNotContain("Rems.Api", customers);
        Assert.DoesNotContain("Rems.Modules.Properties", customers);
        Assert.DoesNotContain("Rems.Modules.Crm", customers);
        Assert.DoesNotContain("Rems.Modules.Sales", customers);

        Assert.DoesNotContain("Rems.Infrastructure", sales);
        Assert.DoesNotContain("Rems.Api", sales);
        Assert.DoesNotContain("Rems.Modules.Properties", sales);
        Assert.DoesNotContain("Rems.Modules.Crm", sales);
        Assert.DoesNotContain("Rems.Modules.Customers", sales);

        Assert.DoesNotContain("Rems.Infrastructure", accounting);
        Assert.DoesNotContain("Rems.Api", accounting);
        Assert.DoesNotContain("Rems.Modules.Properties", accounting);
        Assert.DoesNotContain("Rems.Modules.Crm", accounting);
        Assert.DoesNotContain("Rems.Modules.Customers", accounting);
        Assert.DoesNotContain("Rems.Modules.Sales", accounting);
    }

    [Fact]
    public void There_is_no_repository_layer()
    {
        var offenders = new[] { SharedKernel, Core, Properties, Crm, Customers, Sales, Accounting }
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
        var offenders = new[] { Core, Properties, Crm, Customers, Sales, Accounting }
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
        var moduleTypes = new[] { Properties, Crm, Customers, Sales, Accounting }
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => t.Name.EndsWith("Module", StringComparison.Ordinal) && t.IsAbstract && t.IsSealed)
            .ToArray();

        Assert.Equal(5, moduleTypes.Length);
        Assert.All(moduleTypes, t => Assert.Contains(t.GetMethods(BindingFlags.Public | BindingFlags.Static),
            m => m.Name.EndsWith("Endpoints", StringComparison.Ordinal)));
    }
}
