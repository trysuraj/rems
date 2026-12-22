using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Infrastructure.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.Modules.Budgeting.Domain;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Documents.Domain;
using Rems.Modules.Crm.Domain;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Messaging.Domain;
using Rems.Modules.Marketing.Domain;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.HelpDesk.Domain;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Settings.Domain;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Properties.Domain;
using Rems.Modules.Sales.Domain;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure.Seeding;

/// <summary>
/// Idempotent bootstrap: modules, permission catalogue, editable role templates, the
/// single application profile, demo users and a small realistic data set.
/// </summary>
public sealed class DatabaseSeeder(
    RemsDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    AuditSaveChangesInterceptor auditInterceptor,
    IClock clock,
    ILogger<DatabaseSeeder> logger)
{
    public const string DefaultPassword = "Admin#12345";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        auditInterceptor.IsSuppressed = true;
        try
        {
            await SeedModulesAsync(cancellationToken);
            await SeedPermissionsAsync(cancellationToken);
            await SeedRolesAsync(cancellationToken);
            await SeedProfileAsync(cancellationToken);
            await SeedUsersAsync(cancellationToken);
            await SeedDemoDataAsync(cancellationToken);
        }
        finally
        {
            auditInterceptor.IsSuppressed = false;
        }
    }

    private async Task SeedModulesAsync(CancellationToken ct)
    {
        var existing = await db.Modules.Select(m => m.Code).ToListAsync(ct);
        var known = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        foreach (var module in ModuleCatalog.All.Where(m => !known.Contains(m.Code)))
        {
            db.Modules.Add(new ModuleDefinition
            {
                Code = module.Code,
                ShortCode = module.ShortCode,
                Name = module.Name,
                Description = module.Description,
                Icon = module.Icon,
                Route = module.Route,
                SortOrder = module.SortOrder,
                IsEnabled = true,
                IsCore = module.IsCore
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var catalogue = PermissionCatalog.All.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
        var existing = await db.Permissions.ToListAsync(ct);

        // Remove catalogue entries that no longer ship (for example the placeholder baseline
        // permission seeded for a module before its real permissions were published).
        var obsolete = existing.Where(p => !catalogue.ContainsKey(p.Code)).ToList();
        if (obsolete.Count > 0)
        {
            var obsoleteCodes = obsolete.Select(p => p.Code).ToArray();
            var roleGrants = await db.RolePermissions
                .Where(rp => obsoleteCodes.Contains(rp.PermissionCode))
                .ToListAsync(ct);
            var userGrants = await db.UserPermissions
                .Where(up => obsoleteCodes.Contains(up.PermissionCode))
                .ToListAsync(ct);
            db.RolePermissions.RemoveRange(roleGrants);
            db.UserPermissions.RemoveRange(userGrants);
            db.Permissions.RemoveRange(obsolete);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Removed {Count} obsolete permissions", obsolete.Count);
        }

        var known = existing
            .Where(p => catalogue.ContainsKey(p.Code))
            .Select(p => p.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var permission in PermissionCatalog.All.Where(p => !known.Contains(p.Code)))
        {
            db.Permissions.Add(new PermissionDefinition
            {
                Code = permission.Code,
                ModuleCode = permission.ModuleCode,
                Resource = permission.Resource,
                Action = permission.Action,
                Description = permission.Description,
                IsSensitive = permission.IsSensitive
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        var existing = await db.Roles
            .Include(r => r.Permissions)
            .Include(r => r.Modules)
            .ToListAsync(ct);

        var readPermissions = PermissionCatalog.All
            .Where(p => (p.Action is "read" or "export") && !p.IsSensitive)
            .Select(p => p.Code)
            .ToArray();

        var definitions = new[]
        {
            new RoleDefinition("PLATFORM_ADMIN", "Platform Administrator",
                "Full platform configuration and all business modules.", ["*"], ["*"]),
            new RoleDefinition("COMPANY_ADMIN", "Company Administrator",
                "Structure, users and branding with broad business access.",
                ["core.*", "properties.*", "crm.*", "customers.*", "sales.*", "accounting.*", "procurement.*", "inventory.*", "investment.*", "reports.*", "settings.*"], ["*"]),
            new RoleDefinition("SALES_DIRECTOR", "Sales Director",
                "Revenue ownership, pricing approvals and sales performance.",
                ["sales.*", "customers.*", "properties.*", "reports.*"],
                ["sales", "customers", "properties", "reports"]),
            new RoleDefinition("SALES_MANAGER", "Sales Manager",
                "Team pipeline, quotations, contracts, pricing and customer relationships.",
                ["sales.*", "crm.*", "properties.*", "customers.*", "reports.*"],
                ["sales", "crm", "properties", "customers", "reports"]),
            new RoleDefinition("SALES_REP", "Sales Representative",
                "Own leads, quotations, contracts, customer onboarding and plot reads.",
                ["crm.leads.*", "crm.activities.*", "crm.opportunities.*",
                 "properties.developments.read", "properties.plots.read", "properties.reservations.*",
                 "customers.customers.read", "customers.customers.create", "customers.customers.update",
                 "customers.kyc.read", "customers.kyc.create", "customers.interactions.*",
                 "sales.quotes.read", "sales.quotes.create", "sales.quotes.update", "sales.quotes.send",
                 "sales.contracts.read", "sales.contracts.create", "sales.contracts.update", "sales.contracts.submit",
                 "sales.payment-plans.read", "sales.payment-plans.preview", "sales.payment-plans.create",
                 "sales.instalments.read", "sales.instalments.pay",
                 "sales.discounts.read", "sales.discounts.request",
                 "sales.targets.read", "sales.dashboard.read", "sales.lookups.read"],
                ["crm", "properties", "customers", "sales"]),
            new RoleDefinition("ESTATE_MANAGER", "Estate Manager",
                "Developments, plots, allocations, transfers and handover.",
                ["properties.*", "workspace.*"], ["properties", "workspace"]),
            new RoleDefinition("FUND_MANAGER", "Fund Manager",
                "Investor relationships, capital calls, distributions and fund performance.",
                ["investment.*"], ["investment"]),
            new RoleDefinition("BUDGET_MANAGER", "Budget Manager",
                "Prepare budgets, submit for approval and monitor variance.",
                ["budgeting.*"], ["budgeting"]),
            new RoleDefinition("ASSET_MANAGER", "Asset Manager",
                "Maintain the fixed-asset register, depreciation and maintenance schedule.",
                ["assets.*"], ["assets"]),
            new RoleDefinition("HR_MANAGER", "HR Manager",
                "Employee records, departments, leave decisions, timesheets and payroll preparation.",
                ["hr.*"], ["hr"]),
            new RoleDefinition("DOCUMENT_CONTROLLER", "Document Controller",
                "Document library, version control, review decisions and retention.",
                ["documents.*"], ["documents"]),
            new RoleDefinition("MESSAGING_OFFICER", "Messaging Officer",
                "Message templates, outbox composition and delivery status tracking.",
                ["messaging.*"], ["messaging"]),
            new RoleDefinition("MARKETING_OFFICER", "Marketing Officer",
                "Campaign planning, audience management, attribution and marketing performance.",
                ["marketing.*"], ["marketing"]),
            new RoleDefinition("WORKSPACE_MANAGER", "Workspace Manager",
                "Projects, tasks, snags and site diaries across active developments.",
                ["workspace.*"], ["workspace"]),
            new RoleDefinition("HELPDESK_MANAGER", "Help Desk Manager",
                "Support tickets, SLA tracking, knowledge base and customer satisfaction.",
                ["helpdesk.*"], ["helpdesk"]),
            new RoleDefinition("REPORTS_ANALYST", "Reports Analyst",
                "KPI library, saved views, scheduled exports and run history.",
                ["reports.*"], ["reports"]),
            new RoleDefinition("SETTINGS_ADMIN", "Settings Administrator",
                "Lookup lists, number sequences, custom fields, localisation and configuration overview.",
                ["settings.*"], ["settings"]),
            new RoleDefinition("AUDITOR", "Auditor",
                "Read-only across every module plus audit evidence.",
                [.. readPermissions, "core.audit.*"], ["*"]),
            new RoleDefinition("READ_ONLY", "Read-only",
                "Catalogue and operational reads with no writes.",
                readPermissions, ["*"])
        };

        foreach (var definition in definitions)
        {
            var role = existing.FirstOrDefault(r => r.Code == definition.Code);
            if (role is null)
            {
                role = new AppRole
                {
                    Code = definition.Code,
                    Name = definition.Name,
                    Description = definition.Description,
                    IsSystem = true,
                    IsActive = true
                };
                db.Roles.Add(role);
            }

            var knownPermissions = role.Permissions.Select(p => p.PermissionCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var code in ExpandPermissions(definition.PermissionPatterns))
            {
                if (knownPermissions.Add(code))
                {
                    role.Permissions.Add(new RolePermission { RoleId = role.Id, PermissionCode = code });
                }
            }

            var knownModules = role.Modules.Select(m => m.ModuleCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var module in ExpandModules(definition.ModulePatterns))
            {
                if (knownModules.Add(module))
                {
                    role.Modules.Add(new RoleModule { RoleId = role.Id, ModuleCode = module });
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedProfileAsync(CancellationToken ct)
    {
        if (await db.Profiles.AnyAsync(ct)) return;

        db.Profiles.Add(new AppProfile
        {
            ProductName = AppProfile.DefaultProductName,
            ProductShortName = AppProfile.DefaultShortName,
            Tagline = "Developments, sales and operations in one platform.",
            PrimaryColor = "#0f766e",
            AccentColor = "#f59e0b",
            SupportEmail = "support@rems.local",
            DefaultLocale = "en-GB",
            TimeZone = "UTC",
            FiscalYearStartMonth = 1,
            RequireExplicitModuleAssignment = true
        });

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedUsersAsync(CancellationToken ct)
    {
        var roles = await db.Roles.ToListAsync(ct);

        await EnsureUserAsync("admin@rems.local", "System Administrator", "Platform Administration",
            "PLATFORM_ADMIN", isSystemAdmin: true, modules: ["*"], denies: [], roles, ct);

        await EnsureUserAsync("sales@rems.local", "Sofia Mwangi", "Sales Representative",
            "SALES_REP", isSystemAdmin: false, modules: ["crm", "properties", "sales"], denies: ["customers"], roles, ct);

        await EnsureUserAsync("estate@rems.local", "Daniel Otieno", "Estate Manager",
            "ESTATE_MANAGER", isSystemAdmin: false, modules: ["properties", "workspace"], denies: [], roles, ct);

        await EnsureUserAsync("fund@rems.local", "Grace Kimaro", "Fund Manager",
            "FUND_MANAGER", isSystemAdmin: false, modules: ["investment"], denies: [], roles, ct);

        await EnsureUserAsync("budget@rems.local", "Neema Mushi", "Budget Manager",
            "BUDGET_MANAGER", isSystemAdmin: false, modules: ["budgeting"], denies: [], roles, ct);

        await EnsureUserAsync("assets@rems.local", "Juma Mwakalinga", "Asset Manager",
            "ASSET_MANAGER", isSystemAdmin: false, modules: ["assets"], denies: [], roles, ct);

        await EnsureUserAsync("hr@rems.local", "Amina Msuya", "HR Manager",
            "HR_MANAGER", isSystemAdmin: false, modules: ["hr"], denies: [], roles, ct);

        await EnsureUserAsync("documents@rems.local", "Salma Mkwawa", "Document Controller",
            "DOCUMENT_CONTROLLER", isSystemAdmin: false, modules: ["documents"], denies: [], roles, ct);

        await EnsureUserAsync("messaging@rems.local", "Josephine Massawe", "Messaging Officer",
            "MESSAGING_OFFICER", isSystemAdmin: false, modules: ["messaging"], denies: [], roles, ct);

        await EnsureUserAsync("marketing@rems.local", "Zawadi Mwakyusa", "Marketing Officer",
            "MARKETING_OFFICER", isSystemAdmin: false, modules: ["marketing"], denies: [], roles, ct);

        await EnsureUserAsync("workspace@rems.local", "Baraka Mwita", "Workspace Manager",
            "WORKSPACE_MANAGER", isSystemAdmin: false, modules: ["workspace"], denies: [], roles, ct);

        await EnsureUserAsync("helpdesk@rems.local", "Neema Kessy", "Help Desk Manager",
            "HELPDESK_MANAGER", isSystemAdmin: false, modules: ["helpdesk"], denies: [], roles, ct);

        await EnsureUserAsync("reports@rems.local", "Rehama Mwangi", "Reports Analyst",
            "REPORTS_ANALYST", isSystemAdmin: false, modules: ["reports"], denies: [], roles, ct);

        await EnsureUserAsync("settings@rems.local", "Neema Mrema", "Settings Administrator",
            "SETTINGS_ADMIN", isSystemAdmin: false, modules: ["settings"], denies: [], roles, ct);

        await EnsureUserAsync("auditor@rems.local", "Amina Hassan", "Internal Auditor",
            "AUDITOR", isSystemAdmin: false, modules: ["*"], denies: [], roles, ct);

        // Module-scoped account: the explicit allow-list narrows the role bundle to customers only.
        await EnsureUserAsync("care@rems.local", "Care Agent", "Customer Care",
            "SALES_REP", isSystemAdmin: false, modules: ["customers"], denies: [], roles, ct,
            password: "Care#12345");
    }

    private async Task EnsureUserAsync(
        string email,
        string displayName,
        string jobTitle,
        string roleCode,
        bool isSystemAdmin,
        string[] modules,
        string[] denies,
        List<AppRole> roles,
        CancellationToken ct,
        string password = DefaultPassword)
    {
        var normalized = AppUser.Normalize(email);
        var existing = await db.Users
            .Include(u => u.Roles)
            .Include(u => u.ModuleAccess)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        if (existing is not null)
        {
            // Reconcile demo access so upgrades (for example a newly shipped module) reach
            // accounts created by an earlier seed without overwriting operator changes.
            var changed = false;
            var existingRole = roles.FirstOrDefault(r => r.Code == roleCode);
            if (existingRole is not null && existing.Roles.All(r => r.RoleId != existingRole.Id))
            {
                existing.Roles.Add(new UserRole { UserId = existing.Id, RoleId = existingRole.Id });
                changed = true;
            }

            foreach (var module in ExpandModules(modules))
            {
                if (existing.ModuleAccess.Any(a =>
                        a.ModuleCode.Equals(module, StringComparison.OrdinalIgnoreCase)))
                    continue;

                existing.ModuleAccess.Add(new UserModuleAccess
                {
                    UserId = existing.Id,
                    ModuleCode = module,
                    Effect = AccessEffect.Allow,
                    Reason = "Seeded access"
                });
                changed = true;
            }

            foreach (var denied in denies)
            {
                if (existing.ModuleAccess.Any(a =>
                        a.ModuleCode.Equals(denied, StringComparison.OrdinalIgnoreCase)))
                    continue;

                existing.ModuleAccess.Add(new UserModuleAccess
                {
                    UserId = existing.Id,
                    ModuleCode = denied,
                    Effect = AccessEffect.Deny,
                    Reason = "Seeded explicit deny"
                });
                changed = true;
            }

            if (changed)
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Reconciled demo access for {Email}", email);
            }

            return;
        }

        var role = roles.FirstOrDefault(r => r.Code == roleCode);
        var user = new AppUser
        {
            Email = email,
            NormalizedEmail = normalized,
            DisplayName = displayName,
            JobTitle = jobTitle,
            IsActive = true,
            IsSystemAdmin = isSystemAdmin
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        if (role is not null)
        {
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        foreach (var module in ExpandModules(modules))
        {
            user.ModuleAccess.Add(new UserModuleAccess
            {
                UserId = user.Id,
                ModuleCode = module,
                Effect = AccessEffect.Allow,
                Reason = "Seeded access"
            });
        }

        foreach (var denied in denies)
        {
            user.ModuleAccess.Add(new UserModuleAccess
            {
                UserId = user.Id,
                ModuleCode = denied,
                Effect = AccessEffect.Deny,
                Reason = "Seeded explicit deny"
            });
        }

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded user {Email} with role {Role}", email, roleCode);
    }

    private async Task SeedDemoDataAsync(CancellationToken ct)
    {
        if (!await db.Developments.AnyAsync(ct))
        {
            await SeedPropertiesAsync(ct);
        }

        if (!await db.Leads.AnyAsync(ct))
        {
            await SeedCrmAsync(ct);
        }

        if (!await db.Customers.AnyAsync(ct))
        {
            await SeedCustomersAsync(ct);
        }

        if (!await db.Quotes.AnyAsync(ct))
        {
            await SeedSalesAsync(ct);
        }

        if (!await db.GlAccounts.AnyAsync(ct))
        {
            await SeedAccountingAsync(ct);
        }

        if (!await db.Vendors.AnyAsync(ct))
        {
            await SeedProcurementAsync(ct);
        }

        if (!await db.Stores.AnyAsync(ct))
        {
            await SeedInventoryAsync(ct);
        }

        if (!await db.Investors.AnyAsync(ct))
        {
            await SeedInvestmentAsync(ct);
        }

        if (!await db.Budgets.AnyAsync(ct))
        {
            await SeedBudgetingAsync(ct);
        }

        if (!await db.Assets.AnyAsync(ct))
        {
            await SeedAssetsAsync(ct);
        }

        if (!await db.Employees.AnyAsync(ct))
        {
            await SeedHrAsync(ct);
        }

        if (!await db.Documents.AnyAsync(ct))
        {
            await SeedDocumentsAsync(ct);
        }

        if (!await db.Messages.AnyAsync(ct))
        {
            await SeedMessagingAsync(ct);
        }

        if (!await db.MarketingAudiences.AnyAsync(ct))
        {
            await SeedMarketingAsync(ct);
        }

        if (!await db.WorkspaceProjects.AnyAsync(ct))
        {
            await SeedWorkspaceAsync(ct);
        }

        if (!await db.SupportTickets.AnyAsync(ct))
        {
            await SeedHelpDeskAsync(ct);
        }

        if (!await db.ReportKpis.AnyAsync(ct))
        {
            await SeedReportsAsync(ct);
        }

        if (!await db.LookupSets.AnyAsync(ct))
        {
            await SeedSettingsAsync(ct);
        }
    }

    private async Task SeedPropertiesAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var random = new Random(2026);

        var palmGrove = Development.Create("PGE-01", "Palm Grove Estate", "Dar es Salaam", "Kinondoni",
            "A gated residential estate with 36 serviced plots, tree-lined avenues and a community clubhouse.");
        palmGrove.Latitude = -6.792354m;
        palmGrove.Longitude = 39.208328m;
        palmGrove.AddressLine = "Palm Grove Drive, Mbezi Beach";
        palmGrove.Status = DevelopmentStatus.Selling;

        var riverside = Development.Create("RBP-02", "Riverside Business Park", "Arusha", "Arusha Urban",
            "Commercial plots and light-industrial units beside the Themi river corridor.");
        riverside.Latitude = -3.386925m;
        riverside.Longitude = 36.682993m;
        riverside.AddressLine = "Njiro Road, Themi";
        riverside.Status = DevelopmentStatus.Selling;

        db.Developments.AddRange(palmGrove, riverside);

        var palmPhase = new Phase
        {
            DevelopmentId = palmGrove.Id, Code = "PH-1", Name = "Phase 1",
            StartDate = DateOnly.FromDateTime(now.UtcDateTime.AddMonths(-6)),
            EndDate = DateOnly.FromDateTime(now.UtcDateTime.AddMonths(18))
        };
        db.Phases.Add(palmPhase);

        var blocks = new[]
        {
            new Block { PhaseId = palmPhase.Id, Code = "A", Name = "Acacia Block" },
            new Block { PhaseId = palmPhase.Id, Code = "B", Name = "Baobab Block" }
        };
        db.Blocks.AddRange(blocks);

        var plots = new List<Plot>();
        for (var i = 1; i <= 24; i++)
        {
            var block = i <= 12 ? blocks[0] : blocks[1];
            var number = $"{(i <= 12 ? "A" : "B")}-{(i % 12 == 0 ? 12 : i % 12):00}";
            var type = i % 5 == 0 ? PlotType.Commercial : PlotType.Residential;
            var area = type == PlotType.Commercial ? 900 + random.Next(0, 400) : 400 + random.Next(0, 300);
            var price = type == PlotType.Commercial ? 145_000 + random.Next(0, 40_000) : 52_000 + random.Next(0, 45_000);

            var plot = Plot.Create(palmGrove.Id, number, type, area, price, "USD");
            plot.PhaseId = palmPhase.Id;
            plot.BlockId = block.Id;
            plot.Facing = i % 2 == 0 ? "North" : "East";
            plot.CentroidLatitude = palmGrove.Latitude + (decimal)(random.NextDouble() - 0.5) * 0.01m;
            plot.CentroidLongitude = palmGrove.Longitude + (decimal)(random.NextDouble() - 0.5) * 0.01m;
            plot.Notes = "Serviced plot with water and power reticulation.";
            plots.Add(plot);
        }

        for (var i = 1; i <= 12; i++)
        {
            var plot = Plot.Create(riverside.Id, $"R-{i:00}", PlotType.Commercial,
                700 + random.Next(0, 500), 165_000 + random.Next(0, 60_000), "USD");
            plot.Facing = "South";
            plot.CentroidLatitude = riverside.Latitude + (decimal)(random.NextDouble() - 0.5) * 0.01m;
            plot.CentroidLongitude = riverside.Longitude + (decimal)(random.NextDouble() - 0.5) * 0.01m;
            plots.Add(plot);
        }

        db.Plots.AddRange(plots);

        var sold = plots[4];
        sold.Reserve("Seeded sale", null);
        sold.MarkSold("Seeded sale", null);
        var reserved = plots[2];
        reserved.Reserve("Seeded reservation", null);

        var reservation = Reservation.Create(reserved, "Grace Kimaro", "grace.kimaro@example.com",
            "+255 754 100 200", 5_000m, now.AddDays(-2), 96, "Corporate buyer, awaiting board sign-off.");
        reservation.Source = "Referral";
        db.Reservations.Add(reservation);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedCrmAsync(CancellationToken ct)
    {
        var leads = new[]
        {
            Lead.Create("Neema", "Mushi", "neema.mushi@example.com", "+255 712 300 401", LeadSourceType.Website,
                "3-bedroom plot in Palm Grove", 45_000m, 70_000m),
            Lead.Create("Joseph", "Mbeki", "joseph.mbeki@example.com", "+255 754 220 118", LeadSourceType.Referral,
                "Commercial plot for a logistics yard", 120_000m, 180_000m),
            Lead.Create("Aisha", "Salim", "aisha.salim@example.com", "+255 786 554 900", LeadSourceType.Campaign,
                "Family home, phased payment plan", 40_000m, 60_000m),
            Lead.Create("Peter", "Nyaga", "peter.nyaga@example.com", "+254 722 445 667", LeadSourceType.Broker,
                "Two adjacent plots for resale", 90_000m, 140_000m),
            Lead.Create("Fatuma", "Ali", "fatuma.ali@example.com", "+255 715 998 220", LeadSourceType.WalkIn,
                "First-time buyer, needs financing", 30_000m, 50_000m),
            Lead.Create("Michael", "Brown", "michael.brown@example.com", "+44 7700 900123", LeadSourceType.Social,
                "Diaspora investor, quarterly site visits", 150_000m, 300_000m),
            Lead.Create("Rehema", "Joseph", "rehema.joseph@example.com", "+255 767 332 210", LeadSourceType.Phone,
                "Plot near the school", 50_000m, 65_000m),
            Lead.Create("Baraka", "Mtei", "baraka.mtei@example.com", "+255 713 887 001", LeadSourceType.Website,
                "Mixed-use development interest", 200_000m, 400_000m)
        };

        leads[0].ChangeStatus(LeadStatus.Qualified, null);
        leads[1].ChangeStatus(LeadStatus.Contacted, null);
        leads[2].ChangeStatus(LeadStatus.VisitScheduled, null);
        leads[3].ChangeStatus(LeadStatus.Negotiation, null);
        leads[4].ChangeStatus(LeadStatus.Contacted, null);
        leads[5].ChangeStatus(LeadStatus.Qualified, null);
        leads[6].ChangeStatus(LeadStatus.Lost, "Budget below the smallest available plot.");
        leads[7].ChangeStatus(LeadStatus.Won, null);

        foreach (var lead in leads) lead.Score = lead.Status switch
        {
            LeadStatus.Won => 95,
            LeadStatus.Negotiation => 80,
            LeadStatus.VisitScheduled => 65,
            LeadStatus.Qualified => 55,
            LeadStatus.Contacted => 35,
            _ => 20
        };

        db.Leads.AddRange(leads);

        db.LeadActivities.AddRange(
            new LeadActivity { LeadId = leads[0].Id, Type = ActivityType.Call, Subject = "Intro call", Notes = "Discussed plot sizes and financing.", DueAt = clock.UtcNow.AddDays(-1) },
            new LeadActivity { LeadId = leads[0].Id, Type = ActivityType.SiteVisit, Subject = "Site visit booked", DueAt = clock.UtcNow.AddDays(3) },
            new LeadActivity { LeadId = leads[2].Id, Type = ActivityType.Email, Subject = "Sent payment plan", DueAt = clock.UtcNow.AddDays(-2), CompletedAt = clock.UtcNow.AddDays(-2) },
            new LeadActivity { LeadId = leads[3].Id, Type = ActivityType.Meeting, Subject = "Negotiation meeting", DueAt = clock.UtcNow.AddDays(1) });

        db.Opportunities.AddRange(
            new Opportunity { LeadId = leads[1].Id, Name = "Riverside logistics yard", Stage = "Proposal", Amount = 160_000m, Currency = "USD", Probability = 60, ExpectedCloseDate = DateOnly.FromDateTime(clock.UtcNow.AddDays(45).UtcDateTime) },
            new Opportunity { LeadId = leads[5].Id, Name = "Diaspora portfolio purchase", Stage = "Qualification", Amount = 260_000m, Currency = "USD", Probability = 35, ExpectedCloseDate = DateOnly.FromDateTime(clock.UtcNow.AddDays(90).UtcDateTime) },
            new Opportunity { LeadId = leads[7].Id, Name = "Mixed-use land parcel", Stage = "Won", Amount = 380_000m, Currency = "USD", Probability = 100, ExpectedCloseDate = DateOnly.FromDateTime(clock.UtcNow.AddDays(-10).UtcDateTime) });

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedCustomersAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;

        var grace = Customer.Create("CUS-000001", CustomerType.Individual, "Grace", "Kimaro",
            null, null, "grace.kimaro@example.com", "+255 754 100 200", "Tanzania", "USD", null, "Referral");
        grace.UpdateAddress("12 Msasani Peninsula", "Plot 4", "Dar es Salaam", "Dar es Salaam", "Tanzania", "14111");
        grace.UpdateProfileDetails(new DateOnly(1987, 4, 12), "Female", "Tanzanian", "Finance Manager", "Serengeti Bank");
        grace.UpdateCompliance("NationalId", "19870412-00123", new DateOnly(2031, 4, 12), null, "22110033445", RiskRating.Low);
        grace.UpdatePreferences(true, "Email", "English", "Africa/Dar_es_Salaam", 25_000m, "USD");
        grace.ChangeStatus(CustomerStatus.Active, "KYC verified and reservation confirmed.");
        grace.SetHealth(86, RiskRating.Low);
        grace.Notes = "Corporate buyer; board sign-off pending for the Palm Grove reservation.";
        var graceId = grace.AddKycDocument(KycDocumentType.NationalId, "NIDA-19870412-00123",
            "grace-national-id.pdf", new DateOnly(2021, 4, 12), new DateOnly(2031, 4, 12),
            "Verified against the national identity registry.");
        grace.VerifyKycDocument(graceId.Id, null, now);

        var baraka = Customer.Create("CUS-000002", CustomerType.Individual, "Baraka", "Mtei",
            null, null, "baraka.mtei@example.com", "+255 713 887 001", "Tanzania", "USD", null, "Website");
        baraka.UpdateAddress("Njiro Road", null, "Arusha", "Arusha Urban", "Tanzania", "23103");
        baraka.UpdateProfileDetails(new DateOnly(1979, 9, 3), "Male", "Tanzanian", "Managing Director", "Mtei Holdings");
        baraka.UpdateCompliance("Passport", "TZ8842190", new DateOnly(2029, 9, 3), null, "22119988776", RiskRating.Medium);
        baraka.UpdatePreferences(true, "Phone", "English", "Africa/Dar_es_Salaam", 80_000m, "USD");
        baraka.ChangeStatus(CustomerStatus.Active, "Converted from a won CRM lead.");
        baraka.SetHealth(74, RiskRating.Medium);
        baraka.Notes = "Mixed-use land parcel; legal review of the title is in progress.";
        var barakaPassport = baraka.AddKycDocument(KycDocumentType.Passport, "TZ8842190",
            "baraka-passport.pdf", new DateOnly(2019, 9, 3), new DateOnly(2029, 9, 3), null);
        baraka.VerifyKycDocument(barakaPassport.Id, null, now);

        var neema = Customer.Create("CUS-000003", CustomerType.Individual, "Neema", "Mushi",
            null, null, "neema.mushi@example.com", "+255 712 300 401", "Tanzania", "USD", null, "Website");
        neema.UpdateAddress("Mbezi Beach", null, "Dar es Salaam", "Kinondoni", "Tanzania", "14122");
        neema.UpdateProfileDetails(new DateOnly(1991, 2, 18), "Female", "Tanzanian", "Architect", "Mushi Studio");
        neema.UpdatePreferences(true, "WhatsApp", "English", "Africa/Dar_es_Salaam", 15_000m, "USD");
        neema.ChangeStatus(CustomerStatus.Onboarding, "Qualified lead, awaiting KYC.");
        neema.SetHealth(68, RiskRating.Medium);
        neema.Notes = "Looking for a 3-bedroom plot in Palm Grove on a phased payment plan.";
        neema.AddKycDocument(KycDocumentType.NationalId, "NIDA-19910218-00456",
            "neema-national-id.pdf", new DateOnly(2022, 2, 18), new DateOnly(2032, 2, 18), "Awaiting verification.");

        var kilimanjaro = Customer.Create("CUS-000004", CustomerType.Company, null, null,
            "Kilimanjaro Logistics Ltd", "TZ-2019-88421", "ops@kilimanjaro-logistics.co.tz",
            "+255 22 550 7788", "Tanzania", "USD", null, "Broker");
        kilimanjaro.UpdateAddress("Nyerere Road", "Warehouse 7", "Dar es Salaam", "Ilala", "Tanzania", "12106");
        kilimanjaro.UpdateCompliance("RegistrationNumber", "TZ-2019-88421", null, "100-884-219", null, RiskRating.Medium);
        kilimanjaro.UpdatePreferences(false, "Email", "English", "Africa/Dar_es_Salaam", 250_000m, "USD");
        kilimanjaro.ChangeStatus(CustomerStatus.Onboarding, "Corporate account under review.");
        kilimanjaro.SetHealth(61, RiskRating.Medium);
        kilimanjaro.Notes = "Interested in a commercial plot for a logistics yard at Riverside Business Park.";
        kilimanjaro.AddKycDocument(KycDocumentType.CacCertificate, "BRELA-88421",
            "kilimanjaro-certificate.pdf", new DateOnly(2019, 6, 1), null, "Company registration certificate.");

        var michael = Customer.Create("CUS-000005", CustomerType.Individual, "Michael", "Brown",
            null, null, "michael.brown@example.com", "+44 7700 900123", "United Kingdom", "USD", null, "Social");
        michael.UpdateAddress("18 King William Street", null, "London", "Greater London", "United Kingdom", "EC4N 7BP");
        michael.UpdateProfileDetails(new DateOnly(1972, 11, 30), "Male", "British", "Investor", "Brown Capital");
        michael.UpdateCompliance("Passport", "GB552210987", new DateOnly(2030, 11, 30), null, null, RiskRating.Low);
        michael.UpdatePreferences(true, "Email", "English", "Europe/London", 300_000m, "USD");
        michael.ChangeStatus(CustomerStatus.Active, "Diaspora investor with a verified passport.");
        michael.SetHealth(90, RiskRating.Low);
        michael.Notes = "Quarterly site visits; prefers WhatsApp updates while abroad.";
        var michaelPassport = michael.AddKycDocument(KycDocumentType.Passport, "GB552210987",
            "michael-passport.pdf", new DateOnly(2020, 11, 30), new DateOnly(2030, 11, 30), null);
        michael.VerifyKycDocument(michaelPassport.Id, null, now);

        var fatuma = Customer.Create("CUS-000006", CustomerType.Individual, "Fatuma", "Ali",
            null, null, "fatuma.ali@example.com", "+255 715 998 220", "Tanzania", "USD", null, "WalkIn");
        fatuma.UpdateAddress("Tabata Relini", null, "Dar es Salaam", "Ilala", "Tanzania", "12108");
        fatuma.UpdateProfileDetails(new DateOnly(1995, 7, 21), "Female", "Tanzanian", "Teacher", "Tabata Secondary School");
        fatuma.UpdatePreferences(true, "Sms", "Swahili", "Africa/Dar_es_Salaam", 5_000m, "USD");
        fatuma.ChangeStatus(CustomerStatus.Onboarding, "First-time buyer exploring financing options.");
        fatuma.SetHealth(42, RiskRating.High);
        fatuma.Notes = "Budget constrained; needs a mortgage pre-approval before reserving.";

        db.Customers.AddRange(grace, baraka, neema, kilimanjaro, michael, fatuma);
        await db.SaveChangesAsync(ct);

        db.CustomerInteractions.AddRange(
            CustomerInteraction.Log(grace.Id, InteractionChannel.Call, InteractionDirection.Outbound,
                "Reservation follow-up", "Confirmed deposit receipt and board sign-off timeline.",
                "Board decision expected next week.", 18, now.AddDays(-1), null, now.AddDays(4)),
            CustomerInteraction.Log(grace.Id, InteractionChannel.Email, InteractionDirection.Outbound,
                "Statement and payment plan", "Sent the reservation statement and the phased payment schedule.",
                "Awaiting acknowledgement.", null, now.AddDays(-4), null, null),
            CustomerInteraction.Log(baraka.Id, InteractionChannel.Meeting, InteractionDirection.Inbound,
                "Title review meeting", "Legal team walked through the title transfer process.",
                "Title review underway.", 45, now.AddDays(-6), null, null),
            CustomerInteraction.Log(neema.Id, InteractionChannel.WhatsApp, InteractionDirection.Inbound,
                "Plot availability question", "Answered questions about A-block plot sizes and pricing.",
                "Site visit to be scheduled.", null, now.AddDays(-2), null, now.AddDays(2)),
            CustomerInteraction.Log(kilimanjaro.Id, InteractionChannel.Email, InteractionDirection.Outbound,
                "Corporate KYC checklist", "Requested the board resolution and directors' identification.",
                "Documents pending.", null, now.AddDays(-3), null, now.AddDays(3)),
            CustomerInteraction.Log(fatuma.Id, InteractionChannel.Call, InteractionDirection.Outbound,
                "Financing options", "Explained mortgage pre-approval requirements.",
                "Customer to revert with bank feedback.", 12, now.AddDays(-5), null, now.AddDays(7)));

        var reservation = await db.Reservations.FirstOrDefaultAsync(r => r.CustomerEmail == grace.Email, ct);
        if (reservation is not null) reservation.CustomerId = grace.Id;

        var wonLead = await db.Leads.FirstOrDefaultAsync(l => l.Email == baraka.Email, ct);
        wonLead?.Convert(baraka.Id, now);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSalesAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var year = now.Year;

        var developments = await db.Developments.ToListAsync(ct);
        var palmGrove = developments.FirstOrDefault(d => d.Code == "PGE-01");
        var riverside = developments.FirstOrDefault(d => d.Code == "RBP-02");
        if (palmGrove is null || riverside is null) return;

        var customers = await db.Customers.ToListAsync(ct);
        var grace = customers.FirstOrDefault(c => c.Number == "CUS-000001");
        var baraka = customers.FirstOrDefault(c => c.Number == "CUS-000002");
        var neema = customers.FirstOrDefault(c => c.Number == "CUS-000003");
        var kilimanjaro = customers.FirstOrDefault(c => c.Number == "CUS-000004");
        var michael = customers.FirstOrDefault(c => c.Number == "CUS-000005");
        var fatuma = customers.FirstOrDefault(c => c.Number == "CUS-000006");
        if (grace is null || baraka is null || michael is null) return;

        var salesRep = await db.Users.FirstOrDefaultAsync(u => u.Email == "sales@rems.local", ct);
        var salesRepId = salesRep?.Id;

        var plots = await db.Plots.ToListAsync(ct);
        var availablePalm = plots
            .Where(p => p.DevelopmentId == palmGrove.Id && p.Status == PlotStatus.Available)
            .OrderBy(p => p.PlotNumber)
            .ToList();
        var availableRiver = plots
            .Where(p => p.DevelopmentId == riverside.Id && p.Status == PlotStatus.Available)
            .OrderBy(p => p.PlotNumber)
            .ToList();
        if (availablePalm.Count < 4 || availableRiver.Count < 2) return;

        var reservation = await db.Reservations
            .FirstOrDefaultAsync(r => r.CustomerEmail == grace.Email, ct);
        var gracePlot = reservation is not null
            ? plots.FirstOrDefault(p => p.Id == reservation.PlotId)
            : null;
        gracePlot ??= availablePalm[0];

        var michaelPlot = availablePalm.First(p => p.Id != gracePlot.Id);
        var barakaPlot = availableRiver[0];

        // ----- Grace: an active contract with two settled instalments -------------
        var graceContractDate = today.AddMonths(-5);
        var graceDeposit = decimal.Round(gracePlot.Price * 0.2m, 2, MidpointRounding.AwayFromZero);
        var graceContract = Contract.Create(
            $"CTR-{year}-0001", grace.Id, palmGrove.Id, gracePlot.Id, null,
            reservation?.Id, ContractType.PlotSale, gracePlot.Currency, gracePlot.Price,
            0m, 0m, graceDeposit, salesRepId,
            "Standard 12-month instalment plan with a 5-day grace period.",
            "Board approval on file.", now);
        graceContract.ContractDate = graceContractDate;
        graceContract.ReplaceLines(
        [
            ContractLine.Create($"Plot {gracePlot.PlotNumber} — {palmGrove.Name}",
                QuoteLineType.Plot, gracePlot.Id, 1, gracePlot.Price, 0m, 0m)
        ]);
        var gracePlan = PaymentPlan.Create(
            graceContract.Id, graceContract.ContractValue, graceDeposit, 12,
            PaymentPlanFrequency.Monthly, graceContractDate.AddMonths(1), graceContractDate, null, 5);
        graceContract.PaymentPlans.Add(gracePlan);
        graceContract.RecordDeposit(graceDeposit);
        graceContract.Submit(now.AddMonths(-5));
        graceContract.Activate(now.AddMonths(-5));
        graceContract.EffectiveDate = graceContractDate;
        graceContract.ActivatedAt = now.AddMonths(-5);
        graceContract.SignedAt = now.AddMonths(-5);
        graceContract.SignedByCustomer = true;

        var graceInstalments = gracePlan.Instalments.OrderBy(i => i.Number).ToArray();
        graceInstalments[0].RecordPayment(graceInstalments[0].AmountDue,
            now.AddMonths(-4), $"MPESA-{year}-4101", "Mobile money", salesRepId);
        graceInstalments[1].RecordPayment(graceInstalments[1].AmountDue,
            now.AddMonths(-3), $"MPESA-{year}-4102", "Mobile money", salesRepId);

        if (gracePlot.Status == PlotStatus.Available)
        {
            gracePlot.Reserve($"Contract {graceContract.Number}", salesRepId);
        }
        gracePlot.MarkSold($"Contract {graceContract.Number} activated", salesRepId);
        db.Contracts.Add(graceContract);

        // ----- Michael: diaspora buyer, one instalment settled --------------------
        var michaelContractDate = today.AddMonths(-2);
        var michaelDeposit = decimal.Round(michaelPlot.Price * 0.25m, 2, MidpointRounding.AwayFromZero);
        var michaelContract = Contract.Create(
            $"CTR-{year}-0002", michael.Id, palmGrove.Id, michaelPlot.Id, null, null,
            ContractType.PlotSale, michaelPlot.Currency, michaelPlot.Price, 0m, 0m, michaelDeposit,
            salesRepId, "Diaspora buyer; quarterly remittances.", "Priority allocation for a corner plot.", now);
        michaelContract.ContractDate = michaelContractDate;
        michaelContract.ReplaceLines(
        [
            ContractLine.Create($"Plot {michaelPlot.PlotNumber} — {palmGrove.Name}",
                QuoteLineType.Plot, michaelPlot.Id, 1, michaelPlot.Price, 0m, 0m)
        ]);
        var michaelPlan = PaymentPlan.Create(
            michaelContract.Id, michaelContract.ContractValue, michaelDeposit, 18,
            PaymentPlanFrequency.Monthly, michaelContractDate.AddMonths(1), michaelContractDate, null, 3);
        michaelContract.PaymentPlans.Add(michaelPlan);
        michaelContract.RecordDeposit(michaelDeposit);
        michaelContract.Submit(now.AddMonths(-2));
        michaelContract.Activate(now.AddMonths(-2));
        michaelContract.EffectiveDate = michaelContractDate;
        michaelContract.ActivatedAt = now.AddMonths(-2);
        michaelContract.SignedAt = now.AddMonths(-2);
        michaelContract.SignedByCustomer = true;

        var michaelInstalments = michaelPlan.Instalments.OrderBy(i => i.Number).ToArray();
        michaelInstalments[0].RecordPayment(michaelInstalments[0].AmountDue,
            now.AddMonths(-1), $"SWIFT-{year}-8802", "Bank transfer", salesRepId);

        michaelPlot.Reserve($"Contract {michaelContract.Number}", salesRepId);
        michaelPlot.MarkSold($"Contract {michaelContract.Number} activated", salesRepId);
        db.Contracts.Add(michaelContract);

        // ----- Baraka: mixed-use buyer, freshly activated --------------------------
        var barakaDeposit = decimal.Round(barakaPlot.Price * 0.2m, 2, MidpointRounding.AwayFromZero);
        var barakaContract = Contract.Create(
            $"CTR-{year}-0003", baraka.Id, riverside.Id, barakaPlot.Id, null, null,
            ContractType.PlotSale, barakaPlot.Currency, barakaPlot.Price, 0m, 0m, barakaDeposit,
            salesRepId, "Commercial plot for a logistics yard.", "Title transfer coordinated with legal.", now);
        barakaContract.ReplaceLines(
        [
            ContractLine.Create($"Plot {barakaPlot.PlotNumber} — {riverside.Name}",
                QuoteLineType.Plot, barakaPlot.Id, 1, barakaPlot.Price, 0m, 0m)
        ]);
        var barakaPlan = PaymentPlan.Create(
            barakaContract.Id, barakaContract.ContractValue, barakaDeposit, 24,
            PaymentPlanFrequency.Monthly, today.AddMonths(1), barakaContract.ContractDate, 2m, 5);
        barakaContract.PaymentPlans.Add(barakaPlan);
        barakaContract.RecordDeposit(barakaDeposit);
        barakaContract.Submit(now);
        barakaContract.Activate(now);
        barakaContract.SignedAt = now;
        barakaContract.SignedByCustomer = true;

        barakaPlot.Reserve($"Contract {barakaContract.Number}", salesRepId);
        barakaPlot.MarkSold($"Contract {barakaContract.Number} activated", salesRepId);
        db.Contracts.Add(barakaContract);

        // ----- Open quotes ---------------------------------------------------------
        var quote1Plot = availablePalm.First(p => p.Id != gracePlot.Id && p.Id != michaelPlot.Id);
        var quote1 = Quote.Create(
            $"QUO-{year}-0001", neema?.Id, null, palmGrove.Id, quote1Plot.Id, quote1Plot.Currency,
            21, salesRepId, "Prices valid for 21 days.", "Phased payment requested.", now);
        quote1.ReplaceLines(
        [
            QuoteLine.Create($"Plot {quote1Plot.PlotNumber} — {palmGrove.Name}",
                QuoteLineType.Plot, quote1Plot.Id, 1, quote1Plot.Price, 3m, 0m),
            QuoteLine.Create("Legal and title transfer fees", QuoteLineType.Fee, null, 1, 1_500m, 0m, 0m)
        ]);
        quote1.Send(now.AddDays(-3));
        db.Quotes.Add(quote1);

        var quote2 = Quote.Create(
            $"QUO-{year}-0002", kilimanjaro?.Id, null, riverside.Id, availableRiver[1].Id,
            availableRiver[1].Currency, 30, salesRepId, "Commercial terms subject to board approval.",
            "Logistics yard with room for expansion.", now);
        quote2.ReplaceLines(
        [
            QuoteLine.Create($"Plot {availableRiver[1].PlotNumber} — {riverside.Name}",
                QuoteLineType.Plot, availableRiver[1].Id, 1, availableRiver[1].Price, 0m, 0m)
        ]);
        db.Quotes.Add(quote2);

        var quote3Plot = availablePalm.First(p =>
            p.Id != gracePlot.Id && p.Id != michaelPlot.Id && p.Id != quote1Plot.Id);
        var quote3 = Quote.Create(
            $"QUO-{year}-0003", fatuma?.Id, null, palmGrove.Id, quote3Plot.Id, quote3Plot.Currency,
            14, salesRepId, null, "First-time buyer exploring mortgage pre-approval.", now);
        quote3.ReplaceLines(
        [
            QuoteLine.Create($"Plot {quote3Plot.PlotNumber} — {palmGrove.Name}",
                QuoteLineType.Plot, quote3Plot.Id, 1, quote3Plot.Price, 5m, 0m)
        ]);
        db.Quotes.Add(quote3);

        // ----- Targets -------------------------------------------------------------
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var period = monthStart.ToString("MMM yyyy");

        db.SalesTargets.AddRange(
            SalesTarget.Create(period, monthStart, monthEnd, SalesTargetScope.Team,
                "Sales team", null, 1_500_000m, 8, "USD", "Monthly revenue target."),
            SalesTarget.Create(period, monthStart, monthEnd, SalesTargetScope.Development,
                palmGrove.Name, palmGrove.Id, 800_000m, 4, "USD", "Palm Grove allocation target."));

        if (salesRep is not null)
        {
            db.SalesTargets.Add(SalesTarget.Create(period, monthStart, monthEnd, SalesTargetScope.Rep,
                salesRep.DisplayName, salesRep.Id, 400_000m, 2, "USD", "Individual quota."));
        }

        // ----- Discount approval in flight ----------------------------------------
        db.DiscountRequests.Add(DiscountRequest.Create(
            null, barakaContract.Id, DiscountRequestType.Percent, 5m,
            "Repeat corporate buyer requesting a settlement discount.",
            salesRepId, now.AddDays(-1)));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedAccountingAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var year = now.Year;

        var admin = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@rems.local", ct);
        var postedBy = admin?.Id;

        // ----- chart of accounts --------------------------------------------------
        var accounts = new List<GlAccount>
        {
            GlAccount.Create("1000", "Cash on hand", AccountType.Asset,
                "Petty cash and counter collections.", null, true),
            GlAccount.Create("1010", "Bank — operating account", AccountType.Asset,
                "Primary collections and payments account.", null, true),
            GlAccount.Create("1100", "Accounts receivable", AccountType.Asset,
                "Customer balances from issued sales invoices.", null, true),
            GlAccount.Create("1200", "Prepayments", AccountType.Asset,
                "Insurance, rent and other prepaid items.", null, true),
            GlAccount.Create("1300", "Land held for sale", AccountType.Asset,
                "Inventory of plots and units available for sale.", null, true),
            GlAccount.Create("1500", "Property and equipment", AccountType.Asset,
                "Office equipment, vehicles and fixtures.", null, false),
            GlAccount.Create("2100", "VAT payable", AccountType.Liability,
                "Output VAT collected on behalf of the revenue authority.", null, true),
            GlAccount.Create("2200", "Accounts payable", AccountType.Liability,
                "Supplier and contractor balances.", null, true),
            GlAccount.Create("2300", "Customer deposits", AccountType.Liability,
                "Deposits received before contract activation.", null, true),
            GlAccount.Create("3000", "Share capital", AccountType.Equity,
                "Paid-in capital from shareholders.", null, true),
            GlAccount.Create("3100", "Retained earnings", AccountType.Equity,
                "Accumulated profits carried forward.", null, true),
            GlAccount.Create("4000", "Sales revenue", AccountType.Revenue,
                "Revenue from plot and unit sales.", null, true),
            GlAccount.Create("4100", "Other income", AccountType.Revenue,
                "Fees, penalties and miscellaneous income.", null, true),
            GlAccount.Create("5000", "Cost of sales", AccountType.Expense,
                "Land, construction and direct cost of units sold.", null, true),
            GlAccount.Create("5100", "Operating expenses", AccountType.Expense,
                "Administration, utilities and office running costs.", null, true),
            GlAccount.Create("5200", "Marketing expenses", AccountType.Expense,
                "Campaigns, listings, events and commissions.", null, true),
            GlAccount.Create("5300", "Salaries and wages", AccountType.Expense,
                "Payroll and statutory contributions.", null, true)
        };

        db.GlAccounts.AddRange(accounts);

        var byCode = accounts.ToDictionary(a => a.Code);
        GlAccount Account(string code) => byCode[code];

        var journalSequence = 0;
        string NextJournalNumber() => $"JE-{year}-{++journalSequence:0000}";

        JournalEntry Journal(
            DateOnly date,
            string description,
            string? reference,
            string currency,
            string source,
            Guid? sourceId,
            (GlAccount Account, string? Description, decimal Debit, decimal Credit)[] lines,
            bool post = true)
        {
            var journal = JournalEntry.Create(
                NextJournalNumber(), date, description, reference, currency, source, sourceId, now);

            journal.ReplaceLines(lines.Select(line => JournalLine.Create(
                line.Account.Id,
                line.Account.Code,
                line.Account.Name,
                line.Description,
                line.Debit,
                line.Credit)));

            if (post) journal.Post(now, postedBy);

            db.JournalEntries.Add(journal);
            return journal;
        }

        var yearStart = new DateOnly(today.Year, 1, 1);

        // ----- opening capital and operating entries -------------------------------
        Journal(yearStart, "Opening capital introduced", "OPN-001", "USD", "Manual", null,
        [
            (Account("1010"), "Opening bank balance", 500_000m, 0m),
            (Account("3000"), "Share capital subscribed", 0m, 500_000m)
        ]);

        Journal(today.AddMonths(-2), "Office running costs — month 1", "EXP-101", "USD", "Manual", null,
        [
            (Account("5100"), "Utilities, rent and office supplies", 42_500m, 0m),
            (Account("1010"), "Paid from operating account", 0m, 42_500m)
        ]);

        Journal(today.AddMonths(-1), "Payroll — month 2", "PAY-102", "USD", "Manual", null,
        [
            (Account("5300"), "Salaries and statutory contributions", 118_000m, 0m),
            (Account("1010"), "Paid from operating account", 0m, 118_000m)
        ]);

        Journal(today.AddMonths(-1), "Marketing campaign — Riverside Phase 2", "MKT-103", "USD", "Manual", null,
        [
            (Account("5200"), "Digital campaign and site signage", 64_000m, 0m),
            (Account("1010"), "Paid from operating account", 0m, 64_000m)
        ]);

        // ----- customer invoices across aging buckets ------------------------------
        var customers = await db.Customers.ToListAsync(ct);
        Customer? CustomerByNumber(string number) => customers.FirstOrDefault(c => c.Number == number);

        var grace = CustomerByNumber("CUS-000001");
        var baraka = CustomerByNumber("CUS-000002");
        var neema = CustomerByNumber("CUS-000003");
        var kilimanjaro = CustomerByNumber("CUS-000004");
        var michael = CustomerByNumber("CUS-000005");
        var fatuma = CustomerByNumber("CUS-000006");

        var invoiceSequence = 0;
        var receiptSequence = 0;

        SalesInvoice Invoice(
            Customer? customer,
            DateOnly date,
            int dueDays,
            string description,
            decimal unitPrice,
            bool issue = true)
        {
            invoiceSequence++;
            var invoice = SalesInvoice.Create(
                $"INV-{year}-{invoiceSequence:0000}",
                customer?.Id ?? Guid.Empty,
                date,
                dueDays,
                "USD",
                $"Seeded demo receivable for {description}.",
                now);

            var tax = decimal.Round(unitPrice * 0.18m, 2, MidpointRounding.AwayFromZero);
            invoice.ReplaceLines([InvoiceLine.Create(description, 1m, unitPrice, tax)]);
            db.SalesInvoices.Add(invoice);

            if (issue)
            {
                invoice.Issue(now);
                var journal = Journal(date, $"Sales invoice {invoice.Number}", invoice.Number,
                    invoice.Currency, "SalesInvoice", invoice.Id,
                [
                    (Account("1100"), $"Receivable from {customer?.DisplayName ?? "customer"}", invoice.Total, 0m),
                    (Account("4000"), $"Revenue on invoice {invoice.Number}", 0m, invoice.SubTotal),
                    (Account("2100"), $"Output VAT on invoice {invoice.Number}", 0m, invoice.TaxTotal)
                ]);
                invoice.JournalEntryId = journal.Id;
            }

            return invoice;
        }

        void ReceiptFor(SalesInvoice invoice, DateOnly date, decimal amount, PaymentMethod method, string reference)
        {
            receiptSequence++;
            invoice.RecordPayment(amount);

            var cash = method == PaymentMethod.Cash ? Account("1000") : Account("1010");
            var journal = Journal(date, $"Receipt against invoice {invoice.Number}", invoice.Number,
                invoice.Currency, "Receipt", invoice.Id,
            [
                (cash, $"Collected from {invoice.Number}", amount, 0m),
                (Account("1100"), $"Settled receivable {invoice.Number}", 0m, amount)
            ]);

            var receipt = Receipt.Create(
                $"RCT-{year}-{receiptSequence:0000}",
                invoice.Id,
                invoice.CustomerId,
                date,
                amount,
                method,
                reference,
                null);
            receipt.JournalEntryId = journal.Id;
            db.Receipts.Add(receipt);
        }

        // 75 days old, 45 days overdue, unpaid.
        Invoice(grace, today.AddDays(-75), 30, "Plot PGE-014 — Palm Grove Estate", 120_000m);

        // 45 days old, 15 days overdue, partially settled.
        var barakaInvoice = Invoice(baraka, today.AddDays(-45), 30,
            "Plot RBP-007 — Riverside Business Park", 65_000m);
        ReceiptFor(barakaInvoice, today.AddDays(-20), 25_000m, PaymentMethod.BankTransfer,
            $"SWIFT-{year}-7001");

        // 20 days old, still current, unpaid.
        Invoice(neema, today.AddDays(-20), 30, "Plot PGE-021 — Palm Grove Estate", 80_000m);

        // 10 days old, settled in full.
        var kilimanjaroInvoice = Invoice(kilimanjaro, today.AddDays(-10), 30,
            "Plot RBP-012 — Riverside Business Park", 150_000m);
        ReceiptFor(kilimanjaroInvoice, today.AddDays(-1), kilimanjaroInvoice.Total,
            PaymentMethod.BankTransfer, $"RTGS-{year}-7002");

        // 90 days old, 60+ days overdue, partially settled.
        var michaelInvoice = Invoice(michael, today.AddDays(-90), 30,
            "Plot PGE-025 — Palm Grove Estate", 200_000m);
        ReceiptFor(michaelInvoice, today.AddDays(-60), 50_000m, PaymentMethod.BankTransfer,
            $"SWIFT-{year}-7003");

        // 3 days old, current.
        Invoice(fatuma, today.AddDays(-3), 14, "Plot PGE-031 — Palm Grove Estate", 35_000m);

        // Draft invoice not yet sent.
        Invoice(michael, today, 30, "Plot PGE-033 — Palm Grove Estate", 45_000m, issue: false);

        // ----- one draft accrual awaiting review ----------------------------------
        Journal(today, "Accrual — outstanding marketing invoices", "ACR-104", "USD", "Manual", null,
        [
            (Account("5200"), "Marketing accrual for the current month", 15_000m, 0m),
            (Account("2200"), "Accrued supplier balance", 0m, 15_000m)
        ], post: false);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedProcurementAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var year = now.Year;

        var admin = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@rems.local", ct);
        var issuedBy = admin?.Id;

        // ----- vendor master ------------------------------------------------------
        var vendors = new List<Vendor>
        {
            Vendor.Create("VEN-0001", "Coastline Civil Works", VendorCategory.Contractor,
                "accounts@coastline.co.tz", "+255 22 555 0101", "Amina Hassan",
                "TIN-100-201-301", "Plot 12, Nyerere Road, Dar es Salaam",
                "Civil works, boundary walls and site preparation."),
            Vendor.Create("VEN-0002", "Tanga Cement & Aggregates", VendorCategory.Materials,
                "sales@tangacement.co.tz", "+255 27 555 0142", "Joseph Mwita",
                "TIN-100-311-402", "Industrial Area, Tanga",
                "Cement, sand, aggregates and structural materials."),
            Vendor.Create("VEN-0003", "Mwanza Legal Partners", VendorCategory.Professional,
                "clients@mwnzalaw.co.tz", "+255 28 555 0188", "Grace Mushi",
                "TIN-100-422-503", "Kenyatta Road, Mwanza",
                "Conveyancing, due diligence and land advisory."),
            Vendor.Create("VEN-0004", "Eastway Logistics", VendorCategory.Logistics,
                "dispatch@eastway.co.tz", "+255 22 555 0166", "Rashid Atu",
                "TIN-100-533-604", "Port Access Road, Dar es Salaam",
                "Haulage, equipment transport and site deliveries."),
            Vendor.Create("VEN-0005", "PowerGrid Utilities", VendorCategory.Utilities,
                "service@powergrid.co.tz", "+255 22 555 0177", "Neema Kileo",
                "TIN-100-644-705", "Ubungo Industrial Park, Dar es Salaam",
                "Power and water connections for new developments."),
            Vendor.Create("VEN-0006", "GreenScape Landscaping", VendorCategory.Other,
                "hello@greenscape.co.tz", "+255 22 555 0199", "Peter Lwanga",
                "TIN-100-755-806", "Mbezi Beach, Dar es Salaam",
                "Landscaping and external works. Currently inactive.")
        };

        db.Vendors.AddRange(vendors);

        var byNumber = vendors.ToDictionary(v => v.Number);
        Vendor V(string number) => byNumber[number];

        V("VEN-0005").Status = VendorStatus.OnHold;
        V("VEN-0006").Status = VendorStatus.Inactive;

        // ----- purchase order + receipt helpers -----------------------------------
        (string Description, SpendCategory Category, decimal Quantity, decimal UnitPrice, decimal TaxAmount) Line(
            string description, SpendCategory category, decimal quantity, decimal unitPrice)
        {
            var tax = decimal.Round(quantity * unitPrice * 0.18m, 2, MidpointRounding.AwayFromZero);
            return (description, category, quantity, unitPrice, tax);
        }

        var orderSequence = 0;
        PurchaseOrder Order(
            string vendorNumber,
            DateOnly date,
            DateOnly expected,
            params (string Description, SpendCategory Category, decimal Quantity, decimal UnitPrice, decimal TaxAmount)[] lines)
        {
            orderSequence++;
            var order = PurchaseOrder.Create(
                $"PO-{year}-{orderSequence:0000}",
                V(vendorNumber).Id,
                date,
                expected,
                "USD",
                null,
                now);

            order.ReplaceLines(lines.Select(l => PurchaseOrderLine.Create(
                l.Description, l.Category, l.Quantity, l.UnitPrice, l.TaxAmount)));

            db.PurchaseOrders.Add(order);
            return order;
        }

        var receiptSequence = 0;
        void Receive(
            PurchaseOrder order,
            DateOnly date,
            string receivedBy,
            params (Guid LineId, decimal Quantity)[] lines)
        {
            receiptSequence++;

            foreach (var (lineId, quantity) in lines)
            {
                order.Lines.First(l => l.Id == lineId).Receive(quantity);
            }

            var receipt = GoodsReceipt.Create(
                $"GRN-{year}-{receiptSequence:0000}",
                order.Id,
                order.VendorId,
                date,
                receivedBy,
                null);

            receipt.ReplaceLines(lines.Select(l => GoodsReceiptLine.Create(
                l.LineId,
                order.Lines.First(x => x.Id == l.LineId).Description,
                l.Quantity)));

            db.GoodsReceipts.Add(receipt);
        }

        // ----- purchase orders ----------------------------------------------------
        // 1: fully received materials order.
        var po1 = Order("VEN-0002", today.AddDays(-60), today.AddDays(-45),
            Line("Cement 50kg bags — Phase 2", SpendCategory.Materials, 400m, 12.5m),
            Line("River sand (tonnes)", SpendCategory.Materials, 60m, 28m));
        po1.Issue(now, issuedBy);
        var po1Lines = po1.Lines.ToList();
        Receive(po1, today.AddDays(-40), "Site store — J. Mwita",
            (po1Lines[0].Id, po1Lines[0].Quantity),
            (po1Lines[1].Id, po1Lines[1].Quantity));

        // 2: partially received logistics order.
        var po2 = Order("VEN-0004", today.AddDays(-45), today.AddDays(-30),
            Line("Site haulage trips", SpendCategory.Services, 40m, 95m),
            Line("Equipment transport", SpendCategory.Equipment, 10m, 220m));
        po2.Issue(now, issuedBy);
        var po2Lines = po2.Lines.ToList();
        Receive(po2, today.AddDays(-28), "Logistics desk — R. Atu",
            (po2Lines[0].Id, 25m));

        // 3: issued and overdue with no deliveries.
        var po3 = Order("VEN-0001", today.AddDays(-40), today.AddDays(-20),
            Line("Boundary wall construction (m)", SpendCategory.Works, 180m, 145m),
            Line("Gatehouse works", SpendCategory.Works, 1m, 12_500m));
        po3.Issue(now, issuedBy);

        // 4: draft awaiting approval.
        Order("VEN-0003", today.AddDays(-5), today.AddDays(10),
            Line("Conveyancing services", SpendCategory.Fees, 1m, 8_000m),
            Line("Due diligence report", SpendCategory.Fees, 1m, 3_500m));

        // 5: fully received materials order from an earlier phase.
        var po5 = Order("VEN-0002", today.AddDays(-90), today.AddDays(-75),
            Line("Roofing sheets", SpendCategory.Materials, 320m, 18m),
            Line("Timber beams", SpendCategory.Materials, 150m, 22m));
        po5.Issue(now, issuedBy);
        var po5Lines = po5.Lines.ToList();
        Receive(po5, today.AddDays(-72), "Site store — J. Mwita",
            (po5Lines[0].Id, po5Lines[0].Quantity),
            (po5Lines[1].Id, po5Lines[1].Quantity));

        // 6: cancelled order.
        var po6 = Order("VEN-0006", today.AddDays(-30), today.AddDays(-15),
            Line("Landscaping of show garden", SpendCategory.Services, 1m, 6_500m));
        po6.Issue(now, issuedBy);
        po6.Cancel("Scope merged into the main works contract.", now);

        // 7: issued and current.
        var po7 = Order("VEN-0005", today.AddDays(-3), today.AddDays(12),
            Line("Electricity connection — Phase 2", SpendCategory.Other, 1m, 4_200m),
            Line("Water meter installations", SpendCategory.Other, 12m, 180m));
        po7.Issue(now, issuedBy);

        // 8: draft awaiting approval.
        Order("VEN-0001", today.AddDays(-2), today.AddDays(20),
            Line("Site survey and setting out", SpendCategory.Works, 1m, 5_500m));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedInventoryAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // ----- stores -------------------------------------------------------------
        var central = Store.Create("STR-0001", "Central Warehouse", StoreKind.Main,
            "Plot 7, Nyerere Road, Dar es Salaam",
            "Primary receiving store for all supplier deliveries.");
        var palmGrove = Store.Create("STR-0002", "Palm Grove Site Store", StoreKind.Site,
            "Palm Grove Estate, Mbezi Beach",
            "Materials staged for the Phase 2 build.");
        var kigamboni = Store.Create("STR-0003", "Kigamboni Site Store", StoreKind.Site,
            "Kigamboni Phase 1, Dar es Salaam",
            "Fit-out materials for handover units.");
        var transit = Store.Create("STR-0004", "Transit Yard", StoreKind.Transit,
            "Port Access Road, Dar es Salaam",
            "Holding area for goods moving between stores.");
        var oldDepot = Store.Create("STR-0005", "Mbagala Depot", StoreKind.Other,
            "Mbagala, Dar es Salaam",
            "Decommissioned store retained for historical records.");
        oldDepot.Update(oldDepot.Name, StoreKind.Other, StoreStatus.Inactive,
            oldDepot.Location, oldDepot.Notes);

        db.Stores.AddRange(central, palmGrove, kigamboni, transit, oldDepot);

        // ----- item master --------------------------------------------------------
        var items = new List<InventoryItem>
        {
            InventoryItem.Create("ITM-0001", "Cement 50kg bags", ItemCategory.Materials,
                ItemUnit.Bag, 400m, 12.50m, "Ordinary Portland cement for structural works."),
            InventoryItem.Create("ITM-0002", "River sand", ItemCategory.Materials,
                ItemUnit.Tonne, 40m, 28.00m, "Washed river sand for concrete and screed."),
            InventoryItem.Create("ITM-0003", "Steel reinforcement 12mm", ItemCategory.Materials,
                ItemUnit.Kilogram, 1_000m, 2.80m, "High-yield deformed bars cut to length."),
            InventoryItem.Create("ITM-0004", "Roofing sheets", ItemCategory.Materials,
                ItemUnit.Each, 100m, 18.00m, "Pre-painted corrugated sheets, 3m."),
            InventoryItem.Create("ITM-0005", "PVC pipe 110mm x 6m", ItemCategory.Materials,
                ItemUnit.Each, 40m, 24.00m, "Soil and waste pipework."),
            InventoryItem.Create("ITM-0006", "Plate compactor", ItemCategory.Equipment,
                ItemUnit.Each, 0m, 4_200.00m, "Honda-powered plate compactor for backfill."),
            InventoryItem.Create("ITM-0007", "Safety helmets", ItemCategory.Consumables,
                ItemUnit.Each, 100m, 9.50m, "ANSI-rated hard hats issued to site crews."),
            InventoryItem.Create("ITM-0008", "Diesel", ItemCategory.Consumables,
                ItemUnit.Litre, 500m, 2.10m, "Bulk diesel for plant and generators."),
            InventoryItem.Create("ITM-0009", "Wheelbarrow", ItemCategory.Tools,
                ItemUnit.Each, 10m, 65.00m, "Heavy-duty builder's wheelbarrow."),
            InventoryItem.Create("ITM-0010", "Weatherguard paint 20L", ItemCategory.Materials,
                ItemUnit.Each, 30m, 78.00m, "Exterior masonry paint, off-white."),
            InventoryItem.Create("ITM-0011", "Electrical cable 2.5mm (100m)", ItemCategory.Materials,
                ItemUnit.Roll, 10m, 120.00m, "Single-core copper cable on 100m rolls."),
            InventoryItem.Create("ITM-0012", "Survey total station", ItemCategory.Equipment,
                ItemUnit.Each, 1m, 6_500.00m, "Robotic total station for setting out.")
        };

        db.InventoryItems.AddRange(items);
        var byCode = items.ToDictionary(i => i.Code);
        InventoryItem I(string code) => byCode[code];

        // ----- movement ledger ----------------------------------------------------
        var counters = new Dictionary<int, int>();
        var balances = new Dictionary<(Guid ItemId, Guid StoreId), decimal>();

        decimal BalanceOf(Guid itemId, Guid storeId) =>
            balances.TryGetValue((itemId, storeId), out var value) ? value : 0m;

        void Apply(Guid itemId, Guid storeId, decimal quantity)
        {
            balances[(itemId, storeId)] = decimal.Round(
                BalanceOf(itemId, storeId) + quantity, 2, MidpointRounding.AwayFromZero);
        }

        string NextMovementNumber(DateOnly date)
        {
            counters.TryGetValue(date.Year, out var sequence);
            sequence++;
            counters[date.Year] = sequence;
            return $"MOV-{date.Year}-{sequence:0000}";
        }

        void Move(DateOnly date, MovementType type, InventoryItem item, Store store,
            decimal quantity, string? reference, string? notes)
        {
            var movement = StockMovement.Create(
                NextMovementNumber(date), item.Id, store.Id, type, quantity, date, reference, notes);
            db.StockMovements.Add(movement);
            Apply(movement.ItemId, movement.StoreId, movement.Quantity);
        }

        void Receive(DateOnly date, InventoryItem item, Store store, decimal quantity,
            string reference) =>
            Move(date, MovementType.Receipt, item, store, Math.Abs(quantity), reference, "Supplier delivery");

        void Issue(DateOnly date, InventoryItem item, Store store, decimal quantity,
            string reference, string? notes = null) =>
            Move(date, MovementType.Issue, item, store, -Math.Abs(quantity), reference, notes ?? "Issued to works");

        // Supplier receipts land in the central warehouse.
        Receive(today.AddDays(-150), I("ITM-0001"), central, 500m, "GRN-2026-0001");
        Receive(today.AddDays(-150), I("ITM-0002"), central, 80m, "GRN-2026-0001");
        Receive(today.AddDays(-150), I("ITM-0003"), central, 2_000m, "GRN-2026-0001");
        Receive(today.AddDays(-140), I("ITM-0004"), central, 300m, "GRN-2026-0002");
        Receive(today.AddDays(-140), I("ITM-0005"), central, 80m, "GRN-2026-0002");
        Receive(today.AddDays(-140), I("ITM-0009"), central, 10m, "GRN-2026-0002");
        Receive(today.AddDays(-120), I("ITM-0010"), central, 60m, "GRN-2026-0003");
        Receive(today.AddDays(-120), I("ITM-0011"), central, 40m, "GRN-2026-0003");
        Receive(today.AddDays(-120), I("ITM-0007"), central, 120m, "GRN-2026-0003");
        Receive(today.AddDays(-90), I("ITM-0008"), central, 2_000m, "GRN-2026-0004");
        Receive(today.AddDays(-90), I("ITM-0006"), central, 1m, "GRN-2026-0004");
        Receive(today.AddDays(-45), I("ITM-0001"), central, 200m, "GRN-2026-0005");
        Receive(today.AddDays(-45), I("ITM-0002"), central, 20m, "GRN-2026-0005");
        Receive(today.AddDays(-20), I("ITM-0012"), central, 1m, "GRN-2026-0006");
        Receive(today.AddDays(-20), I("ITM-0007"), central, 40m, "GRN-2026-0006");

        // ----- transfers ----------------------------------------------------------
        var transferSequence = 0;
        var transfers = new List<StockTransfer>();

        StockTransfer Transfer(DateOnly date, Store from, Store to, string? notes,
            params (InventoryItem Item, decimal Quantity)[] lines)
        {
            transferSequence++;
            var transfer = StockTransfer.Create(
                $"TRF-{date.Year}-{transferSequence:0000}", from.Id, to.Id, date, notes);
            transfer.ReplaceLines(lines.Select(l =>
                StockTransferLine.Create(l.Item.Id, l.Item.Name, l.Quantity)));
            db.StockTransfers.Add(transfer);
            transfers.Add(transfer);
            return transfer;
        }

        void PostTransfer(StockTransfer transfer)
        {
            foreach (var line in transfer.Lines)
            {
                var (outbound, inbound) = StockMovement.ForTransfer(
                    NextMovementNumber(transfer.Date),
                    NextMovementNumber(transfer.Date),
                    line.ItemId,
                    transfer.FromStoreId,
                    transfer.ToStoreId,
                    line.Quantity,
                    transfer.Date,
                    transfer.Number);

                db.StockMovements.Add(outbound);
                Apply(outbound.ItemId, outbound.StoreId, outbound.Quantity);
                db.StockMovements.Add(inbound);
                Apply(inbound.ItemId, inbound.StoreId, inbound.Quantity);
            }

            transfer.Complete(now);
        }

        var t1 = Transfer(today.AddDays(-110), central, palmGrove,
            "Phase 2 substructure materials",
            (I("ITM-0001"), 220m), (I("ITM-0002"), 25m), (I("ITM-0003"), 600m));
        PostTransfer(t1);

        var t2 = Transfer(today.AddDays(-80), central, palmGrove,
            "Roofing and finishes",
            (I("ITM-0004"), 120m), (I("ITM-0005"), 30m), (I("ITM-0010"), 24m));
        PostTransfer(t2);

        var t3 = Transfer(today.AddDays(-60), central, kigamboni,
            "Handover unit fit-out",
            (I("ITM-0001"), 90m), (I("ITM-0011"), 12m), (I("ITM-0010"), 16m),
            (I("ITM-0005"), 25m));
        PostTransfer(t3);

        var t4 = Transfer(today.AddDays(-25), central, palmGrove,
            "Plant consumables for compaction works",
            (I("ITM-0007"), 90m), (I("ITM-0008"), 1600m), (I("ITM-0009"), 6m));
        PostTransfer(t4);

        Transfer(today.AddDays(-4), central, kigamboni,
            "Cable top-up requested by electrical subcontractor",
            (I("ITM-0011"), 5m));

        var t6 = Transfer(today.AddDays(-6), central, transit,
            "Bulk diesel movement superseded by direct delivery",
            (I("ITM-0008"), 200m));
        t6.Cancel();

        // ----- issues to works ----------------------------------------------------
        Issue(today.AddDays(-95), I("ITM-0001"), palmGrove, 85m, "REQ-2026-0011");
        Issue(today.AddDays(-92), I("ITM-0002"), palmGrove, 9m, "REQ-2026-0011");
        Issue(today.AddDays(-88), I("ITM-0003"), palmGrove, 150m, "REQ-2026-0012");
        Issue(today.AddDays(-70), I("ITM-0004"), palmGrove, 45m, "REQ-2026-0015");
        Issue(today.AddDays(-55), I("ITM-0001"), kigamboni, 30m, "REQ-2026-0018");
        Issue(today.AddDays(-50), I("ITM-0011"), kigamboni, 8m, "REQ-2026-0018");
        Issue(today.AddDays(-48), I("ITM-0010"), kigamboni, 12m, "REQ-2026-0019");
        Issue(today.AddDays(-45), I("ITM-0005"), kigamboni, 20m, "REQ-2026-0019");
        Issue(today.AddDays(-30), I("ITM-0007"), palmGrove, 75m, "REQ-2026-0021",
            "Issued to the full site crew at shift start.");
        Issue(today.AddDays(-28), I("ITM-0008"), palmGrove, 600m, "REQ-2026-0021");
        Issue(today.AddDays(-18), I("ITM-0009"), palmGrove, 2m, "REQ-2026-0023",
            "Two barrows written off after axle failure.");
        Issue(today.AddDays(-35), I("ITM-0001"), palmGrove, 70m, "REQ-2026-0020");
        Issue(today.AddDays(-33), I("ITM-0001"), kigamboni, 50m, "REQ-2026-0022");
        Issue(today.AddDays(-12), I("ITM-0008"), palmGrove, 950m, "REQ-2026-0024",
            "Generator servicing and compaction plant fuel.");

        // A minor shrinkage adjustment picked up by a supervisor.
        Move(today.AddDays(-10), MovementType.Adjustment, I("ITM-0008"), palmGrove,
            -10m, "ADJ-2026-0001", "Evaporation and spillage correction");

        // ----- stock counts -------------------------------------------------------
        var countSequence = 0;
        StockCount NewCount(DateOnly date, Store store, string? notes,
            params (InventoryItem Item, decimal CountedQuantity)[] lines)
        {
            countSequence++;
            var count = StockCount.Create(
                $"CNT-{date.Year}-{countSequence:0000}", store.Id, date, notes);
            count.ReplaceLines(lines.Select(l => StockCountLine.Create(
                l.Item.Id,
                l.Item.Name,
                BalanceOf(l.Item.Id, store.Id),
                l.CountedQuantity)));
            db.StockCounts.Add(count);
            return count;
        }

        var cementCounted = BalanceOf(I("ITM-0001").Id, palmGrove.Id) - 2m;
        var sandAtPalm = BalanceOf(I("ITM-0002").Id, palmGrove.Id);

        var completedCount = NewCount(today.AddDays(-7), palmGrove,
            "Quarterly stock take — variance reviewed by the storekeeper.",
            (I("ITM-0001"), cementCounted), (I("ITM-0002"), sandAtPalm));

        foreach (var line in completedCount.Lines)
        {
            var variance = decimal.Round(
                line.CountedQuantity - line.SystemQuantity, 2, MidpointRounding.AwayFromZero);
            if (variance == 0m) continue;

            var adjustment = StockMovement.Create(
                NextMovementNumber(completedCount.Date),
                line.ItemId,
                palmGrove.Id,
                MovementType.Adjustment,
                variance,
                completedCount.Date,
                completedCount.Number,
                "Stock count adjustment");
            db.StockMovements.Add(adjustment);
            Apply(adjustment.ItemId, adjustment.StoreId, adjustment.Quantity);
        }

        completedCount.Complete(now);

        NewCount(today.AddDays(-1), central,
            "Mid-month count of high-value materials.",
            (I("ITM-0001"), BalanceOf(I("ITM-0001").Id, central.Id) - 5m),
            (I("ITM-0004"), BalanceOf(I("ITM-0004").Id, central.Id)));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedInvestmentAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // ----- investor master ----------------------------------------------------
        var investors = new[]
        {
            Investor.Create("IVR-0001", "Mkoba Family Office", InvestorType.Individual,
                "office@mkoba.co.tz", "+255 754 100 100", "Tanzania",
                "Founding investor in the Palm Grove and Kigamboni vehicles."),
            Investor.Create("IVR-0002", "Tanzania Pension Fund", InvestorType.Institutional,
                "investments@tpf.go.tz", "+255 22 200 2000", "Tanzania",
                "Long-term institutional investor focused on income assets."),
            Investor.Create("IVR-0003", "Coastline Capital Ltd", InvestorType.Corporate,
                "deals@coastlinecapital.co.tz", "+255 762 300 300", "Tanzania",
                "Private company investing retained earnings in real assets."),
            Investor.Create("IVR-0004", "Serengeti Trust", InvestorType.Trust,
                "trustees@serengetitrust.org", "+255 715 400 400", "Tanzania",
                "Family trust with a diversified property mandate."),
            Investor.Create("IVR-0005", "Amani Endowment", InvestorType.Institutional,
                "endowment@amani.ac.tz", "+255 22 500 5000", "Tanzania",
                "University endowment seeking stable capital growth."),
            Investor.Create("IVR-0006", "Rift Valley Holdings", InvestorType.Corporate,
                "finance@riftvalley.co.ke", "+254 20 600 600", "Kenya",
                "Regional holding company with cross-border exposure.")
        };

        db.Investors.AddRange(investors);
        var byNumber = investors.ToDictionary(i => i.Number);
        Investor Inv(string number) => byNumber[number];

        // ----- investment vehicles ------------------------------------------------
        var palm = InvestmentVehicle.Create("IVS-2026-0001", "Palm Grove Income Fund",
            "Residential", 5_000_000m, "USD", today.AddDays(-180),
            "Rental income from completed units at Palm Grove Estate.");
        palm.Update(palm.Name, palm.AssetClass, palm.TargetAmount, palm.Currency,
            palm.OpenDate, null, InvestmentStatus.Open, palm.Notes);

        var riverside = InvestmentVehicle.Create("IVS-2026-0002", "Riverside Logistics Fund",
            "Industrial", 8_000_000m, "USD", today.AddDays(-120),
            "Warehousing and light-industrial units at Riverside Business Park.");
        riverside.Update(riverside.Name, riverside.AssetClass, riverside.TargetAmount,
            riverside.Currency, riverside.OpenDate, null, InvestmentStatus.Open, riverside.Notes);

        var kigamboni = InvestmentVehicle.Create("IVS-2025-0001", "Kigamboni Retail Fund",
            "Retail", 3_500_000m, "USD", today.AddDays(-430),
            "Neighbourhood retail centre, fully subscribed and closed to new capital.");
        kigamboni.Update(kigamboni.Name, kigamboni.AssetClass, kigamboni.TargetAmount,
            kigamboni.Currency, kigamboni.OpenDate, today.AddDays(-60),
            InvestmentStatus.Closed, kigamboni.Notes);

        var coastal = InvestmentVehicle.Create("IVS-2026-0003", "Coastal Hospitality Fund",
            "Hospitality", 6_000_000m, "USD", today.AddDays(15),
            "Resort and serviced-apartment portfolio on the north coast.");

        db.InvestmentVehicles.AddRange(palm, riverside, kigamboni, coastal);

        // ----- commitments --------------------------------------------------------
        Commitment Commit(string number, Investor investor, InvestmentVehicle investment,
            decimal amount, DateOnly date)
        {
            var commitment = Commitment.Create(number, investor.Id, investment.Id, amount, date, null);
            db.Commitments.Add(commitment);
            return commitment;
        }

        var c1 = Commit("CMT-2026-0001", Inv("IVR-0001"), palm, 1_500_000m, today.AddDays(-175));
        var c2 = Commit("CMT-2026-0002", Inv("IVR-0002"), palm, 1_200_000m, today.AddDays(-170));
        var c3 = Commit("CMT-2026-0003", Inv("IVR-0003"), palm, 800_000m, today.AddDays(-165));

        var c4 = Commit("CMT-2026-0004", Inv("IVR-0002"), riverside, 2_000_000m, today.AddDays(-115));
        var c5 = Commit("CMT-2026-0005", Inv("IVR-0004"), riverside, 1_500_000m, today.AddDays(-110));
        var c6 = Commit("CMT-2026-0006", Inv("IVR-0005"), riverside, 1_000_000m, today.AddDays(-105));
        var c7 = Commit("CMT-2026-0007", Inv("IVR-0006"), riverside, 500_000m, today.AddDays(-100));

        var withdrawn = Commit("CMT-2026-0008", Inv("IVR-0004"), palm, 500_000m, today.AddDays(-160));
        withdrawn.Withdraw();

        var c9 = Commit("CMT-2026-0009", Inv("IVR-0001"), kigamboni, 1_000_000m, today.AddDays(-420));
        var c10 = Commit("CMT-2026-0010", Inv("IVR-0003"), kigamboni, 750_000m, today.AddDays(-415));
        var c11 = Commit("CMT-2026-0011", Inv("IVR-0005"), kigamboni, 500_000m, today.AddDays(-410));

        // ----- capital calls ------------------------------------------------------
        CapitalCall NewCall(string number, InvestmentVehicle investment, DateOnly date,
            decimal amount, string purpose, params (Commitment Commitment, decimal Amount)[] lines)
        {
            var call = CapitalCall.Create(number, investment.Id, date, date.AddDays(30),
                amount, purpose, null);
            call.ReplaceLines(lines.Select(l => CapitalCallLine.Create(l.Commitment.Id, l.Amount)));
            db.CapitalCalls.Add(call);
            return call;
        }

        var call1 = NewCall("CAL-2026-0001", palm, today.AddDays(-160), 1_050_000m,
            "Phase 2 construction draw",
            (c1, 450_000m), (c2, 360_000m), (c3, 240_000m));
        call1.Issue(now);
        call1.Settle(now);

        var call2 = NewCall("CAL-2026-0002", palm, today.AddDays(-95), 700_000m,
            "Fit-out and landscaping",
            (c1, 300_000m), (c2, 240_000m), (c3, 160_000m));
        call2.Issue(now);

        NewCall("CAL-2026-0003", palm, today.AddDays(-10), 350_000m,
            "Marketing suite refurbishment",
            (c1, 150_000m), (c2, 120_000m), (c3, 80_000m));

        var call4 = NewCall("CAL-2026-0004", riverside, today.AddDays(-45), 1_500_000m,
            "Warehouse shell and slab",
            (c4, 600_000m), (c5, 450_000m), (c6, 300_000m), (c7, 150_000m));
        call4.Issue(now);
        call4.Settle(now);

        var call5 = NewCall("CAL-2026-0005", riverside, today.AddDays(-15), 1_000_000m,
            "Roofing and yard works",
            (c4, 400_000m), (c5, 300_000m), (c6, 200_000m), (c7, 100_000m));
        call5.Issue(now);

        // ----- distributions ------------------------------------------------------
        Distribution NewDistribution(string number, InvestmentVehicle investment, DateOnly date,
            decimal amount, DistributionType type, string? notes,
            params (Commitment Commitment, decimal Amount)[] lines)
        {
            var distribution = Distribution.Create(number, investment.Id, date, amount, type, notes);
            distribution.ReplaceLines(lines.Select(l =>
                DistributionLine.Create(l.Commitment.Id, l.Amount)));
            db.Distributions.Add(distribution);
            return distribution;
        }

        var dist1 = NewDistribution("DST-2026-0001", palm, today.AddDays(-140), 175_000m,
            DistributionType.Income, "Quarterly rental distribution.",
            (c1, 75_000m), (c2, 60_000m), (c3, 40_000m));
        dist1.Approve(now);
        dist1.Pay(now);

        var dist2 = NewDistribution("DST-2026-0002", palm, today.AddDays(-70), 105_000m,
            DistributionType.Income, "Rental distribution pending payment run.",
            (c1, 45_000m), (c2, 36_000m), (c3, 24_000m));
        dist2.Approve(now);

        var dist3 = NewDistribution("DST-2026-0003", riverside, today.AddDays(-30), 250_000m,
            DistributionType.Income, "Interim distribution from pre-let units.",
            (c4, 100_000m), (c5, 75_000m), (c6, 50_000m), (c7, 25_000m));
        dist3.Approve(now);
        dist3.Pay(now);

        NewDistribution("DST-2026-0004", riverside, today.AddDays(-3), 150_000m,
            DistributionType.Capital, "Capital return following refinancing.",
            (c4, 60_000m), (c5, 45_000m), (c6, 30_000m), (c7, 15_000m));

        var dist5 = NewDistribution("DST-2026-0005", kigamboni, today.AddDays(-120), 90_000m,
            DistributionType.Income, "Final income distribution before closing.",
            (c9, 40_000m), (c10, 30_000m), (c11, 20_000m));
        dist5.Approve(now);
        dist5.Pay(now);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedBudgetingAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var year = now.Year;

        Budget NewBudget(string number, string name, int fiscalYear, BudgetScope scope,
            string? scopeName, string currency, string? notes,
            params (string Code, string AccountName, BudgetLineType Type, string? Description, decimal Planned)[] lines)
        {
            var budget = Budget.Create(number, name, fiscalYear, scope, scopeName, currency, notes);
            foreach (var line in lines)
            {
                budget.AddLine(BudgetLine.Create(
                    line.Code, line.AccountName, line.Type, line.Description, line.Planned, null));
            }

            db.Budgets.Add(budget);
            return budget;
        }

        var operating = NewBudget($"BUD-{year}-0001", $"Corporate operating budget {year}",
            year, BudgetScope.Company, "Head office", "USD",
            "Approved operating plan covering sales, marketing and payroll.",
            ("4000", "Sales revenue", BudgetLineType.Revenue, "Plot and unit sales", 12_000_000m),
            ("4100", "Other income", BudgetLineType.Revenue, "Fees and penalties", 450_000m),
            ("5000", "Cost of sales", BudgetLineType.Expense, "Land and construction", 4_500_000m),
            ("5100", "Operating expenses", BudgetLineType.Expense, "Administration and utilities", 2_800_000m),
            ("5200", "Marketing expenses", BudgetLineType.Expense, "Campaigns and listings", 900_000m),
            ("5300", "Salaries and wages", BudgetLineType.Expense, "Payroll", 1_600_000m));
        operating.Approve(now);
        operating.Activate(now);

        NewBudget($"BUD-{year}-0002", "Palm Grove development budget",
            year, BudgetScope.Development, "Palm Grove Estate", "USD",
            "Draft development budget pending quantity-surveyor review.",
            ("5000", "Cost of sales", BudgetLineType.Expense, "Construction and land", 2_000_000m),
            ("5200", "Marketing expenses", BudgetLineType.Expense, "Launch campaign", 250_000m),
            ("1500", "Property and equipment", BudgetLineType.Capital, "Site equipment", 180_000m));

        var marketing = NewBudget($"BUD-{year}-0003", "Marketing campaign budget",
            year, BudgetScope.Department, "Marketing", "USD",
            "Approved campaign budget for the next launch.",
            ("5200", "Marketing expenses", BudgetLineType.Expense, "Launch campaign", 600_000m),
            ("5100", "Operating expenses", BudgetLineType.Expense, "Events and roadshows", 150_000m));
        marketing.Approve(now);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedAssetsAsync(CancellationToken ct)
    {
        var today = clock.Today;

        DateTimeOffset At(DateOnly date) =>
            new(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

        Asset NewAsset(string number, string name, AssetCategory category, string? location,
            string? custodian, string? serial, DateOnly purchased, decimal cost,
            int life, decimal salvage)
        {
            var asset = Asset.Create(number, name, category, location, custodian, serial,
                purchased, cost, "USD", life, salvage, null);
            db.Assets.Add(asset);
            return asset;
        }

        void Completed(Asset asset, string description, MaintenanceType type, DateOnly started,
            DateOnly completed, string? vendor, decimal cost)
        {
            var record = asset.ScheduleMaintenance(description, type, started, vendor, cost, null);
            record.Start(At(started));
            record.Complete(completed, cost, vendor, null);
        }

        var building = NewAsset("AST-2021-0001", "Head office building", AssetCategory.Buildings,
            "Plot 44, Bagamoyo Road, Dar es Salaam", "Facilities", "BLD-HQ-001",
            new DateOnly(2021, 6, 30), 1_850_000m, 40, 250_000m);
        var landCruiser = NewAsset("AST-2022-0001", "Toyota Land Cruiser V8", AssetCategory.Vehicles,
            "Head office fleet", "Transport pool", "TZ-ABC-421",
            new DateOnly(2022, 2, 15), 128_000m, 6, 18_000m);
        var excavator = NewAsset("AST-2023-0001", "CAT 320 hydraulic excavator", AssetCategory.Plant,
            "Palm Grove Estate site", "Plant yard", "CAT320-8841",
            new DateOnly(2023, 4, 10), 245_000m, 10, 25_000m);
        var furniture = NewAsset("AST-2023-0002", "Office furniture and workstations", AssetCategory.Furniture,
            "Head office, second floor", "Administration", "FUR-2023",
            new DateOnly(2023, 8, 1), 68_500m, 8, 5_000m);
        var hilux = NewAsset("AST-2024-0001", "Toyota Hilux double cab", AssetCategory.Vehicles,
            "Riverside Business Park", "Site supervision", "TZ-XYZ-118",
            new DateOnly(2024, 3, 15), 62_000m, 5, 8_000m);
        var generator = NewAsset("AST-2024-0002", "150 kVA site generator", AssetCategory.Plant,
            "Palm Grove Estate site", "Plant yard", "GEN-150-2211",
            new DateOnly(2024, 9, 20), 54_000m, 8, 4_000m);
        var laptops = NewAsset("AST-2025-0001", "Laptop fleet (24 units)", AssetCategory.ItEquipment,
            "Head office and site offices", "IT", "IT-LT-2025",
            new DateOnly(2025, 1, 20), 48_000m, 3, 2_400m);
        var drone = NewAsset("AST-2025-0002", "Survey drone and mapping kit", AssetCategory.Equipment,
            "Survey department", "Survey team", "DRN-0092",
            new DateOnly(2025, 7, 5), 12_500m, 4, 1_500m);
        var mixer = NewAsset("AST-2025-0003", "Concrete mixer 400L", AssetCategory.Plant,
            "Palm Grove Estate site", "Plant yard", "MIX-400-77",
            new DateOnly(2025, 11, 10), 36_000m, 7, 3_000m);

        Completed(building, "Fire extinguisher and alarm service", MaintenanceType.Preventive,
            today.AddDays(-216), today.AddDays(-209), "Safety First Ltd", 450m);
        building.ScheduleMaintenance("HVAC servicing", MaintenanceType.Preventive,
            today.AddDays(52), "Cool Air Ltd", 1_200m, null);

        Completed(landCruiser, "40,000 km major service", MaintenanceType.Preventive,
            today.AddDays(-81), today.AddDays(-74), "Toyota Tanzania", 920m);

        Completed(excavator, "500-hour hydraulic service", MaintenanceType.Preventive,
            today.AddDays(-132), today.AddDays(-125), "Mantrac Tanzania", 1_850m);
        excavator.ScheduleMaintenance("Hydraulic hose inspection", MaintenanceType.Inspection,
            today.AddDays(31), "Mantrac Tanzania", 400m, null);

        hilux.ScheduleMaintenance("Brake pad replacement", MaintenanceType.Corrective,
            today.AddDays(13), "Toyota Tanzania", 650m, null);

        Completed(generator, "Fuel filter and injector service", MaintenanceType.Corrective,
            today.AddDays(-200), today.AddDays(-193), "Cummins Tanzania", 780m);
        var generatorService = generator.ScheduleMaintenance("Annual generator service",
            MaintenanceType.Preventive, today.AddDays(-5), "Cummins Tanzania", 2_400m,
            "Site power is on mains while the generator is serviced.");
        generator.StartMaintenance(generatorService.Id, At(today.AddDays(-5)));

        Completed(laptops, "Annual IT asset audit", MaintenanceType.Inspection,
            today.AddDays(-248), today.AddDays(-241), null, 0m);

        drone.ScheduleMaintenance("Annual calibration and firmware update", MaintenanceType.Inspection,
            today.AddDays(85), "DroneHub", 180m, null);

        mixer.Dispose(22_000m, "Replaced by a higher-capacity mixer.",
            At(today.AddDays(-76)));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedHrAsync(CancellationToken ct)
    {
        var today = clock.Today;

        DateTimeOffset At(DateOnly date) =>
            new(date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

        var departments = new Dictionary<string, Department>(StringComparer.OrdinalIgnoreCase);

        Department NewDepartment(string code, string name, string description)
        {
            var department = Department.Create(code, name, description);
            db.Departments.Add(department);
            departments[code] = department;
            return department;
        }

        NewDepartment("FIN", "Finance", "Accounting, treasury, payroll and financial reporting.");
        NewDepartment("SAL", "Sales", "Revenue, quotations, contracts and customer acquisition.");
        NewDepartment("OPS", "Operations", "Estate operations, facilities and security.");
        NewDepartment("PRJ", "Projects", "Development delivery, site engineering and quality control.");
        NewDepartment("CCR", "Customer Care", "Post-sale care, service requests and customer contact.");
        NewDepartment("HRM", "Human Resources", "People operations, payroll preparation and compliance.");
        NewDepartment("IT", "Information Technology", "Infrastructure, applications and information security.");

        Employee NewEmployee(string number, string firstName, string lastName, string jobTitle,
            string department, EmploymentType type, DateOnly hired, decimal baseSalary,
            decimal housing, decimal transport, int leaveDays, string? email = null,
            string? phone = null, string? notes = null)
        {
            var employee = Employee.Create(number, firstName, lastName,
                email ?? $"{firstName.ToLowerInvariant()}.{lastName.ToLowerInvariant()}@rems.local",
                phone, jobTitle, departments[department].Id, type, hired, baseSalary, housing,
                transport, "USD", leaveDays, notes);
            db.Employees.Add(employee);
            return employee;
        }

        var sarah = NewEmployee("EMP-0001", "Sarah", "Mwakalinga", "Finance Manager", "FIN",
            EmploymentType.Permanent, new DateOnly(2019, 3, 4), 4_200m, 840m, 320m, 24,
            phone: "+255 754 110 221", notes: "Holds signing authority up to 50,000 USD.");
        var peter = NewEmployee("EMP-0002", "Peter", "Mushi", "Accountant", "FIN",
            EmploymentType.Permanent, new DateOnly(2020, 7, 13), 2_600m, 520m, 260m, 21,
            phone: "+255 754 110 222");
        var rehema = NewEmployee("EMP-0003", "Rehema", "Mwansasu", "Sales Director", "SAL",
            EmploymentType.Permanent, new DateOnly(2018, 5, 21), 4_600m, 920m, 380m, 24,
            phone: "+255 754 110 223", notes: "Carries the quarterly contracted-value target.");
        var baraka = NewEmployee("EMP-0004", "Baraka", "Lyimo", "Sales Executive", "SAL",
            EmploymentType.Contract, new DateOnly(2023, 5, 15), 2_400m, 480m, 240m, 18,
            phone: "+255 754 110 224");
        var emmanuel = NewEmployee("EMP-0005", "Emmanuel", "Kessy", "Operations Manager", "OPS",
            EmploymentType.Permanent, new DateOnly(2019, 9, 3), 3_600m, 720m, 300m, 24,
            phone: "+255 754 110 225");
        var fatuma = NewEmployee("EMP-0006", "Fatuma", "Abdallah", "Facilities Coordinator", "OPS",
            EmploymentType.Permanent, new DateOnly(2021, 4, 12), 2_100m, 420m, 210m, 21,
            phone: "+255 754 110 226");
        var christopher = NewEmployee("EMP-0007", "Christopher", "Mwita", "Project Manager", "PRJ",
            EmploymentType.Permanent, new DateOnly(2020, 2, 10), 4_000m, 800m, 340m, 24,
            phone: "+255 754 110 227", notes: "Responsible for Palm Grove Estate phases 2 and 3.");
        var neema = NewEmployee("EMP-0008", "Neema", "Chuwa", "Site Engineer", "PRJ",
            EmploymentType.Permanent, new DateOnly(2022, 8, 16), 2_800m, 560m, 280m, 21,
            phone: "+255 754 110 228");
        var zawadi = NewEmployee("EMP-0009", "Zawadi", "Mushi", "Customer Care Lead", "CCR",
            EmploymentType.Permanent, new DateOnly(2021, 10, 4), 2_000m, 400m, 200m, 21,
            phone: "+255 754 110 229");
        var amani = NewEmployee("EMP-0010", "Amani", "Kileo", "Customer Care Agent", "CCR",
            EmploymentType.PartTime, new DateOnly(2024, 6, 3), 1_500m, 300m, 150m, 15,
            phone: "+255 754 110 230");
        var henry = NewEmployee("EMP-0011", "Henry", "Mwaikambo", "HR Officer", "HRM",
            EmploymentType.Permanent, new DateOnly(2022, 3, 21), 2_400m, 480m, 240m, 21,
            phone: "+255 754 110 231", notes: "Owns the monthly payroll input pack.");
        var yusuf = NewEmployee("EMP-0012", "Yusuf", "Mwenda", "IT Support Officer", "IT",
            EmploymentType.Permanent, new DateOnly(2023, 2, 6), 2_300m, 460m, 230m, 21,
            phone: "+255 754 110 232");
        var glory = NewEmployee("EMP-0013", "Glory", "Shayo", "Systems Administrator", "IT",
            EmploymentType.Contract, new DateOnly(2021, 11, 15), 2_700m, 540m, 270m, 18,
            phone: "+255 754 110 233");

        // Pending decisions for the HR manager's approval queue.
        var festive = christopher.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 31),
            "Annual leave over the festive season with family upcountry.");
        peter.RequestLeave(LeaveType.Sick,
            today.AddDays(1), today.AddDays(2),
            "Medical review and follow-up at the clinic.");

        // Approved leave, including one that covers today and one unpaid block this month.
        emmanuel.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 18), "Annual leave.").Approve(
            At(new DateOnly(2026, 11, 28)), null);
        sarah.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 8, 3), new DateOnly(2026, 8, 14),
            "Annual leave, booked in January.").Approve(At(new DateOnly(2026, 7, 20)), null);
        var unpaid = baraka.RequestLeave(LeaveType.Unpaid,
            new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 11),
            "Unpaid leave for a family matter.");
        unpaid.Approve(At(new DateOnly(2026, 11, 26)), "Approved without pay.");
        zawadi.RequestLeave(LeaveType.Sick,
            new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6),
            "Malaria treatment and recovery.").Approve(At(new DateOnly(2026, 10, 5)), null);

        // Rejected and cancelled requests keep their decision evidence.
        yusuf.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 27),
            "Short break before the year-end release.").Reject(At(new DateOnly(2026, 11, 16)),
            "Quarter-end IT change freeze; please rebook after the release.");
        fatuma.RequestLeave(LeaveType.Compassionate,
            new DateOnly(2026, 9, 14), new DateOnly(2026, 9, 15),
            "Family bereavement.").Cancel();

        // Nine timesheets across draft, submitted, approved and rejected states.
        void Approved(Timesheet sheet, DateOnly submitted, DateOnly decided, string? note = null)
        {
            sheet.Submit(At(submitted));
            sheet.Approve(At(decided), note);
        }

        void Submitted(Timesheet sheet, DateOnly submitted) => sheet.Submit(At(submitted));

        Approved(sarah.LogTimesheet(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31),
            176m, 0m, "Month-end close completed on 4 November."),
            new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 3));

        Submitted(peter.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168m, 4m, "Includes the two evenings spent on the audit pack."),
            new DateOnly(2026, 12, 1));

        Submitted(baraka.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            160m, 12m, "Weekend viewings on 7, 14 and 21 November."),
            new DateOnly(2026, 12, 2));

        Approved(emmanuel.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168m, 0m, null), new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1));

        fatuma.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168m, 6m, "Two Saturday security walk-throughs.");

        Approved(christopher.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            176m, 8m, "Site handover inspections at phase 2."),
            new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1),
            "Overtime approved for the phase 2 inspections.");

        var neemaSheet = neema.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            160m, 0m, null);
        neemaSheet.Submit(At(new DateOnly(2026, 12, 1)));
        neemaSheet.Reject(At(new DateOnly(2026, 12, 2)),
            "Timesheet is missing site diary references for 12 and 19 November.");

        Approved(henry.LogTimesheet(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31),
            168m, 0m, null), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 2));

        yusuf.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168m, 2m, "Two evenings of after-hours support.");

        glory.Exit(new DateOnly(2026, 11, 30), "End of fixed-term contract.");

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedDocumentsAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var year = today.Year;

        DateTimeOffset At(DateOnly date) =>
            new(date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

        var anchor = today;
        var sequence = 0;

        string NextNumber() => $"DOC-{year:0000}-{++sequence:0000}";

        Document NewDocument(
            string title,
            DocumentCategory category,
            string owner,
            string? linkedTo,
            Confidentiality confidentiality,
            DateOnly? retentionDate,
            string? tags,
            string? description = null,
            string? notes = null)
        {
            var document = Document.Create(NextNumber(), title, category, description, owner,
                linkedTo, confidentiality, retentionDate, tags, notes);
            db.Documents.Add(document);
            return document;
        }

        void Upload(Document document, DateOnly on, string fileName, string? notes = null)
        {
            var body = Encoding.UTF8.GetBytes(
                $"# {document.Title}\n\nDocument: {document.Number}\nVersion file: {fileName}\n");
            document.AddVersion(fileName, "text/markdown", body, notes, document.Owner, At(on));
        }

        void Approve(Document document, DateOnly submitted, DateOnly approved, string? note = null)
        {
            document.SubmitForReview(At(submitted));
            document.Approve(At(approved), note);
        }

        // 1 — Approved contract with two versions.
        var msa = NewDocument(
            "Master Service Agreement - Palm Grove Facilities", DocumentCategory.Contract,
            "Sarah Mwakalinga", "Palm Grove Estate", Confidentiality.Restricted, today.AddDays(420),
            "contract, facilities",
            "Facilities management agreement covering the common areas and clubhouse.",
            "Annual review aligned to the budget cycle.");
        Upload(msa, anchor.AddMonths(-4).AddDays(-2), "master-service-agreement-v1.md",
            "Initial draft agreed with the vendor.");
        Upload(msa, anchor.AddMonths(-2).AddDays(-4), "master-service-agreement-v2.md",
            "Schedule of rates updated for the coming year.");
        Approve(msa, anchor.AddMonths(-2), anchor.AddMonths(-2).AddDays(3),
            "Approved by finance and legal.");

        // 2 — Confidential drawing set at revision C.
        var drawings = NewDocument(
            "Riverside Business Park - Structural Drawings Rev C", DocumentCategory.Drawing,
            "Christopher Mwita", "Riverside Business Park", Confidentiality.Confidential,
            today.AddDays(700), "drawing, structural",
            "Structural package for blocks A and B including shear wall revisions.",
            "Controlled copy issued to the contractor.");
        Upload(drawings, anchor.AddMonths(-3), "riverside-structural-rev-b.md",
            "Issued for consultant review.");
        Upload(drawings, anchor.AddMonths(-1).AddDays(-3), "riverside-structural-rev-c.md",
            "Revised shear wall and foundation details.");
        Approve(drawings, anchor.AddMonths(-1), anchor.AddMonths(-1).AddDays(4),
            "Reviewed by the project engineer.");

        // 3 — Policy awaiting a decision, retention review due within 90 days.
        var policy = NewDocument(
            "Data Protection Policy", DocumentCategory.Policy,
            "Henry Mwaikambo", "Group Policy", Confidentiality.Internal, today.AddDays(55),
            "policy, data",
            "Personal data handling, retention and breach notification standard.",
            "Retention review falls due this quarter.");
        Upload(policy, anchor.AddMonths(-2).AddDays(-6), "data-protection-policy-v1.md",
            "First draft for legal review.");
        Upload(policy, anchor.AddMonths(-1).AddDays(-2), "data-protection-policy-v2.md",
            "Incorporates the revised retention schedule.");
        policy.SubmitForReview(At(today.AddDays(-5)));

        // 4 — Permit approaching its retention review date.
        var permit = NewDocument(
            "NCC Building Permit - Palm Grove Phase 2", DocumentCategory.Permit,
            "Christopher Mwita", "Palm Grove Estate", Confidentiality.Restricted, today.AddDays(18),
            "permit, phase 2",
            "Council approval for the phase 2 residential blocks.",
            "Display a copy on the site notice board.");
        Upload(permit, anchor.AddMonths(-3).AddDays(-2), "ncc-permit-phase-2.md",
            "Permit issued by the council.");
        Upload(permit, anchor.AddMonths(-2).AddDays(-3), "ncc-permit-phase-2-amendment.md",
            "Amended parking bay count.");
        Approve(permit, anchor.AddMonths(-2).AddDays(1), anchor.AddMonths(-2).AddDays(3),
            "Approved for site display.");

        // 5 — Quarterly report with a draft and a final revision.
        var salesReport = NewDocument(
            "Q3 Sales Performance Report", DocumentCategory.Report,
            "Rehema Mwansasu", "Sales", Confidentiality.Internal, today.AddDays(365),
            "sales, quarterly",
            "Contracted value, reservations and handovers for the third quarter.",
            "Shared with the board reporting pack.");
        Upload(salesReport, anchor.AddMonths(-2).AddDays(-4), "q3-sales-performance-draft.md",
            "Draft using the closing September numbers.");
        Upload(salesReport, anchor.AddMonths(-2), "q3-sales-performance-final.md",
            "Final figures reconciled to the sales ledger.");
        Approve(salesReport, anchor.AddMonths(-2).AddDays(2), anchor.AddMonths(-2).AddDays(5),
            "No changes required.");

        // 6 — Draft template with one version.
        var checklist = NewDocument(
            "Vendor Onboarding Checklist", DocumentCategory.Template,
            "Peter Mushi", "Procurement", Confidentiality.Internal, null,
            "template, vendors",
            "Compliance, tax and bank verification steps for new suppliers.");
        Upload(checklist, anchor.AddMonths(-1).AddDays(-8), "vendor-onboarding-checklist-v1.md",
            "Simplified the tax clearance step.");

        // 7 — Confidential correspondence awaiting decision.
        var titleSearch = NewDocument(
            "Land Title Search - Block B Plot 14", DocumentCategory.Correspondence,
            "Zawadi Mushi", "Palm Grove Estate Block B", Confidentiality.Confidential,
            today.AddDays(220), "land, title",
            "Registry search confirming the title and encumbrances on plot 14.");
        Upload(titleSearch, anchor.AddMonths(-2).AddDays(1), "land-title-search-block-b-plot-14.md",
            "Search results from the lands registry.");
        titleSearch.SubmitForReview(At(today.AddDays(-8)));

        // 8 — Approved permit whose retention review date has passed.
        var occupancy = NewDocument(
            "Occupancy Certificate - Phase 1", DocumentCategory.Permit,
            "Emmanuel Kessy", "Palm Grove Estate Phase 1", Confidentiality.Internal,
            today.AddDays(-12), "permit, occupancy",
            "Occupancy certificate covering the first eighteen completed units.");
        Upload(occupancy, anchor.AddMonths(-4), "occupancy-certificate-phase-1.md",
            "Certificate issued for 18 units.");
        Approve(occupancy, anchor.AddMonths(-4).AddDays(2), anchor.AddMonths(-4).AddDays(4),
            "Filed in the handover pack.");

        // 9 — Archived agency contract with two versions.
        var agency = NewDocument(
            "Agency Agreement - Coastal Lettings", DocumentCategory.Contract,
            "Baraka Lyimo", "Coastal Lettings", Confidentiality.Restricted, today.AddDays(150),
            "contract, agency",
            "Lettings agency mandate for the coastal apartment inventory.");
        Upload(agency, anchor.AddMonths(-4).AddDays(3), "agency-agreement-coastal-lettings-v1.md",
            "Initial agreement.");
        Upload(agency, anchor.AddMonths(-3).AddDays(4), "agency-agreement-coastal-lettings-v2.md",
            "Commission schedule updated.");
        Approve(agency, anchor.AddMonths(-3).AddDays(8), anchor.AddMonths(-3).AddDays(10),
            "Signed counterpart returned.");
        agency.Archive();

        // 10 — Draft template with no uploaded file yet.
        NewDocument(
            "Supplier Evaluation Template", DocumentCategory.Template,
            "Fatuma Abdallah", "Procurement", Confidentiality.Internal, null,
            "template, procurement",
            "Scoring sheet for annual supplier performance reviews.",
            "No file has been attached yet.");

        // 11 — Archived inspection report with two versions.
        var fireReport = NewDocument(
            "Fire Safety Inspection Report", DocumentCategory.Report,
            "Emmanuel Kessy", "Palm Grove Estate", Confidentiality.Internal, today.AddDays(260),
            "safety, inspection",
            "Annual fire safety audit of the estate common areas and pump room.");
        Upload(fireReport, anchor.AddMonths(-3).AddDays(2), "fire-safety-inspection-report-v1.md",
            "Initial inspection findings.");
        Upload(fireReport, anchor.AddMonths(-2).AddDays(1), "fire-safety-inspection-report-v2.md",
            "Extinguisher servicing evidence attached.");
        Approve(fireReport, anchor.AddMonths(-2).AddDays(5), anchor.AddMonths(-2).AddDays(7),
            "Closed with no outstanding actions.");
        fireReport.Archive();

        // 12 — Active draft template with two revisions.
        var handover = NewDocument(
            "Customer Handover Pack Template", DocumentCategory.Template,
            "Amani Kileo", "Sales", Confidentiality.Internal, null,
            "template, handover",
            "Standard pack issued to a customer on the day of handover.");
        Upload(handover, anchor.AddMonths(-3).AddDays(-1), "handover-pack-template-v1.md");
        Upload(handover, anchor.AddDays(-6), "handover-pack-template-v2.md",
            "Added the utilities transfer checklist.");

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedMessagingAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var year = today.Year;
        var anchor = today;

        DateTimeOffset At(DateOnly date, int hour = 9) =>
            new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        MessageTemplate NewTemplate(
            string code,
            string name,
            MessageChannel channel,
            string? subject,
            string body,
            string? description,
            bool active = true)
        {
            var template = MessageTemplate.Create(code, name, channel, subject, body, description);
            if (!active) template.SetActive(false);
            db.MessageTemplates.Add(template);
            return template;
        }

        var welcomeEmail = NewTemplate(
            "WELCOME_EMAIL", "Welcome email", MessageChannel.Email,
            "Welcome to {{reference}}",
            """
            Dear {{name}},

            Thank you for choosing {{reference}}. Our customer care team will be in touch shortly to complete your onboarding.

            Kind regards,
            Customer Care
            """,
            "Sent when a new customer is onboarded.");

        var paymentReminder = NewTemplate(
            "PAYMENT_REMINDER", "Instalment payment reminder", MessageChannel.Email,
            "Payment reminder for {{reference}}",
            """
            Dear {{name}},

            This is a friendly reminder that your next instalment for {{reference}} is due. Please contact us if you have any questions.

            Kind regards,
            Finance Team
            """,
            "Reminder sent before an instalment due date.");

        var handoverInvite = NewTemplate(
            "HANDOVER_INVITE", "Handover invitation", MessageChannel.Email,
            "Handover appointment for {{reference}}",
            """
            Dear {{name}},

            We are pleased to invite you to the handover of your property at {{reference}}. Please bring your identification and signed acceptance form.

            Kind regards,
            Estate Team
            """,
            "Invitation to a property handover appointment.");

        var paymentDueSms = NewTemplate(
            "PAYMENT_DUE_SMS", "Instalment due SMS", MessageChannel.Sms,
            null,
            "Hi {{name}}, your instalment for {{reference}} is due this week. Call 0800 123 456 for assistance.",
            "Short reminder sent two days before the due date.");

        var handoverReminderSms = NewTemplate(
            "HANDOVER_REMINDER_SMS", "Handover reminder SMS", MessageChannel.Sms,
            null,
            "Reminder: {{name}}, your handover for {{reference}} is scheduled tomorrow at 10:00. Reply STOP to opt out.",
            "Day-before handover reminder.");

        var viewingConfirmation = NewTemplate(
            "VIEWING_CONFIRMATION_WA", "Viewing confirmation", MessageChannel.WhatsApp,
            null,
            "Hello {{name}}, your site viewing for {{reference}} is confirmed. Our agent will meet you at the sales office.",
            "Confirmation of a scheduled site visit.");

        var maintenanceAlert = NewTemplate(
            "MAINTENANCE_ALERT_WA", "Maintenance alert", MessageChannel.WhatsApp,
            null,
            "Hello {{name}}, scheduled maintenance at {{reference}} starts at 08:00 tomorrow. Water supply will pause for two hours.",
            "Notification of planned estate maintenance.");

        NewTemplate(
            "LEGACY_BULK_OFFER", "Legacy bulk offer", MessageChannel.Email,
            "Special offer for {{reference}}",
            """
            Dear {{name}},

            Our limited-period offer for {{reference}} has ended. Please contact sales for current pricing.

            Kind regards,
            Sales Team
            """,
            "Retired campaign template kept for reference.",
            active: false);

        NewTemplate(
            "SURVEY_FOLLOWUP_SMS", "Handover survey follow-up", MessageChannel.Sms,
            null,
            "Thank you for choosing {{reference}}, {{name}}. Share your handover experience using the link in your email.",
            "Follow-up survey retired pending a new short link.",
            active: false);

        var sequence = 0;
        string NextNumber() => $"MSG-{year:0000}-{++sequence:0000}";

        Message NewMessage(
            MessageChannel channel,
            string recipientName,
            string recipientAddress,
            string? subject,
            string body,
            MessageTemplate? template,
            string? relatedTo,
            DateOnly? scheduledFor,
            DateOnly createdOn)
        {
            var created = At(createdOn);
            var message = Message.Create(NextNumber(), channel, recipientName, recipientAddress,
                subject, body, template?.Id, relatedTo, scheduledFor, created);
            message.CreatedAt = created;
            db.Messages.Add(message);
            return message;
        }

        Message FromTemplate(
            MessageTemplate template,
            string recipientName,
            string recipientAddress,
            string? relatedTo,
            DateOnly createdOn,
            DateOnly? scheduledFor = null) =>
            NewMessage(
                template.Channel,
                recipientName,
                recipientAddress,
                template.Subject is null
                    ? null
                    : MessageTemplateRenderer.Render(template.Subject, recipientName, relatedTo),
                MessageTemplateRenderer.Render(template.Body, recipientName, relatedTo),
                template,
                relatedTo,
                scheduledFor,
                createdOn);

        // 1 — Welcome email sent six months ago.
        var welcomeDate = anchor.AddMonths(-6).AddDays(3);
        var m1 = FromTemplate(welcomeEmail, "Neema Mushi", "neema.mushi@example.com",
            "Palm Grove Estate", welcomeDate);
        m1.MarkSent(At(welcomeDate, 10));

        // 2 — Instalment reminder sent five months ago.
        var reminderDate = anchor.AddMonths(-5).AddDays(4);
        var m2 = FromTemplate(paymentReminder, "Baraka Lyimo", "baraka.lyimo@example.com",
            "Palm Grove Estate", reminderDate);
        m2.MarkSent(At(reminderDate, 11));

        // 3 — Instalment due SMS four months ago.
        var smsDate = anchor.AddMonths(-4);
        var m3 = FromTemplate(paymentDueSms, "Amina Juma", "+255 712 345 678",
            "Palm Grove Estate", smsDate);
        m3.MarkSent(At(smsDate, 10));

        // 4 — Handover invitation email.
        var inviteDate = anchor.AddMonths(-4).AddDays(8);
        var m4 = FromTemplate(handoverInvite, "Joseph Mwita", "joseph.mwita@example.com",
            "Riverside Business Park", inviteDate);
        m4.MarkSent(At(inviteDate, 9));

        // 5 — Viewing confirmation on WhatsApp.
        var viewingDate = anchor.AddMonths(-3).AddDays(2);
        var m5 = FromTemplate(viewingConfirmation, "Salma Abdallah", "+255 754 880 221",
            "Riverside Business Park", viewingDate);
        m5.MarkSent(At(viewingDate, 14));

        // 6 — Failed email still waiting in the open queue.
        var failedDate = anchor.AddMonths(-3).AddDays(5);
        var m6 = FromTemplate(paymentReminder, "Peter Mwakalinga", "peter.mwakalinga@example.com",
            "Palm Grove Estate", failedDate);
        m6.MarkFailed(At(failedDate, 10), "Recipient mail server rejected the message (550).");

        // 7 — SMS that failed at the gateway, was retried and then sent.
        var retryDate = anchor.AddMonths(-2).AddDays(2);
        var m7 = FromTemplate(handoverReminderSms, "Neema Mushi", "+255 713 220 118",
            "Palm Grove Estate", retryDate);
        m7.MarkFailed(At(retryDate, 10), "Gateway timeout while submitting the SMS.");
        m7.Retry(At(retryDate.AddDays(1), 8));
        m7.MarkSent(At(retryDate.AddDays(1), 9));

        // 8 — Maintenance alert on WhatsApp.
        var alertDate = anchor.AddMonths(-2).AddDays(10);
        var m8 = FromTemplate(maintenanceAlert, "Baraka Lyimo", "+255 762 410 907",
            "Riverside Business Park", alertDate);
        m8.MarkSent(At(alertDate, 8));

        // 9 — Manual welcome email without a template.
        var manualDate = anchor.AddMonths(-1).AddDays(4);
        var m9 = NewMessage(
            MessageChannel.Email,
            "Grace Kimaro",
            "grace.kimaro@example.com",
            "Welcome to Riverside Business Park",
            """
            Dear Grace,

            Welcome to the Riverside Business Park community. Your access card is ready for collection at the estate office.

            Kind regards,
            Estate Team
            """,
            null,
            "Riverside Business Park",
            null,
            manualDate);
        m9.MarkSent(At(manualDate, 12));

        // 10 — Manual notice email about festive office hours.
        var noticeDate = anchor.AddMonths(-1).AddDays(12);
        var m10 = NewMessage(
            MessageChannel.Email,
            "Peter Mwakalinga",
            "peter.mwakalinga@example.com",
            "Festive season office hours",
            """
            Dear Peter,

            Please note that the sales office will close at 13:00 on 24 December and reopen on 2 January. Our emergency line remains available throughout.

            Kind regards,
            Customer Care
            """,
            null,
            "Palm Grove Estate",
            null,
            noticeDate);
        m10.MarkSent(At(noticeDate, 15));

        // 11 — Queued instalment SMS scheduled in two days.
        FromTemplate(paymentDueSms, "Joseph Mwita", "+255 786 554 120",
            "Palm Grove Estate", anchor.AddDays(-6), today.AddDays(2));

        // 12 — Failed handover invitation email.
        var fullDate = anchor.AddDays(-20);
        var m12 = FromTemplate(handoverInvite, "Salma Abdallah", "salma.abdallah@example.com",
            "Palm Grove Estate", fullDate);
        m12.MarkFailed(At(fullDate, 9), "Recipient mailbox is full.");

        // 13 — Queued handover reminder SMS scheduled for tomorrow.
        FromTemplate(handoverReminderSms, "Joseph Mwita", "+255 786 554 120",
            "Riverside Business Park", anchor.AddDays(-14), today.AddDays(1));

        // 14 — Cancelled WhatsApp viewing confirmation.
        var cancelledDate = anchor.AddDays(-10);
        var m14 = FromTemplate(viewingConfirmation, "Neema Mushi", "+255 713 220 118",
            "Palm Grove Estate", cancelledDate);
        m14.Cancel(At(cancelledDate.AddDays(1), 12), "Customer asked to reschedule the viewing.");

        // 15 — Queued payment reminder email awaiting dispatch.
        FromTemplate(paymentReminder, "Amina Juma", "amina.juma@example.com",
            "Palm Grove Estate", anchor.AddDays(-6));

        // 16 — Maintenance alert that failed and was later cancelled.
        var m16Date = anchor.AddDays(-3);
        var m16 = FromTemplate(maintenanceAlert, "Peter Mwakalinga", "+255 769 331 408",
            "Palm Grove Estate", m16Date);
        m16.MarkFailed(At(m16Date, 9), "WhatsApp number is not registered.");
        m16.Cancel(At(m16Date.AddDays(1), 15), "Duplicate of the estate notice.");

        // 17 — Queued SMS scheduled later this week.
        FromTemplate(paymentDueSms, "Grace Kimaro", "+255 715 908 332",
            "Riverside Business Park", anchor.AddDays(-1), today.AddDays(3));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedMarketingAsync(CancellationToken ct)
    {
        var anchor = clock.Today;

        DateTimeOffset At(DateOnly date, int hour = 9) =>
            new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        DateOnly DayIn(int monthsOffset, int day)
        {
            var month = anchor.AddMonths(monthsOffset);
            return new DateOnly(month.Year, month.Month,
                Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
        }

        MarketingAudience AddAudience(
            string code,
            string name,
            AudienceSegment segment,
            string? description,
            int estimatedSize,
            bool active,
            int monthsAgo)
        {
            var audience = MarketingAudience.Create(code, name, segment, description, estimatedSize);
            if (!active) audience.SetActive(false);
            var created = At(DayIn(-monthsAgo, 4));
            audience.CreatedAt = created;
            audience.ModifiedAt = created.AddDays(2);
            db.MarketingAudiences.Add(audience);
            return audience;
        }

        var homebuyers = AddAudience("AUD-0001", "Active homebuyers", AudienceSegment.Customers,
            "Verified customers with a signed sale agreement or active payment plan.",
            1240, active: true, monthsAgo: 8);
        var palmLeads = AddAudience("AUD-0002", "Open leads — Palm Grove", AudienceSegment.Leads,
            "Unconverted enquiries and site-visit bookings for Palm Grove Estate.",
            860, active: true, monthsAgo: 7);
        var investors = AddAudience("AUD-0003", "Qualified investors", AudienceSegment.Investors,
            "Investors registered with the fund and invited to capital-raising briefings.",
            180, active: true, monthsAgo: 7);
        var plotOwners = AddAudience("AUD-0004", "Riverside plot owners", AudienceSegment.Owners,
            "Owners of completed plots at Riverside Business Park.",
            210, active: true, monthsAgo: 6);
        var legacyList = AddAudience("AUD-0005", "Legacy newsletter list", AudienceSegment.Mixed,
            "Historic newsletter subscriptions collected before consent records were centralised.",
            3400, active: false, monthsAgo: 9);

        Campaign AddCampaign(
            string number,
            string name,
            CampaignChannel channel,
            CampaignObjective objective,
            Guid? audienceId,
            string owner,
            DateOnly startDate,
            DateOnly endDate,
            decimal budget,
            string? description,
            string? notes,
            DateTimeOffset createdAt)
        {
            var campaign = Campaign.Create(number, name, channel, objective, audienceId, owner,
                startDate, endDate, budget, description, notes);
            campaign.CreatedAt = createdAt;
            db.Campaigns.Add(campaign);
            return campaign;
        }

        var year = anchor.Year;
        string Number(int sequence) => $"CMP-{year:0000}-{sequence:0000}";

        // 1 — Completed: Palm Grove launch open day.
        var c1Start = DayIn(-10, 10);
        var c1End = DayIn(-10, 12);
        var c1 = AddCampaign(Number(1), "Palm Grove launch open day",
            CampaignChannel.Event, CampaignObjective.LeadGeneration, palmLeads.Id, "Zawadi Mwakyusa",
            c1Start, c1End, 18_000_000m,
            "Two-day launch event with guided site tours, model-plot showcases and on-site financing desks.",
            "Partnered with two mortgage providers; 320 qualified site registrations collected.",
            At(c1Start.AddDays(-14)));
        c1.Schedule(At(c1Start.AddDays(-10)));
        c1.Start(At(c1Start));
        c1.RecordResults(320, 48, 186_000_000m, 16_400_000m);
        c1.Complete(At(c1End.AddDays(1)));
        c1.ModifiedAt = c1.CompletedAt;

        // 2 — Completed: social lead-generation burst.
        var c2Start = DayIn(-9, 1);
        var c2End = DayIn(-9, 28);
        var c2 = AddCampaign(Number(2), "Riverside social lead burst",
            CampaignChannel.Social, CampaignObjective.LeadGeneration, palmLeads.Id, "Zawadi Mwakyusa",
            c2Start, c2End, 9_500_000m,
            "Paid social campaign promoting serviced commercial plots with a book-a-visit call to action.",
            "Targeted Dar es Salaam and Arusha business owners; creative refreshed halfway through.",
            At(c2Start.AddDays(-12)));
        c2.Schedule(At(c2Start.AddDays(-9)));
        c2.Start(At(c2Start));
        c2.RecordResults(210, 26, 94_000_000m, 8_900_000m);
        c2.Complete(At(c2End.AddDays(2)));
        c2.ModifiedAt = c2.CompletedAt;

        // 3 — Completed: homebuyer nurture email series.
        var c3Start = DayIn(-8, 5);
        var c3End = DayIn(-7, 20);
        var c3 = AddCampaign(Number(3), "Homebuyer nurture series",
            CampaignChannel.Email, CampaignObjective.Nurture, homebuyers.Id, "Rehema Salum",
            c3Start, c3End, 3_200_000m,
            "Six-part email journey covering payment milestones, construction updates and handover readiness.",
            "Highest engagement from owners in the final construction phase.",
            At(c3Start.AddDays(-10)));
        c3.Schedule(At(c3Start.AddDays(-7)));
        c3.Start(At(c3Start));
        c3.RecordResults(145, 31, 142_500_000m, 2_950_000m);
        c3.Complete(At(c3End.AddDays(2)));
        c3.ModifiedAt = c3.CompletedAt;

        // 4 — Completed: investor briefing evening.
        var c4Start = DayIn(-7, 12);
        var c4End = DayIn(-7, 13);
        var c4 = AddCampaign(Number(4), "Investor briefing evening",
            CampaignChannel.Event, CampaignObjective.Awareness, investors.Id, "Zawadi Mwakyusa",
            c4Start, c4End, 12_000_000m,
            "Evening briefing on the next investment vehicle, yield performance and capital-call schedule.",
            "Eight investor commitments converted within two weeks of the event.",
            At(c4Start.AddDays(-18)));
        c4.Schedule(At(c4Start.AddDays(-14)));
        c4.Start(At(c4Start));
        c4.RecordResults(90, 8, 410_000_000m, 11_300_000m);
        c4.Complete(At(c4End.AddDays(2)));
        c4.ModifiedAt = c4.CompletedAt;

        // 5 — Completed: plot-owner retention WhatsApp campaign.
        var c5Start = DayIn(-6, 10);
        var c5End = DayIn(-6, 30);
        var c5 = AddCampaign(Number(5), "Plot owners retention check-in",
            CampaignChannel.WhatsApp, CampaignObjective.Retention, plotOwners.Id, "Rehema Salum",
            c5Start, c5End, 2_100_000m,
            "WhatsApp check-in with Riverside plot owners offering handover support and referral vouchers.",
            "Referral vouchers drove 22 plot transfers and add-on service sales.",
            At(c5Start.AddDays(-9)));
        c5.Schedule(At(c5Start.AddDays(-6)));
        c5.Start(At(c5Start));
        c5.RecordResults(60, 22, 58_000_000m, 1_850_000m);
        c5.Complete(At(c5End.AddDays(1)));
        c5.ModifiedAt = c5.CompletedAt;

        // 6 — Active: social launch campaign for the next phase.
        var c6Start = DayIn(-3, 1);
        var c6End = DayIn(0, 31);
        var c6 = AddCampaign(Number(6), "Palm Grove phase two launch",
            CampaignChannel.Social, CampaignObjective.Launch, palmLeads.Id, "Zawadi Mwakyusa",
            c6Start, c6End, 14_000_000m,
            "Multi-platform launch of the phase-two plots with drone footage and early-bird pricing.",
            "Creative running on three social platforms; weekly spend review with the agency.",
            At(c6Start.AddDays(-16)));
        c6.Schedule(At(c6Start.AddDays(-12)));
        c6.Start(At(c6Start));
        c6.RecordResults(128, 11, 42_000_000m, 8_400_000m);
        c6.ModifiedAt = At(anchor.AddDays(-2));

        // 7 — Active: customer referral programme.
        var c7Start = DayIn(-2, 15);
        var c7End = DayIn(0, 20);
        var c7 = AddCampaign(Number(7), "Homeowner referral rewards",
            CampaignChannel.Referral, CampaignObjective.LeadGeneration, homebuyers.Id, "Rehema Salum",
            c7Start, c7End, 4_800_000m,
            "Referral reward programme inviting existing homeowners to introduce new buyers.",
            "Reward tiers communicated by email and personal calls from the sales team.",
            At(c7Start.AddDays(-11)));
        c7.Schedule(At(c7Start.AddDays(-8)));
        c7.Start(At(c7Start));
        c7.RecordResults(74, 9, 33_500_000m, 2_350_000m);
        c7.ModifiedAt = At(anchor.AddDays(-1));

        // 8 — Scheduled: investor launch event next month.
        var c8Start = DayIn(1, 10);
        var c8End = c8Start.AddDays(2);
        var c8 = AddCampaign(Number(8), "Investor launch showcase",
            CampaignChannel.Event, CampaignObjective.Launch, investors.Id, "Zawadi Mwakyusa",
            c8Start, c8End, 20_000_000m,
            "Invitation-only showcase for the new investment vehicle with site walk-through and Q&A.",
            "Venue and catering confirmed; invitations to be issued after approval.",
            At(anchor.AddDays(-6)));
        c8.Schedule(At(anchor.AddDays(-3)));
        c8.ModifiedAt = c8.ScheduledAt;

        // 9 — Draft: nurture email for the next intake.
        var c9Start = DayIn(1, 22);
        var c9End = c9Start.AddDays(14);
        var c9 = AddCampaign(Number(9), "New year handover ready series",
            CampaignChannel.Email, CampaignObjective.Nurture, homebuyers.Id, "Rehema Salum",
            c9Start, c9End, 2_600_000m,
            "Email series helping owners prepare documents and utilities for the new-year handover window.",
            "Draft copy awaiting review by customer care.",
            At(anchor.AddDays(-3)));
        c9.ModifiedAt = At(anchor.AddDays(-1));

        // 10 — Cancelled: legacy SMS awareness campaign on a retired list.
        var c10Start = DayIn(-1, 18);
        var c10End = DayIn(-1, 25);
        var c10 = AddCampaign(Number(10), "Legacy newsletter SMS blast",
            CampaignChannel.Sms, CampaignObjective.Awareness, legacyList.Id, "Zawadi Mwakyusa",
            c10Start, c10End, 1_500_000m,
            "Planned SMS announcement for the legacy newsletter list pending a consent refresh.",
            "Cancelled before scheduling because the audience is inactive.",
            At(c10Start.AddDays(-10)));
        c10.Cancel(At(c10Start.AddDays(-4)), "Legacy list has no active consent records.");
        c10.ModifiedAt = c10.CancelledAt;

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedWorkspaceAsync(CancellationToken ct)
    {
        var anchor = clock.Today;
        var year = anchor.Year;

        DateTimeOffset At(DateOnly date, int hour = 8) =>
            new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        DateOnly DayIn(int monthsOffset, int day)
        {
            var month = anchor.AddMonths(monthsOffset);
            return new DateOnly(month.Year, month.Month,
                Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
        }

        WorkspaceProject AddProject(
            string number,
            string name,
            string site,
            string manager,
            DateOnly startDate,
            DateOnly targetEndDate,
            decimal budget,
            string description,
            string notes,
            DateTimeOffset createdAt)
        {
            var project = WorkspaceProject.Create(number, name, site, manager,
                startDate, targetEndDate, budget, description, notes);
            project.CreatedAt = createdAt;
            db.WorkspaceProjects.Add(project);
            return project;
        }

        var p1Start = DayIn(-4, 6);
        var p1 = AddProject($"PRJ-{year:0000}-0001", "Palm Grove Phase 2 Infrastructure",
            "Palm Grove Estate, Dar es Salaam", "Daniel Otieno", p1Start, DayIn(2, 28),
            480_000_000m,
            "Roads, drainage, water reticulation and street lighting for the phase two plots.",
            "Two road crews and one drainage crew working in parallel; weekly progress meeting every Monday.",
            At(p1Start.AddDays(-14)));
        p1.Activate(At(p1Start));
        p1.ModifiedAt = At(anchor.AddDays(-1));

        var p2Start = DayIn(-3, 2);
        var p2 = AddProject($"PRJ-{year:0000}-0002", "Riverside access road and drainage",
            "Riverside Business Park, Arusha", "Daniel Otieno", p2Start, DayIn(1, 15),
            320_000_000m,
            "Upgrade the main access road, install storm culverts and reinstate shoulders.",
            "Traffic diversion in place during culvert installation; coordinate deliveries before 10:00.",
            At(p2Start.AddDays(-11)));
        p2.Activate(At(p2Start));
        p2.ModifiedAt = At(anchor.AddDays(-2));

        var p3Start = DayIn(-7, 1);
        var p3Target = DayIn(-1, 20);
        var p3 = AddProject($"PRJ-{year:0000}-0003", "Palm Grove community clubhouse fit-out",
            "Palm Grove Estate, Dar es Salaam", "Neema Msuya", p3Start, p3Target,
            150_000_000m,
            "Complete interior fit-out, kitchen, meeting rooms and landscaping for the clubhouse.",
            "Handover accepted by the owners association with a three-month defects liability period.",
            At(p3Start.AddDays(-12)));
        p3.Activate(At(p3Start));
        p3.Complete(At(p3Target.AddDays(-2)));
        p3.ModifiedAt = p3.CompletedAt;

        var p4Start = DayIn(1, 5);
        var p4 = AddProject($"PRJ-{year:0000}-0004", "Riverside phase two servicing",
            "Riverside Business Park, Arusha", "Daniel Otieno", p4Start, DayIn(6, 30),
            540_000_000m,
            "Servicing and subdivision works for the next commercial plot release.",
            "Awaiting geotechnical survey sign-off before tender drawings are issued.",
            At(anchor.AddDays(-3)));
        p4.ModifiedAt = At(anchor.AddDays(-3));

        var p5Start = DayIn(-2, 10);
        var p5 = AddProject($"PRJ-{year:0000}-0005", "Palm Grove boundary wall and gatehouse",
            "Palm Grove Estate, Dar es Salaam", "John Mwita", p5Start, DayIn(1, 20),
            96_000_000m,
            "Perimeter boundary wall, gatehouse and visitor access control for the estate.",
            "On hold while the revised access-control specification is approved.",
            At(p5Start.AddDays(-8)));
        p5.Activate(At(p5Start));
        p5.Hold();
        p5.ModifiedAt = At(anchor.AddDays(-5));

        var p6Start = DayIn(2, 1);
        var p6 = AddProject($"PRJ-{year:0000}-0006", "Riverside warehouse shell",
            "Riverside Business Park, Arusha", "John Mwita", p6Start, DayIn(6, 30),
            210_000_000m,
            "Shell and core construction of a 1,200 square metre light-industrial warehouse.",
            "Deferred until the next financial year and the tenant pre-let is confirmed.",
            At(anchor.AddDays(-20)));
        p6.Cancel(At(anchor.AddDays(-10)), "Scope deferred to next financial year.");
        p6.ModifiedAt = p6.CancelledAt;

        ProjectTask AddTask(
            int sequence,
            WorkspaceProject project,
            string title,
            string description,
            string assignee,
            TaskPriority priority,
            DateOnly dueDate,
            DateTimeOffset createdAt)
        {
            var task = ProjectTask.Create(project.Id, $"TSK-{year:0000}-{sequence:0000}",
                title, description, assignee, priority, dueDate);
            task.CreatedAt = createdAt;
            db.ProjectTasks.Add(task);
            return task;
        }

        var t1 = AddTask(1, p1, "Set out phase two plot boundary pegs",
            "Survey and peg all 24 phase-two plots in line with the approved subdivision plan.",
            "John Mwita", TaskPriority.High, anchor.AddDays(-10), At(anchor.AddDays(-30)));
        t1.Start();
        t1.Complete(At(anchor.AddDays(-11)));
        t1.ModifiedAt = t1.CompletedAt;

        var t2 = AddTask(2, p1, "Cast ring beam for block A",
            "Fix reinforcement, inspect and cast the ring beam for the first residential block.",
            "Baraka Mwita", TaskPriority.High, anchor.AddDays(4), At(anchor.AddDays(-12)));
        t2.Start();
        t2.ModifiedAt = At(anchor.AddDays(-1));

        var t3 = AddTask(3, p1, "Procure reinforcement steel for block B",
            "Place the purchase order and confirm delivery dates for high-yield reinforcement bars.",
            "Neema Msuya", TaskPriority.Critical, anchor.AddDays(2), At(anchor.AddDays(-9)));
        t3.Start();
        t3.Block("Supplier delivery delayed by two weeks.");
        t3.ModifiedAt = At(anchor.AddDays(-2));

        var t4 = AddTask(4, p1, "Clear access road for delivery trucks",
            "Grade the haul road and remove stockpiled spoil so concrete trucks can reach block B.",
            "John Mwita", TaskPriority.High, anchor.AddDays(5), At(anchor.AddDays(-4)));
        t4.ModifiedAt = At(anchor.AddDays(-4));

        var t5 = AddTask(5, p2, "Excavate storm drainage trench",
            "Excavate and shore the drainage trench between chainage 0+900 and 1+300.",
            "Joseph Mwakalinga", TaskPriority.High, anchor.AddDays(6), At(anchor.AddDays(-18)));
        t5.Start();
        t5.ModifiedAt = At(anchor.AddDays(-1));

        var t6 = AddTask(6, p2, "Install culvert pipes at chainage 1+200",
            "Bed and lay the precast culvert pipes, then backfill and compact in layers.",
            "Joseph Mwakalinga", TaskPriority.Critical, anchor.AddDays(3), At(anchor.AddDays(-7)));
        t6.ModifiedAt = At(anchor.AddDays(-7));

        var t7 = AddTask(7, p2, "Reinstate road shoulder after trenching",
            "Re-grade and compact the road shoulder and reinstate the gravel wearing course.",
            "Baraka Mwita", TaskPriority.Medium, anchor.AddDays(12), At(anchor.AddDays(-5)));
        t7.ModifiedAt = At(anchor.AddDays(-5));

        var t8 = AddTask(8, p3, "Install clubhouse kitchen cabinets",
            "Deliver and fit the kitchen cabinets, worktops and sink units.",
            "Neema Msuya", TaskPriority.Medium, DayIn(-1, 5), At(DayIn(-2, 1)));
        t8.Start();
        t8.Complete(At(DayIn(-1, 4)));
        t8.ModifiedAt = t8.CompletedAt;

        var t9 = AddTask(9, p3, "Commission borehole pump and tank",
            "Test the borehole pump, disinfect the tank and commission the booster set.",
            "John Mwita", TaskPriority.High, DayIn(-1, 12), At(DayIn(-2, 8)));
        t9.Start();
        t9.Complete(At(DayIn(-1, 10)));
        t9.ModifiedAt = t9.CompletedAt;

        var t10 = AddTask(10, p4, "Review geotechnical survey report",
            "Review the soil investigation report and confirm foundation assumptions for the plots.",
            "Daniel Otieno", TaskPriority.High, anchor.AddDays(10), At(anchor.AddDays(-3)));
        t10.ModifiedAt = At(anchor.AddDays(-3));

        var t11 = AddTask(11, p4, "Prepare tender drawings for phase two roads",
            "Produce tender drawings and a bill of quantities for the internal road network.",
            "Joseph Mwakalinga", TaskPriority.Medium, anchor.AddDays(18), At(anchor.AddDays(-3)));
        t11.ModifiedAt = At(anchor.AddDays(-3));

        var t12 = AddTask(12, p5, "Excavate gatehouse foundations",
            "Set out and excavate the gatehouse strip footings once the revised design is approved.",
            "John Mwita", TaskPriority.High, anchor.AddDays(15), At(anchor.AddDays(-6)));
        t12.ModifiedAt = At(anchor.AddDays(-6));

        var t13 = AddTask(13, p1, "Snag walk with clerk of works",
            "Walk phase two completed works with the clerk of works and log any defects.",
            "Baraka Mwita", TaskPriority.Medium, anchor.AddDays(7), At(anchor.AddDays(-2)));
        t13.ModifiedAt = At(anchor.AddDays(-2));

        var t14 = AddTask(14, p2, "Update site safety signage",
            "Replace damaged warning signs and add the new pedestrian diversion signage.",
            "Joseph Mwakalinga", TaskPriority.Low, anchor.AddDays(-2), At(anchor.AddDays(-8)));
        t14.Start();
        t14.Complete(At(anchor.AddDays(-3)));
        t14.ModifiedAt = t14.CompletedAt;

        Snag AddSnag(
            int sequence,
            WorkspaceProject project,
            string title,
            string description,
            string location,
            string raisedBy,
            string assignee,
            SnagSeverity severity,
            DateOnly raisedDate,
            DateOnly dueDate,
            DateTimeOffset createdAt)
        {
            var snag = Snag.Create(project.Id, $"SNG-{year:0000}-{sequence:0000}",
                title, description, location, raisedBy, assignee, severity, raisedDate, dueDate);
            snag.CreatedAt = createdAt;
            db.Snags.Add(snag);
            return snag;
        }

        var s1 = AddSnag(1, p1, "Hairline crack in block A column",
            "A hairline vertical crack was observed on the north face of column C4.",
            "Block A, grid C4", "Baraka Mwita", "John Mwita", SnagSeverity.High,
            anchor.AddDays(-8), anchor.AddDays(4), At(anchor.AddDays(-8)));
        s1.Start();
        s1.ModifiedAt = At(anchor.AddDays(-2));

        var s2 = AddSnag(2, p1, "Missing manhole cover at plot 14",
            "The drainage manhole at plot 14 is open and needs a heavy-duty cover.",
            "Plot 14 access lane", "Baraka Mwita", "Joseph Mwakalinga", SnagSeverity.Critical,
            anchor.AddDays(-3), anchor.AddDays(1), At(anchor.AddDays(-3)));
        s2.ModifiedAt = At(anchor.AddDays(-3));

        var s3 = AddSnag(3, p1, "Uneven paving outside show house",
            "Three paving slabs outside the show house are rocking and need re-bedding.",
            "Show house entrance", "Neema Msuya", "John Mwita", SnagSeverity.Low,
            anchor.AddDays(-6), anchor.AddDays(10), At(anchor.AddDays(-6)));
        s3.ModifiedAt = At(anchor.AddDays(-6));

        var s4 = AddSnag(4, p2, "Storm culvert misaligned at chainage 1+150",
            "The second culvert section is offset from the design centreline by 150 millimetres.",
            "Chainage 1+150", "Daniel Otieno", "Joseph Mwakalinga", SnagSeverity.High,
            anchor.AddDays(-5), anchor.AddDays(2), At(anchor.AddDays(-5)));
        s4.ModifiedAt = At(anchor.AddDays(-5));

        var s5 = AddSnag(5, p2, "Guard rail post loose at site entrance",
            "The second guard rail post at the site entrance is not anchored into the concrete base.",
            "Site entrance", "Baraka Mwita", "Joseph Mwakalinga", SnagSeverity.Medium,
            anchor.AddDays(-4), anchor.AddDays(6), At(anchor.AddDays(-4)));
        s5.ModifiedAt = At(anchor.AddDays(-4));

        var s6 = AddSnag(6, p1, "Block A window seal leaking",
            "Water ingress was observed at the first-floor window seal during heavy rain.",
            "Block A, first floor", "Neema Msuya", "John Mwita", SnagSeverity.Medium,
            anchor.AddDays(-16), anchor.AddDays(-6), At(anchor.AddDays(-16)));
        s6.Start();
        s6.Resolve(At(anchor.AddDays(-7)), "Sealant replaced and tested during heavy rain.");
        s6.ModifiedAt = s6.ResolvedAt;

        var s7 = AddSnag(7, p1, "Defective door lock at block B store",
            "The storeroom door lock does not latch correctly and needs replacement.",
            "Block B store", "Baraka Mwita", "John Mwita", SnagSeverity.Low,
            anchor.AddDays(-20), anchor.AddDays(-12), At(anchor.AddDays(-20)));
        s7.Start();
        s7.Resolve(At(anchor.AddDays(-13)), "Lock cylinder replaced and latch adjusted.");
        s7.Close(At(anchor.AddDays(-11)));
        s7.ModifiedAt = s7.ClosedAt;

        var s8 = AddSnag(8, p3, "Kitchen cabinet hinge misaligned",
            "The corner cabinet hinge requires adjustment so the door closes flush.",
            "Clubhouse kitchen", "Neema Msuya", "John Mwita", SnagSeverity.Low,
            DayIn(-2, 4), DayIn(-2, 12), At(DayIn(-2, 4)));
        s8.Start();
        s8.Resolve(At(DayIn(-2, 8)), "Hinge adjusted and door aligned.");
        s8.Close(At(DayIn(-2, 10)));
        s8.ModifiedAt = s8.ClosedAt;

        var s9 = AddSnag(9, p3, "Water pump pressure below specification",
            "The booster pump delivers 2.8 bar against a specified 3.5 bar.",
            "Clubhouse pump room", "Daniel Otieno", "Joseph Mwakalinga", SnagSeverity.High,
            DayIn(-1, 15), DayIn(-1, 25), At(DayIn(-1, 15)));
        s9.Start();
        s9.Resolve(At(DayIn(-1, 22)), "Pressure regulator recalibrated and flow tested at 3.6 bar.");
        s9.ModifiedAt = s9.ResolvedAt;

        var s10 = AddSnag(10, p2, "Erosion along trench edge near gate",
            "Runoff is eroding the trench edge near the gate; sandbags and a temporary berm are needed.",
            "Main gate, trench edge", "Baraka Mwita", "Joseph Mwakalinga", SnagSeverity.Medium,
            anchor.AddDays(-2), anchor.AddDays(3), At(anchor.AddDays(-2)));
        s10.Start();
        s10.ModifiedAt = At(anchor.AddDays(-1));

        var s11 = AddSnag(11, p5, "Gatehouse trench shoring incomplete",
            "Shoring boards are missing on the north side of the gatehouse footing trench.",
            "Gatehouse footing", "Daniel Otieno", "John Mwita", SnagSeverity.High,
            anchor.AddDays(-7), anchor.AddDays(4), At(anchor.AddDays(-7)));
        s11.ModifiedAt = At(anchor.AddDays(-7));

        var s12 = AddSnag(12, p3, "Clubhouse signage spelling error",
            "The reception direction sign spells 'reception' as 'recption'.",
            "Clubhouse reception", "Neema Msuya", "Baraka Mwita", SnagSeverity.Low,
            DayIn(-1, 18), DayIn(-1, 22), At(DayIn(-1, 18)));
        s12.Start();
        s12.Resolve(At(DayIn(-1, 20)), "Sign replaced with the corrected spelling.");
        s12.Close(At(DayIn(-1, 21)));
        s12.ModifiedAt = s12.ClosedAt;

        SiteDiary AddDiary(
            int sequence,
            WorkspaceProject project,
            DateOnly entryDate,
            DiaryWeather weather,
            int workforceCount,
            string workDone,
            string? issues,
            string author)
        {
            var diary = SiteDiary.Create(project.Id, $"SD-{year:0000}-{sequence:0000}",
                entryDate, weather, workforceCount, workDone, issues, author);
            diary.CreatedAt = At(entryDate, 17);
            diary.ModifiedAt = diary.CreatedAt;
            db.SiteDiaries.Add(diary);
            return diary;
        }

        AddDiary(1, p1, anchor.AddDays(-1), DiaryWeather.Sunny, 34,
            "Poured ring beam concrete for block A and stripped formwork from the first two bays.",
            null, "Baraka Mwita");
        AddDiary(2, p1, anchor.AddDays(-4), DiaryWeather.Cloudy, 28,
            "Fixed ring beam reinforcement for block A and continued peg setting for the remaining plots.",
            "Concrete pump arrived one hour late due to traffic on the access road.", "Baraka Mwita");
        AddDiary(3, p1, anchor.AddDays(-11), DiaryWeather.Rainy, 12,
            "Completed boundary pegs for plots 15 to 24 and covered cement bags before the afternoon rain.",
            "Heavy afternoon rain stopped external works after 15:00.", "John Mwita");
        AddDiary(4, p1, anchor.AddDays(-19), DiaryWeather.Sunny, 31,
            "Excavated block A strip footings and started blinding concrete for the first residential block.",
            null, "Baraka Mwita");
        AddDiary(5, p2, anchor.AddDays(-2), DiaryWeather.Sunny, 22,
            "Continued drainage trench excavation to chainage 1+280 and installed dewatering pumps.",
            "Services duct crossing encountered at chainage 1+240; hand excavation required.", "Joseph Mwakalinga");
        AddDiary(6, p2, anchor.AddDays(-9), DiaryWeather.Windy, 18,
            "Set out culvert positions and delivered precast pipes to site.",
            "Dust blowing across the access road; water bowser used for dust suppression.", "Joseph Mwakalinga");
        AddDiary(7, p3, DayIn(-1, 18), DiaryWeather.Sunny, 16,
            "Completed kitchen cabinet installation and touched up paint in the meeting rooms.",
            null, "Neema Msuya");
        AddDiary(8, p3, DayIn(-2, 12), DiaryWeather.Cloudy, 19,
            "Commissioned the borehole pump and tested the water tank booster set.",
            "Pump pressure initially below specification; resolved after regulator calibration.", "Daniel Otieno");

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedHelpDeskAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var anchor = clock.Today;
        var year = anchor.Year;

        DateTimeOffset At(DateOnly date, int hour = 9) =>
            new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        SupportTicket AddTicket(
            int sequence,
            string subject,
            string description,
            string category,
            TicketPriority priority,
            TicketChannel channel,
            string requesterName,
            string requesterEmail,
            string? assignee,
            DateTimeOffset createdAt)
        {
            var ticket = SupportTicket.Create(
                $"TKT-{year:0000}-{sequence:0000}",
                subject, description, category, priority, channel,
                requesterName, requesterEmail, assignee, createdAt);
            ticket.CreatedAt = createdAt;
            ticket.ModifiedAt = createdAt;
            db.SupportTickets.Add(ticket);
            return ticket;
        }

        // Six open tickets: 2 New, 3 InProgress and 1 Pending. The first is the single
        // open response breach (High priority created 12 hours ago and not yet answered);
        // the rest remain comfortably inside both response and resolution targets.
        var t1Created = now.AddHours(-12);
        AddTicket(1, "Gate access card not working at the main entrance",
            "My resident access card is rejected at the main gate since yesterday evening. Security has to open the barrier manually each time I arrive or leave.",
            "Security", TicketPriority.High, TicketChannel.Phone,
            "Amina Hassan", "amina.hassan@example.com", null, t1Created);

        var t2Created = now.AddHours(-3);
        AddTicket(2, "Request for a copy of the estate service charge policy",
            "Please send me the current service charge policy document and the schedule of charges for the current financial year.",
            "Billing", TicketPriority.Low, TicketChannel.Portal,
            "Peter Mwita", "peter.mwita@example.com", null, t2Created);

        var t3Created = now.AddHours(-26);
        var t3 = AddTicket(3, "Water leakage under the kitchen sink after pump servicing",
            "There is a steady drip under the kitchen sink since the booster pump was serviced. A bucket is catching the water but the cabinet floor is getting wet.",
            "Maintenance", TicketPriority.Medium, TicketChannel.Email,
            "Grace Kimaro", "grace.kimaro@example.com", "Neema Kessy", t3Created);
        t3.Start(t3Created.AddHours(2));
        t3.ModifiedAt = t3.FirstRespondedAt;

        var t4Created = now.AddHours(-4);
        var t4 = AddTicket(4, "Lift stuck between ground and first floor at Block C",
            "The passenger lift at Block C stopped between the ground and first floor with two residents inside. The maintenance contractor has been called and the passengers were assisted out safely.",
            "Facilities", TicketPriority.Critical, TicketChannel.Phone,
            "Joseph Massawe", "joseph.massawe@example.com", "Neema Kessy", t4Created);
        t4.Start(t4Created.AddHours(1));
        t4.ModifiedAt = t4.FirstRespondedAt;

        var t5Created = now.AddHours(-30);
        var t5 = AddTicket(5, "Streetlight flickering along Palm Grove Avenue",
            "Two streetlights near plot 18 are flickering throughout the night. They are still working but the strobing is disturbing nearby bedrooms.",
            "Maintenance", TicketPriority.Low, TicketChannel.Portal,
            "Neema Mushi", "neema.mushi@example.com", "Baraka Mwita", t5Created);
        t5.Start(t5Created.AddHours(3));
        t5.ModifiedAt = t5.FirstRespondedAt;

        var t6Created = now.AddHours(-10);
        var t6 = AddTicket(6, "Clubhouse borehole pump tripping after heavy rain",
            "The clubhouse borehole pump trips shortly after start-up following the heavy rain last night. The contractor has inspected the control panel and suspects the motor windings.",
            "Maintenance", TicketPriority.High, TicketChannel.WalkIn,
            "Daniel Otieno", "daniel.otieno@example.com", "Neema Kessy", t6Created);
        t6.Start(t6Created.AddHours(1));
        t6.Pend("Waiting for the contractor to confirm replacement motor warranty cover.");
        t6.ModifiedAt = t6Created.AddHours(4);

        // Five resolved or closed tickets: four met the resolution target and one
        // breached it. Four carry CSAT feedback (5, 4, 2 and 5); the breached ticket
        // remains eligible so feedback can be recorded from the UI.
        var t7Created = At(anchor.AddDays(-6), 10);
        var t7 = AddTicket(7, "Clubhouse booking invoice shows the wrong hourly rate",
            "I was invoiced at the non-resident rate for a residents' association meeting. Please correct the invoice and confirm the balance.",
            "Billing", TicketPriority.Medium, TicketChannel.Email,
            "Grace Kimaro", "grace.kimaro@example.com", "Neema Kessy", t7Created);
        t7.Start(t7Created.AddHours(1));
        t7.Resolve(t7Created.AddHours(8),
            "Booking record confirmed the resident rate and a corrected invoice was reissued with the balance adjusted.");
        t7.ModifiedAt = t7.ResolvedAt;

        var t8Created = At(anchor.AddDays(-11), 11);
        var t8 = AddTicket(8, "Resident portal does not list my second parking bay",
            "My account only shows one of the two parking bays allocated to my unit. The second bay is used by my spouse and needs to appear on the portal.",
            "Portal", TicketPriority.Low, TicketChannel.Portal,
            "Peter Mwita", "peter.mwita@example.com", "Baraka Mwita", t8Created);
        t8.Start(t8Created.AddHours(2));
        t8.Resolve(t8Created.AddHours(20),
            "Updated the parking allocation register and linked the second bay to the resident portal profile.");
        t8.ModifiedAt = t8.ResolvedAt;

        var t9Created = At(anchor.AddDays(-16), 9);
        var t9 = AddTicket(9, "Noisy construction work before 07:00 near block D",
            "Contractors started using a concrete cutter at 06:15 this morning next to block D, well before the permitted working hours.",
            "Facilities", TicketPriority.High, TicketChannel.Phone,
            "Salma Mkwawa", "salma.mkwawa@example.com", "Neema Kessy", t9Created);
        t9.Start(t9Created.AddMinutes(30));
        t9.Resolve(t9Created.AddHours(5),
            "Site manager instructed to delay all powered equipment until 07:00 and the contractor acknowledged the estate working-hours rule.");
        t9.Close(t9Created.AddHours(28));
        t9.ModifiedAt = t9.ClosedAt;

        var t10Created = At(anchor.AddDays(-22), 14);
        var t10 = AddTicket(10, "Burst pipe flooding the Block B parking bay",
            "A water pipe has burst near the Block B parking bay and water is spreading quickly across the parking surface.",
            "Maintenance", TicketPriority.Critical, TicketChannel.Email,
            "Joseph Massawe", "joseph.massawe@example.com", "Neema Kessy", t10Created);
        t10.Start(t10Created.AddMinutes(20));
        t10.Resolve(t10Created.AddHours(3),
            "Isolated the burst section, repaired the joint and reopened the parking bay after clearing the standing water.");
        t10.Close(t10Created.AddHours(20));
        t10.ModifiedAt = t10.ClosedAt;

        var t11Created = At(anchor.AddDays(-27), 10);
        var t11 = AddTicket(11, "Car park barrier stuck in the raised position",
            "The vehicle barrier at the visitors' car park has been stuck open since yesterday evening. Residents are concerned about unauthorised parking overnight.",
            "Security", TicketPriority.Medium, TicketChannel.WalkIn,
            "Daniel Otieno", "daniel.otieno@example.com", "Baraka Mwita", t11Created);
        t11.Start(t11Created.AddHours(2));
        t11.Resolve(t11Created.AddHours(96),
            "Replaced the barrier motor control board and restored normal operation after the spare part arrived from the supplier.");
        t11.Close(t11Created.AddHours(120));
        t11.ModifiedAt = t11.ClosedAt;

        var t12Created = At(anchor.AddDays(-9), 8);
        var t12 = AddTicket(12, "Request to trim trees along the estate boundary",
            "The branches of two trees along the eastern boundary are overhanging the service road and should be trimmed during the next landscaping visit.",
            "Landscaping", TicketPriority.Low, TicketChannel.Email,
            "John Mwita", "john.mwita@example.com", null, t12Created);
        t12.Cancel(t12Created.AddHours(2), "Duplicate of an existing estate maintenance ticket.");
        t12.ModifiedAt = t12.CancelledAt;

        void AddCsat(SupportTicket ticket, int rating, string comment, string submittedBy,
            DateTimeOffset submittedAt)
        {
            var response = CsatResponse.Record(ticket, rating, comment, submittedBy, submittedAt);
            response.CreatedAt = submittedAt;
            response.ModifiedAt = submittedAt;
            db.CsatResponses.Add(response);
        }

        AddCsat(t7, 5, "Booked and confirmed within a day. The corrected invoice arrived the same afternoon.",
            "Grace Kimaro", t7.ResolvedAt!.Value.AddHours(6));
        AddCsat(t8, 4, "Resolved correctly; I would have liked a quicker first reply.",
            "Peter Mwita", t8.ResolvedAt!.Value.AddHours(10));
        AddCsat(t9, 2, "The noise stopped, but it took two follow-up calls to get an update.",
            "Salma Mkwawa", t9.ClosedAt!.Value.AddHours(8));
        AddCsat(t10, 5, "The team arrived quickly and fixed the leak the same evening.",
            "Joseph Massawe", t10.ClosedAt!.Value.AddHours(12));

        KnowledgeArticle AddArticle(
            int sequence,
            string title,
            string category,
            string? summary,
            string content,
            string? tags,
            string? author,
            DateTimeOffset createdAt,
            ArticleStatus status,
            DateTimeOffset? publishedAt = null,
            DateTimeOffset? archivedAt = null)
        {
            var article = KnowledgeArticle.Create(
                $"KB-{year:0000}-{sequence:0000}",
                title, category, summary, content, tags, author);
            article.CreatedAt = createdAt;
            article.ModifiedAt = createdAt;
            if (status is ArticleStatus.Published or ArticleStatus.Archived)
                article.Publish(publishedAt ?? createdAt.AddHours(2));
            if (status == ArticleStatus.Archived)
                article.Archive(archivedAt ?? article.PublishedAt!.Value.AddDays(14));
            article.ModifiedAt = status switch
            {
                ArticleStatus.Published => article.PublishedAt,
                ArticleStatus.Archived => article.ArchivedAt,
                _ => article.CreatedAt
            };
            db.KnowledgeArticles.Add(article);
            return article;
        }

        // Eight articles: 4 Published, 2 Draft and 2 Archived.
        AddArticle(1, "How to report a water leak in your unit", "Maintenance",
            "Steps residents should follow when they spot a leak, including how to isolate the supply and what details to include in a ticket.",
            "If you notice a leak inside your unit, first turn off the nearest isolation valve. This is usually located under the kitchen sink or next to the water heater.\n\nOnce the flow has stopped, raise a ticket through the resident portal or call the help desk. Include your block and unit number, the exact location of the leak, and whether water is reaching electrical fittings.\n\nKeep clear of standing water near sockets and do not attempt repairs to shared pipework yourself. The maintenance team will confirm an appointment and record the resolution against your ticket.",
            "water, leak, maintenance, resident", "Neema Kessy",
            At(anchor.AddDays(-40), 9), ArticleStatus.Published, At(anchor.AddDays(-39), 10));

        AddArticle(2, "Understanding your service charge statement", "Billing",
            "A plain-language guide to the sections of the estate service charge statement and the dates that matter.",
            "Your service charge statement is issued every quarter and covers security, landscaping, waste collection, common-area cleaning and planned maintenance.\n\nEach line shows the budgeted amount for the period and any adjustment carried over from the previous quarter. Payments are due within 21 days of the statement date.\n\nIf a line item looks unfamiliar, open a billing ticket and quote the statement reference. The finance desk will explain the charge or correct the statement where needed.",
            "billing, service charge, statement", "Neema Kessy",
            At(anchor.AddDays(-30), 9), ArticleStatus.Published, At(anchor.AddDays(-28), 11));

        AddArticle(3, "Booking the estate clubhouse for private events", "Amenities",
            "How residents reserve the clubhouse, the current hourly rates and the house rules for events.",
            "Residents can reserve the clubhouse for private events by submitting a booking request through the help desk at least seven days in advance.\n\nInclude the event date, start and finish times, expected guest count and any catering requirements. The residents' rate applies to bookings made by an owner or tenant with an active account.\n\nBookings finish by 22:30 and amplified music must be switched off by 22:00. A refundable cleaning deposit is added to the invoice and released after the post-event inspection.",
            "clubhouse, booking, amenities, events", "Neema Kessy",
            At(anchor.AddDays(-18), 9), ArticleStatus.Published, At(anchor.AddDays(-17), 15));

        AddArticle(4, "Handover checklist for new plot owners", "Handover",
            "What to check and bring to your plot handover appointment so the certificate can be signed the same day.",
            "Before your handover appointment, confirm that the final instalment has cleared and that your identification matches the sale contract.\n\nDuring the inspection, check the boundary pegs, access gate, water meter and electricity connection point against the site plan. Note any defects on the handover checklist and photograph them before signing.\n\nThe handover certificate is issued once the checklist is agreed. Keep a copy together with your title documents and any utility account numbers provided on the day.",
            "handover, plot, checklist, documents", "Neema Kessy",
            At(anchor.AddDays(-10), 9), ArticleStatus.Published, At(anchor.AddDays(-9), 12));

        AddArticle(5, "Resetting your resident portal password", "Portal",
            "Draft guide covering the portal password reset flow and common sign-in issues.",
            "Open the resident portal sign-in page and select the forgotten password link. Enter the email address registered with the estate office and a reset code will be sent to that address.\n\nThe reset code is valid for 30 minutes. Choose a password with at least eight characters and avoid reusing the password from your personal email account.\n\nIf the email does not arrive, check the spam folder and confirm with the help desk that your preferred address is on file.",
            "portal, password, sign-in", "Neema Kessy",
            At(anchor.AddDays(-5), 10), ArticleStatus.Draft);

        AddArticle(6, "Seasonal garden irrigation guidelines", "Landscaping",
            "Draft guidance for residents on watering schedules during the dry season and reporting irrigation faults.",
            "During the dry season, established gardens should be watered early in the morning or after sunset to reduce evaporation.\n\nResidents with shared irrigation lines should follow the estate watering calendar, which rotates zones between 05:00 and 07:00. Hand watering of pots and young trees is permitted outside these hours.\n\nReport broken sprinklers or leaking valves through the help desk so the landscaping team can add them to the weekly repair run.",
            "landscaping, garden, irrigation", "Baraka Mwita",
            At(anchor.AddDays(-2), 11), ArticleStatus.Draft);

        AddArticle(7, "Old visitor parking permit process", "Security",
            "Retired process for paper visitor parking permits, superseded by the resident portal visitor register.",
            "Visitor parking permits were previously issued as paper slips at the security gate. Residents had to collect a permit book from the estate office each month.\n\nThis process has been replaced. Visitors are now registered through the resident portal visitor register, which notifies the gatehouse automatically.\n\nThis article is retained for reference only and must not be used when briefing new security staff.",
            "security, parking, visitor, retired", "Neema Kessy",
            At(anchor.AddDays(-60), 9), ArticleStatus.Archived,
            At(anchor.AddDays(-59), 10), At(anchor.AddDays(-15), 16));

        AddArticle(8, "2025 festive season waste collection schedule", "Waste",
            "Archived waste collection timetable for the 2025 festive period.",
            "Waste collection operated on a revised timetable during the 2025 festive season, with no collections on public holidays and a double collection on the following Saturday.\n\nResidents were asked to place bins at the collection point by 06:30 and to keep recyclables separate from general waste.\n\nThe normal weekday schedule resumed at the start of January. This timetable no longer applies.",
            "waste, collection, schedule, archived", "Baraka Mwita",
            At(anchor.AddDays(-90), 9), ArticleStatus.Archived,
            At(anchor.AddDays(-88), 10), At(anchor.AddDays(-20), 14));

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedReportsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var anchor = clock.Today;
        var year = anchor.Year;

        DateTimeOffset At(DateOnly date, int hour = 9) =>
            new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        KpiDefinition AddKpi(
            int sequence,
            string name,
            string category,
            string? description,
            string metric,
            TargetDirection direction,
            decimal? target,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var kpi = KpiDefinition.Create($"KPI-{year:0000}-{sequence:0000}", name, category,
                description, metric, direction, target);
            kpi.CreatedAt = createdAt;
            kpi.ModifiedAt = createdAt;
            if (archivedAt.HasValue)
            {
                kpi.Archive(archivedAt.Value);
                kpi.ModifiedAt = archivedAt.Value;
            }
            db.ReportKpis.Add(kpi);
            return kpi;
        }

        SavedReportView AddView(
            int sequence,
            string name,
            string? description,
            string dataset,
            string owner,
            bool isShared,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var view = SavedReportView.Create($"RPT-{year:0000}-{sequence:0000}", name, description,
                dataset, owner, isShared);
            view.CreatedAt = createdAt;
            view.ModifiedAt = createdAt;
            if (archivedAt.HasValue)
            {
                view.Archive(archivedAt.Value);
                view.ModifiedAt = archivedAt.Value;
            }
            db.SavedReportViews.Add(view);
            return view;
        }

        ReportSchedule AddSchedule(
            int sequence,
            string name,
            string dataset,
            ExportFormat format,
            ScheduleFrequency frequency,
            string recipients,
            DateTimeOffset createdAt,
            DateTimeOffset? nextRunAt,
            bool paused = false)
        {
            var schedule = ReportSchedule.Create($"EXP-{year:0000}-{sequence:0000}", name, dataset,
                format, frequency, recipients, createdAt);
            schedule.CreatedAt = createdAt;
            schedule.ModifiedAt = createdAt;
            schedule.NextRunAt = nextRunAt;
            if (paused) schedule.Pause();
            db.ReportSchedules.Add(schedule);
            return schedule;
        }

        DateTimeOffset CurrentRun(int slot) =>
            At(anchor.AddDays(-Math.Min(slot, anchor.Day - 1)), 9 - slot);

        DateTimeOffset PreviousRun(int slot) =>
            new(anchor.AddMonths(-1).ToDateTime(new TimeOnly(5 - slot, 0)), TimeSpan.Zero);

        void AddRun(ReportSchedule schedule, int rowCount, DateTimeOffset runAt)
        {
            var run = ReportRun.Capture(schedule, rowCount, runAt, "Scheduler");
            run.CreatedAt = runAt;
            run.ModifiedAt = runAt;
            db.ReportRuns.Add(run);
        }

        // Ten KPIs: eight active (five on track, three off track) and two archived.
        AddKpi(1, "Contracted sales value", "Sales",
            "Value of active sale contracts across all developments.",
            "sales.contract_value", TargetDirection.HigherIsBetter, 300000m,
            At(anchor.AddDays(-120), 9));
        AddKpi(2, "Collections outstanding", "Finance",
            "Unpaid balance across all contract instalments.",
            "sales.collections_outstanding", TargetDirection.LowerIsBetter, 250000m,
            At(anchor.AddDays(-118), 9));
        AddKpi(3, "Plots sold", "Sales",
            "Plots marked as sold across active developments.",
            "properties.plots_sold", TargetDirection.HigherIsBetter, 4m,
            At(anchor.AddDays(-115), 9));
        AddKpi(4, "CSAT average", "Customer",
            "Average customer satisfaction rating from resolved tickets.",
            "helpdesk.csat_average", TargetDirection.HigherIsBetter, 4.0m,
            At(anchor.AddDays(-112), 9));
        AddKpi(5, "Attributed campaign revenue", "Marketing",
            "Attributed revenue across all marketing campaigns.",
            "marketing.attributed_revenue", TargetDirection.HigherIsBetter, 900000000m,
            At(anchor.AddDays(-110), 9));
        AddKpi(6, "Overdue collections", "Finance",
            "Instalment balance that is past its due date.",
            "sales.collections_overdue", TargetDirection.LowerIsBetter, 10000m,
            At(anchor.AddDays(-108), 9));
        AddKpi(7, "Open tickets", "Customer",
            "Tickets that are new, in progress or pending.",
            "helpdesk.open_tickets", TargetDirection.LowerIsBetter, 5m,
            At(anchor.AddDays(-106), 9));
        AddKpi(8, "SLA compliance rate", "Customer",
            "Share of responded or resolved tickets that met the resolution target.",
            "helpdesk.sla_compliance", TargetDirection.HigherIsBetter, 90m,
            At(anchor.AddDays(-104), 9));
        AddKpi(9, "Active projects", "Operations",
            "Projects currently in flight across the estate.",
            "workspace.active_projects", TargetDirection.HigherIsBetter, 3m,
            At(anchor.AddDays(-100), 9), At(anchor.AddDays(-20), 15));
        AddKpi(10, "Active headcount", "People",
            "Employees in active status.",
            "hr.headcount", TargetDirection.HigherIsBetter, 12m,
            At(anchor.AddDays(-98), 9), At(anchor.AddDays(-18), 15));

        // Six saved views: four active (three shared) and two archived (one shared).
        AddView(1, "Sales contracts",
            "All active sale contracts with customer, development, status and value.",
            "sales-contracts", "Rehama Mwangi", true, At(anchor.AddDays(-80), 9));
        AddView(2, "Collections ageing watchlist",
            "Instalment balances ordered by due date so overdue debt is chased first.",
            "collections-ageing", "Grace Kimaro", true, At(anchor.AddDays(-74), 9));
        AddView(3, "Open help desk SLA",
            "Open support tickets with priority, ownership and SLA state.",
            "helpdesk-sla", "Neema Kessy", false, At(anchor.AddDays(-68), 9));
        AddView(4, "Campaign performance summary",
            "Campaign budgets, spend, leads and attributed revenue.",
            "marketing-performance", "Zawadi Mwakyusa", true, At(anchor.AddDays(-62), 9));
        AddView(5, "Asset register extract",
            "Fixed-asset register with location, custodian and purchase cost.",
            "asset-register", "Juma Mwakalinga", true, At(anchor.AddDays(-50), 9),
            At(anchor.AddDays(-12), 15));
        AddView(6, "Workspace delivery tracker",
            "Project delivery status with open task and snag counts.",
            "workspace-delivery", "Baraka Mwita", false, At(anchor.AddDays(-44), 9),
            At(anchor.AddDays(-9), 15));

        // Four schedules: three active and one paused.
        var s1 = AddSchedule(1, "Daily SLA breach digest", "helpdesk-sla", ExportFormat.Csv,
            ScheduleFrequency.Daily, "neema.kessy@rems.local, daniel.otieno@rems.local",
            At(anchor.AddDays(-45), 9), now.AddDays(1));
        var s2 = AddSchedule(2, "Weekly collections ageing", "collections-ageing", ExportFormat.Excel,
            ScheduleFrequency.Weekly, "grace.kimaro@rems.local, finance@rems.local",
            At(anchor.AddDays(-60), 9), now.AddDays(3));
        var s3 = AddSchedule(3, "Monthly board pack extract", "sales-contracts", ExportFormat.Excel,
            ScheduleFrequency.Monthly, "board@rems.local, sofia.mwangi@rems.local",
            At(anchor.AddDays(-90), 9), now.AddMonths(1));
        var s4 = AddSchedule(4, "Paused campaign review", "marketing-performance", ExportFormat.Csv,
            ScheduleFrequency.Weekly, "zawadi.mwakyusa@rems.local",
            At(anchor.AddDays(-30), 9), null, paused: true);

        // Nine runs: seven in the current month and two in the previous month.
        AddRun(s1, 12, CurrentRun(0));
        AddRun(s1, 12, CurrentRun(1));
        AddRun(s1, 11, CurrentRun(2));
        AddRun(s1, 11, CurrentRun(3));
        AddRun(s2, 54, CurrentRun(4));
        AddRun(s3, 3, CurrentRun(5));
        AddRun(s4, 10, CurrentRun(6));
        AddRun(s2, 52, PreviousRun(0));
        AddRun(s3, 2, PreviousRun(1));

        s1.LastRunAt = CurrentRun(0);
        s2.LastRunAt = CurrentRun(4);
        s3.LastRunAt = CurrentRun(5);
        s4.LastRunAt = CurrentRun(6);

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSettingsAsync(CancellationToken ct)
    {
        DateTimeOffset At(int daysAgo, int hour = 9) =>
            new(clock.Today.AddDays(-daysAgo).ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        void AddLookup(
            string module,
            string code,
            string name,
            string? description,
            (string Code, string Label, bool Active)[] options,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var set = LookupSet.Create(code, name, description, module);
            set.CreatedAt = createdAt;
            set.ModifiedAt = createdAt;
            var sort = 1;
            foreach (var option in options)
                set.AddOption(option.Code, option.Label, sort++, option.Active);
            if (archivedAt.HasValue)
            {
                set.Archive(archivedAt.Value);
                set.ModifiedAt = archivedAt.Value;
            }
            db.LookupSets.Add(set);
        }

        void AddSequence(
            string module,
            string code,
            string name,
            string? description,
            string pattern,
            int nextNumber,
            NumberResetPolicy resetPolicy,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var sequence = NumberSequence.Create(code, name, description, module, pattern, nextNumber, resetPolicy);
            sequence.CreatedAt = createdAt;
            sequence.ModifiedAt = createdAt;
            if (archivedAt.HasValue)
            {
                sequence.Archive(archivedAt.Value);
                sequence.ModifiedAt = archivedAt.Value;
            }
            db.NumberSequences.Add(sequence);
        }

        void AddField(
            string entityType,
            string code,
            string label,
            CustomFieldDataType dataType,
            string? description,
            bool isRequired,
            int? maxLength,
            string[]? options,
            string? defaultValue,
            int sortOrder,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var field = CustomField.Create(entityType, code, label, dataType, description, isRequired, maxLength,
                options, defaultValue, sortOrder);
            field.CreatedAt = createdAt;
            field.ModifiedAt = createdAt;
            if (archivedAt.HasValue)
            {
                field.Archive(archivedAt.Value);
                field.ModifiedAt = archivedAt.Value;
            }
            db.CustomFields.Add(field);
        }

        void AddLocale(
            string code,
            string name,
            string nativeName,
            string dateFormat,
            string currency,
            string timeZone,
            string decimalSeparator,
            string thousandSeparator,
            TextDirection direction,
            bool isDefault,
            DateTimeOffset createdAt,
            DateTimeOffset? archivedAt = null)
        {
            var locale = LocaleSetting.Create(code, name, nativeName, dateFormat, currency, timeZone,
                decimalSeparator, thousandSeparator, direction);
            locale.CreatedAt = createdAt;
            locale.ModifiedAt = createdAt;
            if (isDefault) locale.MakeDefault();
            if (archivedAt.HasValue)
            {
                locale.Archive(archivedAt.Value);
                locale.ModifiedAt = archivedAt.Value;
            }
            db.LocaleSettings.Add(locale);
        }

        // ----- lookup sets: 8 sets (7 active, 1 archived) and 34 options (1 inactive) ----
        AddLookup("crm", "LEAD_SOURCE", "Lead Sources",
            "Channels through which new property leads reach the sales team.",
            [
                ("WEBSITE", "Website", true),
                ("REFERRAL", "Customer referral", true),
                ("WALK_IN", "Walk-in", true),
                ("SOCIAL", "Social media", true),
                ("AGENT", "Sales agent", true),
                ("EVENT", "Property expo", true)
            ],
            At(120, 9));

        AddLookup("crm", "LEAD_STAGE", "Lead Stages",
            "Qualification stages used by the CRM pipeline before conversion.",
            [
                ("NEW", "New", true),
                ("CONTACTED", "Contacted", true),
                ("QUALIFIED", "Qualified", true),
                ("NEGOTIATION", "Negotiation", true),
                ("CONVERTED", "Converted", true)
            ],
            At(118, 10));

        AddLookup("sales", "PAYMENT_METHOD", "Payment Methods",
            "Accepted payment instruments for deposits, instalments and invoices.",
            [
                ("CASH", "Cash", true),
                ("BANK_TRANSFER", "Bank transfer", true),
                ("MOBILE_MONEY", "Mobile money", true),
                ("CARD", "Card", true),
                ("CHEQUE", "Cheque", false),
                ("DIRECT_DEBIT", "Direct debit", true)
            ],
            At(115, 11));

        AddLookup("sales", "PAYMENT_PLAN_TYPE", "Payment Plan Types",
            "Standard payment structures offered on sales contracts.",
            [
                ("OUTRIGHT", "Outright", true),
                ("INSTALMENT", "Instalment", true),
                ("MORTGAGE", "Mortgage", true)
            ],
            At(112, 9));

        AddLookup("sales", "SALES_DOCUMENT_TYPE", "Sales Document Types",
            "Document categories issued by the sales team.",
            [
                ("QUOTE", "Quotation", true),
                ("CONTRACT", "Sales contract", true),
                ("RECEIPT", "Payment receipt", true),
                ("STATEMENT", "Customer statement", true)
            ],
            At(110, 14));

        AddLookup("properties", "PROPERTY_TYPE", "Property Types",
            "Classification of plots and units in the property register.",
            [
                ("RESIDENTIAL", "Residential plot", true),
                ("COMMERCIAL", "Commercial plot", true),
                ("MIXED_USE", "Mixed use", true),
                ("AMENITY", "Amenity", true)
            ],
            At(108, 10));

        AddLookup("helpdesk", "TICKET_CATEGORY", "Ticket Categories",
            "Support categories used to route customer tickets.",
            [
                ("BILLING", "Billing", true),
                ("MAINTENANCE", "Maintenance", true),
                ("HANDOVER", "Handover", true),
                ("GENERAL", "General enquiry", true)
            ],
            At(105, 15));

        AddLookup("core", "LEGACY_CHANNEL", "Legacy Channels",
            "Retired intake channels kept for historical reporting only.",
            [
                ("PHONE", "Phone", true),
                ("FAX", "Fax", true)
            ],
            At(150, 9), At(45, 12));

        // ----- number sequences: 8 sequences (7 active, 1 archived) ---------------------
        AddSequence("sales", "QUOTE_NUMBER", "Quotation Number",
            "Numbering for sales quotations.", "QT-{YYYY}-{####}", 42, NumberResetPolicy.Never, At(120, 9));
        AddSequence("sales", "CONTRACT_NUMBER", "Contract Number",
            "Numbering for sales contracts.", "CT-{YYYY}-{####}", 18, NumberResetPolicy.Never, At(118, 9));
        AddSequence("accounting", "INVOICE_NUMBER", "Sales Invoice Number",
            "Monthly invoice numbering with a five-digit counter.", "INV-{YYYY}{MM}-{#####}", 137,
            NumberResetPolicy.Monthly, At(116, 11));
        AddSequence("accounting", "RECEIPT_NUMBER", "Receipt Number",
            "Numbering for customer payment receipts.", "RCT-{YYYY}-{####}", 64, NumberResetPolicy.Never, At(114, 11));
        AddSequence("procurement", "PURCHASE_ORDER_NUMBER", "Purchase Order Number",
            "Numbering for purchase orders raised to vendors.", "PO-{YYYY}-{####}", 23, NumberResetPolicy.Never, At(112, 10));
        AddSequence("crm", "LEAD_NUMBER", "Lead Number",
            "Yearly lead numbering with a five-digit counter.", "LD-{YYYY}-{#####}", 311,
            NumberResetPolicy.Yearly, At(110, 10));
        AddSequence("helpdesk", "TICKET_NUMBER", "Support Ticket Number",
            "Yearly numbering for help desk tickets.", "HD-{YYYY}-{####}", 408,
            NumberResetPolicy.Yearly, At(108, 10));
        AddSequence("accounting", "VENDOR_LEGACY", "Legacy Vendor Number",
            "Retired vendor numbering scheme.", "VEN-{####}", 12, NumberResetPolicy.Never,
            At(150, 10), At(45, 12));

        // ----- custom fields: 8 fields (7 active, 1 archived, 1 required) --------------
        AddField("Lead", "BUDGET_RANGE", "Budget Range", CustomFieldDataType.Select,
            "Indicative budget band captured during lead qualification.", false, null,
            ["Under 25M", "25M - 50M", "50M - 100M", "Over 100M"], "25M - 50M", 1, At(115, 9));
        AddField("Lead", "PREFERRED_CONTACT_TIME", "Preferred Contact Time", CustomFieldDataType.Text,
            "Best time of day to reach the prospect.", false, 60, null, "Morning", 2, At(114, 9));
        AddField("Customer", "TAX_IDENTIFIER", "Tax Identifier", CustomFieldDataType.Text,
            "Customer tax registration number for invoicing.", false, 40, null, null, 1, At(112, 9));
        AddField("Property", "TITLE_DEED_NUMBER", "Title Deed Number", CustomFieldDataType.Text,
            "Land registry reference for the plot title.", false, 40, null, null, 1, At(110, 9));
        AddField("Contract", "NOTICE_PERIOD_DAYS", "Notice Period (days)", CustomFieldDataType.Number,
            "Notice period required before contract termination.", true, null, null, "30", 1, At(108, 9));
        AddField("Ticket", "ESCALATION_DATE", "Escalation Date", CustomFieldDataType.Date,
            "Date the ticket was escalated to a supervisor.", false, null, null, null, 1, At(106, 9));
        AddField("Employee", "IS_FIELD_BASED", "Field-based Employee", CustomFieldDataType.Boolean,
            "Marks employees who work primarily on site.", false, null, null, "false", 1, At(104, 9));
        AddField("Asset", "INSURER", "Asset Insurer", CustomFieldDataType.Text,
            "Legacy insurer field retained for retired asset records.", false, 120, null, null, 1,
            At(150, 9), At(45, 12));

        // ----- locales: 6 locales (5 active, 1 archived, en-GB default, ar-AE RTL) -----
        AddLocale("en-GB", "English (United Kingdom)", "English (UK)", "dd/MM/yyyy", "GBP", "Europe/London",
            ".", ",", TextDirection.Ltr, true, At(120, 9));
        AddLocale("en-TZ", "English (Tanzania)", "English (Tanzania)", "dd/MM/yyyy", "TZS",
            "Africa/Dar_es_Salaam", ".", ",", TextDirection.Ltr, false, At(118, 9));
        AddLocale("sw-TZ", "Swahili (Tanzania)", "Kiswahili (Tanzania)", "dd/MM/yyyy", "TZS",
            "Africa/Dar_es_Salaam", ".", ",", TextDirection.Ltr, false, At(116, 9));
        AddLocale("fr-FR", "French (France)", "Français (France)", "dd/MM/yyyy", "EUR", "Europe/Paris",
            ",", " ", TextDirection.Ltr, false, At(114, 9));
        AddLocale("ar-AE", "Arabic (United Arab Emirates)", "العربية (الإمارات)", "dd/MM/yyyy", "AED", "Asia/Dubai",
            ".", ",", TextDirection.Rtl, false, At(112, 9));
        AddLocale("pt-PT", "Portuguese (Portugal)", "Português (Portugal)", "dd/MM/yyyy", "EUR", "Europe/Lisbon",
            ",", ".", TextDirection.Ltr, false, At(150, 9), At(45, 12));

        await db.SaveChangesAsync(ct);
    }

    private static IEnumerable<string> ExpandPermissions(IEnumerable<string> patterns)
    {
        foreach (var pattern in patterns)
        {
            if (pattern is "*")
            {
                foreach (var permission in PermissionCatalog.All) yield return permission.Code;
            }
            else if (pattern.EndsWith(".*", StringComparison.Ordinal))
            {
                var prefix = pattern[..^1];
                foreach (var permission in PermissionCatalog.All
                             .Where(p => p.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    yield return permission.Code;
                }
            }
            else
            {
                yield return pattern;
            }
        }
    }

    private static IEnumerable<string> ExpandModules(IEnumerable<string> patterns)
    {
        foreach (var pattern in patterns)
        {
            if (pattern is "*")
            {
                foreach (var module in ModuleCatalog.All) yield return module.Code;
            }
            else if (pattern.EndsWith(".*", StringComparison.Ordinal))
            {
                var prefix = pattern[..^1];
                foreach (var module in ModuleCatalog.All
                             .Where(m => m.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    yield return module.Code;
                }
            }
            else
            {
                yield return pattern;
            }
        }
    }

    private sealed record RoleDefinition(
        string Code,
        string Name,
        string Description,
        string[] PermissionPatterns,
        string[] ModulePatterns);
}
