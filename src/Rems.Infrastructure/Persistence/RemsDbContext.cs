using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.Modules.Budgeting.Domain;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Crm.Domain;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Documents.Domain;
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
using Rems.SharedKernel.Domain;

namespace Rems.Infrastructure.Persistence;

public sealed class RemsDbContext(
    DbContextOptions<RemsDbContext> options,
    IClock clock,
    ICurrentUser currentUser,
    ISecretProtector secretProtector) : DbContext(options), IApplicationDbContext
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RoleModule> RoleModules => Set<RoleModule>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<UserModuleAccess> UserModuleAccess => Set<UserModuleAccess>();
    public DbSet<ModuleDefinition> Modules => Set<ModuleDefinition>();
    public DbSet<PermissionDefinition> Permissions => Set<PermissionDefinition>();
    public DbSet<AppProfile> Profiles => Set<AppProfile>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Development> Developments => Set<Development>();
    public DbSet<Phase> Phases => Set<Phase>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<Plot> Plots => Set<Plot>();
    public DbSet<PlotStatusHistory> PlotStatusHistory => Set<PlotStatusHistory>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationExtension> ReservationExtensions => Set<ReservationExtension>();

    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadActivity> LeadActivities => Set<LeadActivity>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<KycDocument> KycDocuments => Set<KycDocument>();
    public DbSet<CustomerInteraction> CustomerInteractions => Set<CustomerInteraction>();

    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<QuoteLine> QuoteLines => Set<QuoteLine>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<ContractLine> ContractLines => Set<ContractLine>();
    public DbSet<PaymentPlan> PaymentPlans => Set<PaymentPlan>();
    public DbSet<Instalment> Instalments => Set<Instalment>();
    public DbSet<InstalmentPayment> InstalmentPayments => Set<InstalmentPayment>();
    public DbSet<SalesTarget> SalesTargets => Set<SalesTarget>();
    public DbSet<DiscountRequest> DiscountRequests => Set<DiscountRequest>();

    public DbSet<GlAccount> GlAccounts => Set<GlAccount>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Receipt> Receipts => Set<Receipt>();

    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

    public DbSet<Store> Stores => Set<Store>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();

    public DbSet<Investor> Investors => Set<Investor>();
    public DbSet<InvestmentVehicle> InvestmentVehicles => Set<InvestmentVehicle>();
    public DbSet<Commitment> Commitments => Set<Commitment>();
    public DbSet<CapitalCall> CapitalCalls => Set<CapitalCall>();
    public DbSet<CapitalCallLine> CapitalCallLines => Set<CapitalCallLine>();
    public DbSet<Distribution> Distributions => Set<Distribution>();
    public DbSet<DistributionLine> DistributionLines => Set<DistributionLine>();

    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();

    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Timesheet> Timesheets => Set<Timesheet>();

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();

    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageDeliveryEvent> MessageDeliveryEvents => Set<MessageDeliveryEvent>();

    public DbSet<MarketingAudience> MarketingAudiences => Set<MarketingAudience>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<WorkspaceProject> WorkspaceProjects => Set<WorkspaceProject>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<Snag> Snags => Set<Snag>();
    public DbSet<SiteDiary> SiteDiaries => Set<SiteDiary>();

    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<KnowledgeArticle> KnowledgeArticles => Set<KnowledgeArticle>();
    public DbSet<CsatResponse> CsatResponses => Set<CsatResponse>();

    public DbSet<KpiDefinition> ReportKpis => Set<KpiDefinition>();
    public DbSet<SavedReportView> SavedReportViews => Set<SavedReportView>();
    public DbSet<ReportSchedule> ReportSchedules => Set<ReportSchedule>();
    public DbSet<ReportRun> ReportRuns => Set<ReportRun>();

    public DbSet<LookupSet> LookupSets => Set<LookupSet>();
    public DbSet<LookupOption> LookupOptions => Set<LookupOption>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();
    public DbSet<CustomField> CustomFields => Set<CustomField>();
    public DbSet<LocaleSetting> LocaleSettings => Set<LocaleSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureIdentity(modelBuilder);
        ConfigureAccess(modelBuilder);
        ConfigurePlatform(modelBuilder);
        ConfigureProperties(modelBuilder);
        ConfigureCrm(modelBuilder);
        ConfigureCustomers(modelBuilder);
        ConfigureSales(modelBuilder);
        ConfigureAccounting(modelBuilder);
        ConfigureProcurement(modelBuilder);
        ConfigureInventory(modelBuilder);
        ConfigureInvestment(modelBuilder);
        ConfigureBudgeting(modelBuilder);
        ConfigureAssets(modelBuilder);
        ConfigureHr(modelBuilder);
        ConfigureDocuments(modelBuilder);
        ConfigureMessaging(modelBuilder);
        ConfigureMarketing(modelBuilder);
        ConfigureWorkspace(modelBuilder);
        ConfigureHelpDesk(modelBuilder);
        ConfigureReports(modelBuilder);
        ConfigureSettings(modelBuilder);

        ApplySoftDeleteAndConcurrency(modelBuilder);
    }

    public override int SaveChanges()
    {
        PrepareEntities();
        CollectDomainEvents();
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        PrepareEntities();
        CollectDomainEvents();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void PrepareEntities()
    {
        var now = clock.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            // Child entities created through an aggregate (for example a plot status history row)
            // are discovered through navigation. Because every Id is a client-generated GUID,
            // EF assumes a non-default key means an existing row and marks the child Modified.
            // A brand-new entity has no CreatedAt yet, so promote it back to Added.
            if (entry.State == EntityState.Modified && entry.Entity.CreatedAt == default)
            {
                entry.State = EntityState.Added;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = entry.Entity.CreatedAt == default ? now : entry.Entity.CreatedAt;
                    entry.Entity.CreatedBy ??= userId;
                    break;

                case EntityState.Modified:
                    entry.Entity.ModifiedAt = now;
                    entry.Entity.ModifiedBy = userId;
                    break;

                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAt = now;
                    entry.Entity.DeletedBy = userId;
                    entry.Entity.ModifiedAt = now;
                    entry.Entity.ModifiedBy = userId;
                    break;
            }
        }
    }

    private void CollectDomainEvents()
    {
        var events = ChangeTracker.Entries<Entity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified && e.Entity.DomainEvents.Count > 0)
            .SelectMany(e => e.Entity.DomainEvents)
            .ToList();

        if (events.Count == 0) return;

        foreach (var domainEvent in events)
        {
            OutboxMessages.Add(new OutboxMessage
            {
                OccurredAt = domainEvent.OccurredAt,
                Type = domainEvent.GetType().FullName ?? domainEvent.GetType().Name,
                Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType())
            });
        }

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            entry.Entity.ClearDomainEvents();
        }
    }

    // ----- model configuration -------------------------------------------------

    private static void ConfigureIdentity(ModelBuilder b)
    {
        b.Entity<AppUser>(e =>
        {
            e.ToTable("Users", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(200).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(600).IsRequired();
            e.Property(x => x.PhoneNumber).HasMaxLength(40);
            e.Property(x => x.JobTitle).HasMaxLength(120);
            e.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
            e.HasMany(x => x.Roles).WithOne(r => r.User!).HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Permissions).WithOne(p => p.User!).HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.ModuleAccess).WithOne(m => m.User!).HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AppRole>(e =>
        {
            e.ToTable("Roles", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(60).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasMany(x => x.Permissions).WithOne(p => p.Role!).HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Modules).WithOne(m => m.Role!).HasForeignKey(m => m.RoleId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureAccess(ModelBuilder b)
    {
        b.Entity<ModuleDefinition>(e =>
        {
            e.ToTable("Modules", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(60).IsRequired();
            e.Property(x => x.ShortCode).HasMaxLength(8).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Icon).HasMaxLength(60);
            e.Property(x => x.Route).HasMaxLength(120);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<PermissionDefinition>(e =>
        {
            e.ToTable("Permissions", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(160).IsRequired();
            e.Property(x => x.ModuleCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.Resource).HasMaxLength(80).IsRequired();
            e.Property(x => x.Action).HasMaxLength(40).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.ModuleCode);
        });

        b.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.PermissionCode).HasMaxLength(160).IsRequired();
            e.HasIndex(x => new { x.RoleId, x.PermissionCode }).IsUnique();
        });

        b.Entity<RoleModule>(e =>
        {
            e.ToTable("RoleModules", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.ModuleCode).HasMaxLength(60).IsRequired();
            e.HasIndex(x => new { x.RoleId, x.ModuleCode }).IsUnique();
        });

        b.Entity<UserRole>(e =>
        {
            e.ToTable("UserRoles", "core");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique();
        });

        b.Entity<UserPermission>(e =>
        {
            e.ToTable("UserPermissions", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.PermissionCode).HasMaxLength(160).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.Effect).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.UserId, x.PermissionCode }).IsUnique();
        });

        b.Entity<UserModuleAccess>(e =>
        {
            e.ToTable("UserModuleAccess", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.ModuleCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.Effect).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.UserId, x.ModuleCode }).IsUnique();
        });
    }

    private static void ConfigurePlatform(ModelBuilder b)
    {
        b.Entity<AppProfile>(e =>
        {
            e.ToTable("Profiles", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ProductShortName).HasMaxLength(20).IsRequired();
            e.Property(x => x.Tagline).HasMaxLength(240);
            e.Property(x => x.PrimaryColor).HasMaxLength(16);
            e.Property(x => x.AccentColor).HasMaxLength(16);
            e.Property(x => x.LogoUrl).HasMaxLength(400);
            e.Property(x => x.SupportEmail).HasMaxLength(200);
            e.Property(x => x.DefaultLocale).HasMaxLength(20);
            e.Property(x => x.TimeZone).HasMaxLength(80);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("AuditEntries", "audit");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.UserEmail).HasMaxLength(200);
            e.Property(x => x.Action).HasMaxLength(20).IsRequired();
            e.Property(x => x.EntityName).HasMaxLength(160).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(80);
            e.Property(x => x.ModuleCode).HasMaxLength(60);
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.Property(x => x.UserAgent).HasMaxLength(400);
            e.Property(x => x.CorrelationId).HasMaxLength(80);
            e.Property(x => x.PrevHash).HasMaxLength(64);
            e.Property(x => x.RowHash).HasMaxLength(64);
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => x.EntityName);
            e.HasIndex(x => x.UserId);
        });

        b.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages", "core");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.ProcessedAt);
        });
    }

    private static void ConfigureProperties(ModelBuilder b)
    {
        b.Entity<Development>(e =>
        {
            e.ToTable("Developments", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.City).HasMaxLength(120).IsRequired();
            e.Property(x => x.Region).HasMaxLength(120);
            e.Property(x => x.AddressLine).HasMaxLength(300);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Latitude).HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasPrecision(9, 6);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasMany(x => x.Phases).WithOne(p => p.Development!).HasForeignKey(p => p.DevelopmentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Phase>(e =>
        {
            e.ToTable("Phases", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.HasMany(x => x.Blocks).WithOne(x => x.Phase!).HasForeignKey(x => x.PhaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Block>(e =>
        {
            e.ToTable("Blocks", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
        });

        b.Entity<Plot>(e =>
        {
            e.ToTable("Plots", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.PlotNumber).HasMaxLength(32).IsRequired();
            e.Property(x => x.PlotType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.AreaSqm).HasPrecision(12, 2);
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Facing).HasMaxLength(40);
            e.Property(x => x.CentroidLatitude).HasPrecision(9, 6);
            e.Property(x => x.CentroidLongitude).HasPrecision(9, 6);
            e.HasIndex(x => new { x.DevelopmentId, x.PlotNumber }).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Development).WithMany(d => d.Plots).HasForeignKey(x => x.DevelopmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.StatusHistory).WithOne(h => h.Plot!).HasForeignKey(h => h.PlotId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PlotStatusHistory>(e =>
        {
            e.ToTable("PlotStatusHistory", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reason).HasMaxLength(500);
        });

        b.Entity<Reservation>(e =>
        {
            e.ToTable("Reservations", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reference).HasMaxLength(40).IsRequired();
            e.Property(x => x.CustomerName).HasMaxLength(160).IsRequired();
            e.Property(x => x.CustomerEmail).HasMaxLength(200).IsRequired();
            e.Property(x => x.CustomerPhone).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.DepositAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.Source).HasMaxLength(80);
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => x.PlotId).IsUnique().HasFilter("[Status] = 'Active'");
            e.HasOne(x => x.Plot).WithMany().HasForeignKey(x => x.PlotId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Extensions).WithOne(x => x.Reservation!).HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ReservationExtension>(e =>
        {
            e.ToTable("ReservationExtensions", "prop");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(500);
        });
    }

    private static void ConfigureCrm(ModelBuilder b)
    {
        b.Entity<Lead>(e =>
        {
            e.ToTable("Leads", "crm");
            e.HasKey(x => x.Id);
            e.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Interest).HasMaxLength(500);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.LostReason).HasMaxLength(500);
            e.Property(x => x.BudgetMin).HasPrecision(18, 2);
            e.Property(x => x.BudgetMax).HasPrecision(18, 2);
            e.HasIndex(x => x.Email);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Activities).WithOne(a => a.Lead!).HasForeignKey(a => a.LeadId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LeadActivity>(e =>
        {
            e.ToTable("LeadActivities", "crm");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => x.LeadId);
        });

        b.Entity<Opportunity>(e =>
        {
            e.ToTable("Opportunities", "crm");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Stage).HasMaxLength(80).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(2000);
        });
    }

    private void ConfigureCustomers(ModelBuilder b)
    {
        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers", "crx");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(32).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.KycStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.RiskRating).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ChurnRisk).HasConversion<string>().HasMaxLength(20);

            e.Property(x => x.FirstName).HasMaxLength(80);
            e.Property(x => x.LastName).HasMaxLength(80);
            e.Property(x => x.CompanyName).HasMaxLength(200);
            e.Property(x => x.RegistrationNumber).HasMaxLength(80);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.WhatsApp).HasMaxLength(40);
            e.Property(x => x.AlternatePhone).HasMaxLength(40);
            e.Property(x => x.Gender).HasMaxLength(40);
            e.Property(x => x.Nationality).HasMaxLength(80);
            e.Property(x => x.Occupation).HasMaxLength(120);
            e.Property(x => x.Employer).HasMaxLength(160);

            e.Property(x => x.AddressLine1).HasMaxLength(200);
            e.Property(x => x.AddressLine2).HasMaxLength(200);
            e.Property(x => x.City).HasMaxLength(80);
            e.Property(x => x.State).HasMaxLength(80);
            e.Property(x => x.Country).HasMaxLength(80);
            e.Property(x => x.PostalCode).HasMaxLength(20);

            e.Property(x => x.IdentificationType).HasMaxLength(40);
            e.Property(x => x.IdentificationNumber)
                .HasMaxLength(400)
                .HasConversion(v => secretProtector.Protect(v), v => secretProtector.Unprotect(v));
            e.Property(x => x.TaxId).HasMaxLength(60);
            e.Property(x => x.Bvn)
                .HasMaxLength(200)
                .HasConversion(v => secretProtector.Protect(v), v => secretProtector.Unprotect(v));

            e.Property(x => x.StatusReason).HasMaxLength(500);
            e.Property(x => x.Source).HasMaxLength(80);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.Property(x => x.PreferredChannel).HasMaxLength(40);
            e.Property(x => x.PreferredLanguage).HasMaxLength(40);
            e.Property(x => x.TimeZone).HasMaxLength(80);
            e.Property(x => x.Notes).HasMaxLength(4000);
            e.Property(x => x.Tags).HasMaxLength(500);

            e.Ignore(x => x.DisplayName);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Email);
            e.HasIndex(x => x.Phone);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.KycStatus);
            e.HasMany(x => x.KycDocuments).WithOne(d => d.Customer!).HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Interactions).WithOne(i => i.Customer!).HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<KycDocument>(e =>
        {
            e.ToTable("KycDocuments", "crx");
            e.HasKey(x => x.Id);
            e.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reference).HasMaxLength(120);
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.Status);
        });

        b.Entity<CustomerInteraction>(e =>
        {
            e.ToTable("CustomerInteractions", "crx");
            e.HasKey(x => x.Id);
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(4000);
            e.Property(x => x.Outcome).HasMaxLength(500);
            e.HasIndex(x => new { x.CustomerId, x.OccurredAt });
        });
    }

    private static void ConfigureSales(ModelBuilder b)
    {
        b.Entity<Quote>(e =>
        {
            e.ToTable("Quotes", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.DiscountTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxTotal).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.Terms).HasMaxLength(2000);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Date);
            e.HasMany(x => x.Lines).WithOne(l => l.Quote!).HasForeignKey(l => l.QuoteId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QuoteLine>(e =>
        {
            e.ToTable("QuoteLines", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.ItemType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.DiscountPercent).HasPrecision(9, 4);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.HasIndex(x => x.QuoteId);
        });

        b.Entity<Contract>(e =>
        {
            e.ToTable("Contracts", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.ContractValue).HasPrecision(18, 2);
            e.Property(x => x.DiscountTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxTotal).HasPrecision(18, 2);
            e.Property(x => x.DepositAmount).HasPrecision(18, 2);
            e.Property(x => x.Terms).HasMaxLength(2000);
            e.Property(x => x.SpecialConditions).HasMaxLength(2000);
            e.Property(x => x.SuspensionReason).HasMaxLength(500);
            e.Property(x => x.CancellationReason).HasMaxLength(500);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.ContractDate);
            e.HasIndex(x => x.PlotId)
                .IsUnique()
                .HasFilter("[PlotId] IS NOT NULL AND [Status] IN ('Draft','PendingApproval','Active','Suspended')");
            e.HasMany(x => x.Lines).WithOne(l => l.Contract!).HasForeignKey(l => l.ContractId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.PaymentPlans).WithOne(p => p.Contract!).HasForeignKey(p => p.ContractId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.CurrentPaymentPlan);
        });

        b.Entity<ContractLine>(e =>
        {
            e.ToTable("ContractLines", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.ItemType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.Discount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.HasIndex(x => x.ContractId);
        });

        b.Entity<PaymentPlan>(e =>
        {
            e.ToTable("PaymentPlans", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.DepositPercent).HasPrecision(9, 4);
            e.Property(x => x.DepositAmount).HasPrecision(18, 2);
            e.Property(x => x.FinancedAmount).HasPrecision(18, 2);
            e.Property(x => x.EscalationPercent).HasPrecision(9, 4);
            e.Property(x => x.TotalScheduled).HasPrecision(18, 2);
            e.HasIndex(x => x.ContractId);
            e.HasMany(x => x.Instalments).WithOne(i => i.PaymentPlan!).HasForeignKey(i => i.PaymentPlanId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Instalment>(e =>
        {
            e.ToTable("Instalments", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.AmountDue).HasPrecision(18, 2);
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Ignore(x => x.Balance);
            e.HasIndex(x => x.PaymentPlanId);
            e.HasIndex(x => x.ContractId);
            e.HasIndex(x => x.DueDate);
            e.HasMany(x => x.Payments).WithOne(p => p.Instalment!).HasForeignKey(p => p.InstalmentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<InstalmentPayment>(e =>
        {
            e.ToTable("InstalmentPayments", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(120);
            e.Property(x => x.Method).HasMaxLength(40);
            e.HasIndex(x => x.InstalmentId);
        });

        b.Entity<SalesTarget>(e =>
        {
            e.ToTable("SalesTargets", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Period).HasMaxLength(40).IsRequired();
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ScopeName).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.HasIndex(x => x.PeriodStart);
        });

        b.Entity<DiscountRequest>(e =>
        {
            e.ToTable("DiscountRequests", "sor");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.DecisionNotes).HasMaxLength(500);
            e.HasIndex(x => x.QuoteId);
            e.HasIndex(x => x.ContractId);
            e.HasIndex(x => x.Status);
        });
    }

    private static void ConfigureAccounting(ModelBuilder b)
    {
        b.Entity<GlAccount>(e =>
        {
            e.ToTable("Accounts", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.ParentCode).HasMaxLength(20);
            e.Ignore(x => x.IsDebitNormal);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Type);
        });

        b.Entity<JournalEntry>(e =>
        {
            e.ToTable("Journals", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Reference).HasMaxLength(120);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Source).HasMaxLength(40).IsRequired();
            e.Property(x => x.TotalDebit).HasPrecision(18, 2);
            e.Property(x => x.TotalCredit).HasPrecision(18, 2);
            e.Ignore(x => x.IsBalanced);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Lines).WithOne(l => l.JournalEntry!)
                .HasForeignKey(l => l.JournalEntryId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<JournalLine>(e =>
        {
            e.ToTable("JournalLines", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
            e.Property(x => x.AccountName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.Debit).HasPrecision(18, 2);
            e.Property(x => x.Credit).HasPrecision(18, 2);
            e.HasIndex(x => x.JournalEntryId);
            e.HasIndex(x => x.AccountId);
            e.HasOne<GlAccount>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SalesInvoice>(e =>
        {
            e.ToTable("Invoices", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxTotal).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.VoidReason).HasMaxLength(500);
            e.Ignore(x => x.Balance);
            e.Ignore(x => x.IsOpen);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.DueDate);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Lines).WithOne(l => l.Invoice!)
                .HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Receipts).WithOne(r => r.Invoice!)
                .HasForeignKey(r => r.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<InvoiceLine>(e =>
        {
            e.ToTable("InvoiceLines", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.HasIndex(x => x.InvoiceId);
        });

        b.Entity<Receipt>(e =>
        {
            e.ToTable("Receipts", "acc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reference).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.InvoiceId);
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.Date);
        });
    }

    private static void ConfigureProcurement(ModelBuilder b)
    {
        b.Entity<Vendor>(e =>
        {
            e.ToTable("Vendors", "prc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(50);
            e.Property(x => x.ContactName).HasMaxLength(120);
            e.Property(x => x.TaxId).HasMaxLength(60);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Category);
        });

        b.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("PurchaseOrders", "prc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxTotal).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Ignore(x => x.IsFullyReceived);
            e.Ignore(x => x.HasReceipts);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.VendorId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.ExpectedDate);
            e.HasMany(x => x.Lines).WithOne(l => l.PurchaseOrder!)
                .HasForeignKey(l => l.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Receipts).WithOne(r => r.PurchaseOrder!)
                .HasForeignKey(r => r.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PurchaseOrderLine>(e =>
        {
            e.ToTable("PurchaseOrderLines", "prc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.Property(x => x.QuantityReceived).HasPrecision(18, 2);
            e.Ignore(x => x.Remaining);
            e.HasIndex(x => x.PurchaseOrderId);
        });

        b.Entity<GoodsReceipt>(e =>
        {
            e.ToTable("GoodsReceipts", "prc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.ReceivedBy).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.TotalQuantity).HasPrecision(18, 2);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.PurchaseOrderId);
            e.HasIndex(x => x.VendorId);
            e.HasIndex(x => x.Date);
            e.HasMany(x => x.Lines).WithOne(l => l.GoodsReceipt!)
                .HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<GoodsReceiptLine>(e =>
        {
            e.ToTable("GoodsReceiptLines", "prc");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.HasIndex(x => x.GoodsReceiptId);
            e.HasIndex(x => x.PurchaseOrderLineId);
        });
    }

    private static void ConfigureInventory(ModelBuilder b)
    {
        b.Entity<Store>(e =>
        {
            e.ToTable("Stores", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Kind);
        });

        b.Entity<InventoryItem>(e =>
        {
            e.ToTable("Items", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Unit).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ReorderLevel).HasPrecision(18, 2);
            e.Property(x => x.UnitCost).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Category);
        });

        b.Entity<StockMovement>(e =>
        {
            e.ToTable("StockMovements", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Ignore(x => x.IsInbound);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.ItemId);
            e.HasIndex(x => x.StoreId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Type);
            e.HasOne(x => x.Item).WithMany()
                .HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Store).WithMany()
                .HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<StockTransfer>(e =>
        {
            e.ToTable("StockTransfers", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.FromStoreId);
            e.HasIndex(x => x.ToStoreId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Lines).WithOne(l => l.StockTransfer!)
                .HasForeignKey(l => l.StockTransferId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StockTransferLine>(e =>
        {
            e.ToTable("StockTransferLines", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.HasIndex(x => x.StockTransferId);
            e.HasIndex(x => x.ItemId);
        });

        b.Entity<StockCount>(e =>
        {
            e.ToTable("StockCounts", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.StoreId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Lines).WithOne(l => l.StockCount!)
                .HasForeignKey(l => l.StockCountId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StockCountLine>(e =>
        {
            e.ToTable("StockCountLines", "inv");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(300).IsRequired();
            e.Property(x => x.SystemQuantity).HasPrecision(18, 2);
            e.Property(x => x.CountedQuantity).HasPrecision(18, 2);
            e.Ignore(x => x.Variance);
            e.HasIndex(x => x.StockCountId);
            e.HasIndex(x => x.ItemId);
        });
    }

    private static void ConfigureInvestment(ModelBuilder b)
    {
        b.Entity<Investor>(e =>
        {
            e.ToTable("Investors", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.Country).HasMaxLength(80);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Type);
        });

        b.Entity<InvestmentVehicle>(e =>
        {
            e.ToTable("Investments", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.AssetClass).HasMaxLength(80).IsRequired();
            e.Property(x => x.TargetAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Status);
        });

        b.Entity<Commitment>(e =>
        {
            e.ToTable("Commitments", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.InvestorId);
            e.HasIndex(x => x.InvestmentId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.CommittedOn);
            e.HasOne(x => x.Investor).WithMany()
                .HasForeignKey(x => x.InvestorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Investment).WithMany()
                .HasForeignKey(x => x.InvestmentId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CapitalCall>(e =>
        {
            e.ToTable("CapitalCalls", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Purpose).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.InvestmentId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Investment).WithMany()
                .HasForeignKey(x => x.InvestmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne(l => l.CapitalCall!)
                .HasForeignKey(l => l.CapitalCallId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CapitalCallLine>(e =>
        {
            e.ToTable("CapitalCallLines", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => x.CapitalCallId);
            e.HasIndex(x => x.CommitmentId);
        });

        b.Entity<Distribution>(e =>
        {
            e.ToTable("Distributions", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.InvestmentId);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Type);
            e.HasOne(x => x.Investment).WithMany()
                .HasForeignKey(x => x.InvestmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne(l => l.Distribution!)
                .HasForeignKey(l => l.DistributionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<DistributionLine>(e =>
        {
            e.ToTable("DistributionLines", "ivs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => x.DistributionId);
            e.HasIndex(x => x.CommitmentId);
        });
    }

    private static void ConfigureBudgeting(ModelBuilder b)
    {
        b.Entity<Budget>(e =>
        {
            e.ToTable("Budgets", "bud");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ScopeName).HasMaxLength(160);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.FiscalYear);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Scope);
            e.HasMany(x => x.Lines).WithOne(l => l.Budget!)
                .HasForeignKey(l => l.BudgetId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BudgetLine>(e =>
        {
            e.ToTable("BudgetLines", "bud");
            e.HasKey(x => x.Id);
            e.Property(x => x.AccountCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.AccountName).HasMaxLength(160).IsRequired();
            e.Property(x => x.LineType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.PlannedAmount).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.BudgetId);
            e.HasIndex(x => x.AccountCode);
        });
    }

    private static void ConfigureAssets(ModelBuilder b)
    {
        b.Entity<Asset>(e =>
        {
            e.ToTable("Assets", "ast");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Location).HasMaxLength(160);
            e.Property(x => x.Custodian).HasMaxLength(160);
            e.Property(x => x.SerialNumber).HasMaxLength(80);
            e.Property(x => x.PurchaseDate).HasColumnType("date");
            e.Property(x => x.PurchaseCost).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.SalvageValue).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.DisposalProceeds).HasPrecision(18, 2);
            e.Property(x => x.DisposalReason).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Category);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Maintenance).WithOne(m => m.Asset!)
                .HasForeignKey(m => m.AssetId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MaintenanceRecord>(e =>
        {
            e.ToTable("MaintenanceRecords", "ast");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(200).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ScheduledDate).HasColumnType("date");
            e.Property(x => x.Vendor).HasMaxLength(160);
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.AssetId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.ScheduledDate);
        });
    }

    private static void ConfigureHr(ModelBuilder b)
    {
        b.Entity<Department>(e =>
        {
            e.ToTable("Departments", "hr");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(16).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(400);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name);
        });

        b.Entity<Employee>(e =>
        {
            e.ToTable("Employees", "hr");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(20).IsRequired();
            e.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.JobTitle).HasMaxLength(120).IsRequired();
            e.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.HireDate).HasColumnType("date");
            e.Property(x => x.ExitDate).HasColumnType("date");
            e.Property(x => x.ExitReason).HasMaxLength(300);
            e.Property(x => x.BaseSalary).HasPrecision(18, 2);
            e.Property(x => x.HousingAllowance).HasPrecision(18, 2);
            e.Property(x => x.TransportAllowance).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(800);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Email);
            e.HasIndex(x => x.DepartmentId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.HireDate);
            e.HasOne(x => x.Department).WithMany(d => d.Employees)
                .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Leave).WithOne(l => l.Employee!)
                .HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Timesheets).WithOne(t => t.Employee!)
                .HasForeignKey(t => t.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LeaveRequest>(e =>
        {
            e.ToTable("LeaveRequests", "hr");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
            e.Property(x => x.Reason).HasMaxLength(400).IsRequired();
            e.Property(x => x.DecisionNote).HasMaxLength(300);
            e.HasIndex(x => x.EmployeeId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.StartDate);
        });

        b.Entity<Timesheet>(e =>
        {
            e.ToTable("Timesheets", "hr");
            e.HasKey(x => x.Id);
            e.Property(x => x.PeriodStart).HasColumnType("date");
            e.Property(x => x.PeriodEnd).HasColumnType("date");
            e.Property(x => x.HoursWorked).HasPrecision(18, 2);
            e.Property(x => x.OvertimeHours).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(600);
            e.Property(x => x.DecisionNote).HasMaxLength(300);
            e.HasIndex(x => x.EmployeeId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.PeriodStart);
        });
    }

    private static void ConfigureDocuments(ModelBuilder b)
    {
        b.Entity<Document>(e =>
        {
            e.ToTable("Documents", "documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Description).HasMaxLength(800);
            e.Property(x => x.Owner).HasMaxLength(120).IsRequired();
            e.Property(x => x.LinkedTo).HasMaxLength(160);
            e.Property(x => x.Confidentiality).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.RetentionDate).HasColumnType("date");
            e.Property(x => x.Tags).HasMaxLength(300);
            e.Property(x => x.Notes).HasMaxLength(800);
            e.Property(x => x.DecisionNote).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Category);
            e.HasIndex(x => x.Confidentiality);
            e.HasIndex(x => x.RetentionDate);
            e.HasIndex(x => x.Owner);
            e.HasMany(x => x.Versions).WithOne(v => v.Document!)
                .HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<DocumentVersion>(e =>
        {
            e.ToTable("DocumentVersions", "documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            e.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
            e.Property(x => x.Checksum).HasMaxLength(64).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(300);
            e.Property(x => x.UploadedBy).HasMaxLength(120).IsRequired();
            e.HasIndex(x => new { x.DocumentId, x.VersionNumber }).IsUnique();
            e.HasIndex(x => x.UploadedAt);
        });
    }

    private static void ConfigureMessaging(ModelBuilder b)
    {
        b.Entity<MessageTemplate>(e =>
        {
            e.ToTable("Templates", "messaging");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(160);
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Description).HasMaxLength(400);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Channel);
            e.HasIndex(x => x.IsActive);
        });

        b.Entity<Message>(e =>
        {
            e.ToTable("Messages", "messaging");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.RecipientName).HasMaxLength(120).IsRequired();
            e.Property(x => x.RecipientAddress).HasMaxLength(200).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(160);
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            e.Property(x => x.RelatedTo).HasMaxLength(160);
            e.Property(x => x.ScheduledFor).HasColumnType("date");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.FailureReason).HasMaxLength(300);
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Channel);
            e.HasIndex(x => x.TemplateId);
            e.HasIndex(x => x.ScheduledFor);
            e.HasMany(x => x.Events).WithOne(ev => ev.Message!)
                .HasForeignKey(ev => ev.MessageId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MessageDeliveryEvent>(e =>
        {
            e.ToTable("MessageEvents", "messaging");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Note).HasMaxLength(400);
            e.HasIndex(x => new { x.MessageId, x.OccurredAt });
        });
    }

    private static void ConfigureMarketing(ModelBuilder b)
    {
        b.Entity<MarketingAudience>(e =>
        {
            e.ToTable("Audiences", "marketing");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Segment).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Description).HasMaxLength(400);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Segment);
            e.HasIndex(x => x.IsActive);
        });

        b.Entity<Campaign>(e =>
        {
            e.ToTable("Campaigns", "marketing");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Name).HasMaxLength(140).IsRequired();
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Objective).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Owner).HasMaxLength(120);
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
            e.Property(x => x.Budget).HasPrecision(18, 2);
            e.Property(x => x.ActualSpend).HasPrecision(18, 2);
            e.Property(x => x.AttributedRevenue).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(600);
            e.Property(x => x.Notes).HasMaxLength(600);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Channel);
            e.HasIndex(x => x.AudienceId);
            e.HasIndex(x => x.StartDate);
        });
    }

    private static void ConfigureWorkspace(ModelBuilder b)
    {
        b.Entity<WorkspaceProject>(e =>
        {
            e.ToTable("Projects", "workspace");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Name).HasMaxLength(140).IsRequired();
            e.Property(x => x.Site).HasMaxLength(160).IsRequired();
            e.Property(x => x.Manager).HasMaxLength(120);
            e.Property(x => x.Budget).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(600);
            e.Property(x => x.Notes).HasMaxLength(600);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.StartDate);
            e.HasIndex(x => x.TargetEndDate);
        });

        b.Entity<ProjectTask>(e =>
        {
            e.ToTable("Tasks", "workspace");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(600);
            e.Property(x => x.Assignee).HasMaxLength(120);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.DueDate).HasColumnType("date");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.BlockedReason).HasMaxLength(300);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.ProjectId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Priority);
            e.HasIndex(x => x.DueDate);
            e.HasOne(x => x.Project).WithMany()
                .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Snag>(e =>
        {
            e.ToTable("Snags", "workspace");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(600);
            e.Property(x => x.Location).HasMaxLength(120).IsRequired();
            e.Property(x => x.RaisedBy).HasMaxLength(120);
            e.Property(x => x.Assignee).HasMaxLength(120);
            e.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.RaisedDate).HasColumnType("date");
            e.Property(x => x.DueDate).HasColumnType("date");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.ResolutionNotes).HasMaxLength(600);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.ProjectId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Severity);
            e.HasIndex(x => x.DueDate);
            e.HasOne(x => x.Project).WithMany()
                .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SiteDiary>(e =>
        {
            e.ToTable("SiteDiaries", "workspace");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.EntryDate).HasColumnType("date");
            e.Property(x => x.Weather).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.WorkDone).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Issues).HasMaxLength(600);
            e.Property(x => x.Author).HasMaxLength(120);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.ProjectId);
            e.HasIndex(x => x.EntryDate);
            e.HasIndex(x => x.Weather);
            e.HasOne(x => x.Project).WithMany()
                .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureHelpDesk(ModelBuilder b)
    {
        b.Entity<SupportTicket>(e =>
        {
            e.ToTable("Tickets", "helpdesk");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Category).HasMaxLength(80).IsRequired();
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.RequesterName).HasMaxLength(120).IsRequired();
            e.Property(x => x.RequesterEmail).HasMaxLength(160).IsRequired();
            e.Property(x => x.Assignee).HasMaxLength(120);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.Property(x => x.PendingReason).HasMaxLength(300);
            e.Property(x => x.ResolutionSummary).HasMaxLength(1000);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Priority);
            e.HasIndex(x => x.Channel);
            e.HasIndex(x => x.RequesterEmail);
            e.HasIndex(x => x.ResolutionDueAt);
        });

        b.Entity<KnowledgeArticle>(e =>
        {
            e.ToTable("KnowledgeArticles", "helpdesk");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasMaxLength(80).IsRequired();
            e.Property(x => x.Summary).HasMaxLength(400);
            e.Property(x => x.Content).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Tags).HasMaxLength(240);
            e.Property(x => x.Author).HasMaxLength(120);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Category);
        });

        b.Entity<CsatResponse>(e =>
        {
            e.ToTable("CsatResponses", "helpdesk");
            e.HasKey(x => x.Id);
            e.Property(x => x.Comment).HasMaxLength(600);
            e.Property(x => x.SubmittedBy).HasMaxLength(120);
            e.HasIndex(x => x.TicketId).IsUnique();
            e.HasIndex(x => x.SubmittedAt);
            e.HasOne<SupportTicket>().WithMany()
                .HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureReports(ModelBuilder b)
    {
        b.Entity<KpiDefinition>(e =>
        {
            e.ToTable("Kpis", "reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(KpiDefinition.MaxNumberLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(KpiDefinition.MaxNameLength).IsRequired();
            e.Property(x => x.Category).HasMaxLength(KpiDefinition.MaxCategoryLength).IsRequired();
            e.Property(x => x.Description).HasMaxLength(KpiDefinition.MaxDescriptionLength);
            e.Property(x => x.Metric).HasMaxLength(80).IsRequired();
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.TargetValue).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Category);
            e.HasIndex(x => x.Metric);
        });

        b.Entity<SavedReportView>(e =>
        {
            e.ToTable("SavedViews", "reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(SavedReportView.MaxNumberLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(SavedReportView.MaxNameLength).IsRequired();
            e.Property(x => x.Description).HasMaxLength(SavedReportView.MaxDescriptionLength);
            e.Property(x => x.Dataset).HasMaxLength(60).IsRequired();
            e.Property(x => x.Owner).HasMaxLength(SavedReportView.MaxOwnerLength).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Dataset);
            e.HasIndex(x => x.Owner);
        });

        b.Entity<ReportSchedule>(e =>
        {
            e.ToTable("Schedules", "reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(ReportSchedule.MaxNumberLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(ReportSchedule.MaxNameLength).IsRequired();
            e.Property(x => x.Dataset).HasMaxLength(60).IsRequired();
            e.Property(x => x.Format).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Recipients).HasMaxLength(ReportSchedule.MaxRecipientsLength).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Dataset);
            e.HasIndex(x => x.Frequency);
        });

        b.Entity<ReportRun>(e =>
        {
            e.ToTable("Runs", "reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.ScheduleNumber).HasMaxLength(ReportSchedule.MaxNumberLength).IsRequired();
            e.Property(x => x.ScheduleName).HasMaxLength(ReportSchedule.MaxNameLength).IsRequired();
            e.Property(x => x.Dataset).HasMaxLength(60).IsRequired();
            e.Property(x => x.Format).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Recipients).HasMaxLength(ReportSchedule.MaxRecipientsLength).IsRequired();
            e.Property(x => x.TriggeredBy).HasMaxLength(ReportRun.MaxTriggeredByLength);
            e.HasIndex(x => x.RunAt);
            e.HasIndex(x => x.ScheduleId);
            e.HasOne<ReportSchedule>().WithMany()
                .HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureSettings(ModelBuilder b)
    {
        b.Entity<LookupSet>(e =>
        {
            e.ToTable("LookupSets", "settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(LookupSet.MaxCodeLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(LookupSet.MaxNameLength).IsRequired();
            e.Property(x => x.Description).HasMaxLength(LookupSet.MaxDescriptionLength);
            e.Property(x => x.Module).HasMaxLength(LookupSet.MaxModuleLength).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Module);
            e.HasMany(x => x.Options).WithOne()
                .HasForeignKey(o => o.SetId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LookupOption>(e =>
        {
            e.ToTable("LookupOptions", "settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(LookupSet.MaxOptionCodeLength).IsRequired();
            e.Property(x => x.Label).HasMaxLength(LookupSet.MaxOptionLabelLength).IsRequired();
            e.HasIndex(x => new { x.SetId, x.Code }).IsUnique();
        });

        b.Entity<NumberSequence>(e =>
        {
            e.ToTable("NumberSequences", "settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(NumberSequence.MaxCodeLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(NumberSequence.MaxNameLength).IsRequired();
            e.Property(x => x.Description).HasMaxLength(NumberSequence.MaxDescriptionLength);
            e.Property(x => x.Module).HasMaxLength(NumberSequence.MaxModuleLength).IsRequired();
            e.Property(x => x.Pattern).HasMaxLength(NumberPattern.MaxLength).IsRequired();
            e.Property(x => x.ResetPolicy).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Module);
        });

        b.Entity<CustomField>(e =>
        {
            e.ToTable("CustomFields", "settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntityType).HasMaxLength(CustomField.MaxEntityLength).IsRequired();
            e.Property(x => x.FieldCode).HasMaxLength(CustomField.MaxFieldCodeLength).IsRequired();
            e.Property(x => x.Label).HasMaxLength(CustomField.MaxLabelLength).IsRequired();
            e.Property(x => x.DataType).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Description).HasMaxLength(CustomField.MaxDescriptionLength);
            e.Property(x => x.OptionsText).HasMaxLength(CustomField.MaxOptionsTextLength);
            e.Property(x => x.DefaultValue).HasMaxLength(CustomField.MaxDefaultLength);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => new { x.EntityType, x.FieldCode }).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.DataType);
        });

        b.Entity<LocaleSetting>(e =>
        {
            e.ToTable("Locales", "settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(LocaleSetting.MaxCodeLength).IsRequired();
            e.Property(x => x.Name).HasMaxLength(LocaleSetting.MaxNameLength).IsRequired();
            e.Property(x => x.NativeName).HasMaxLength(LocaleSetting.MaxNativeNameLength).IsRequired();
            e.Property(x => x.DateFormat).HasMaxLength(LocaleSetting.MaxDateFormatLength).IsRequired();
            e.Property(x => x.CurrencyCode).HasMaxLength(LocaleSetting.MaxCurrencyLength).IsRequired();
            e.Property(x => x.TimeZone).HasMaxLength(LocaleSetting.MaxTimeZoneLength).IsRequired();
            e.Property(x => x.DecimalSeparator).HasMaxLength(LocaleSetting.MaxSeparatorLength).IsRequired();
            e.Property(x => x.ThousandSeparator).HasMaxLength(LocaleSetting.MaxSeparatorLength).IsRequired();
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(8).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
            e.HasIndex(x => x.Status);
        });
    }

    private static void ApplySoftDeleteAndConcurrency(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(Entity).IsAssignableFrom(entityType.ClrType)) continue;

            var parameter = System.Linq.Expressions.Expression.Parameter(entityType.ClrType, "e");
            var body = System.Linq.Expressions.Expression.Not(
                System.Linq.Expressions.Expression.Property(parameter, nameof(Entity.IsDeleted)));
            modelBuilder.Entity(entityType.ClrType)
                .HasQueryFilter(System.Linq.Expressions.Expression.Lambda(body, parameter));
            modelBuilder.Entity(entityType.ClrType)
                .Property(nameof(Entity.RowVersion)).IsRowVersion();
        }
    }
}
