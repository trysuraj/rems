namespace Rems.Modules.Reports.Domain;

/// <summary>
/// Catalogue of the live metrics a KPI can track. Values are evaluated on demand against the
/// owning module's tables through parameterised, read-only SQL; the catalogue is the single
/// place that names each metric and describes its unit and source.
/// </summary>
public sealed record MetricDescriptor(
    string Code,
    string Name,
    string Unit,
    string Source,
    string Description);

public static class MetricUnits
{
    public const string Currency = "Currency";
    public const string Number = "Number";
    public const string Percent = "Percent";
    public const string Score = "Score";
}

public static class MetricCatalog
{
    public static readonly IReadOnlyList<MetricDescriptor> All =
    [
        new("sales.contract_value", "Contracted sales value", MetricUnits.Currency,
            "Sales · Contracts", "Total value of active sale contracts."),
        new("sales.collections_outstanding", "Collections outstanding", MetricUnits.Currency,
            "Sales · Instalments", "Unpaid balance across all instalments."),
        new("sales.collections_overdue", "Overdue collections", MetricUnits.Currency,
            "Sales · Instalments", "Unpaid balance on instalments past their due date."),
        new("sales.pipeline_value", "Open pipeline value", MetricUnits.Currency,
            "CRM · Opportunities", "Probability-weighted value of open opportunities."),
        new("properties.plots_sold", "Plots sold", MetricUnits.Number,
            "Properties · Plots", "Plots recorded with a sold status."),
        new("properties.plots_available", "Available plots", MetricUnits.Number,
            "Properties · Plots", "Plots currently available for sale."),
        new("customers.active", "Active customers", MetricUnits.Number,
            "Customers", "Customer records in active status."),
        new("helpdesk.open_tickets", "Open tickets", MetricUnits.Number,
            "Help Desk · Tickets", "Support tickets that are new, in progress or pending."),
        new("helpdesk.sla_compliance", "SLA compliance rate", MetricUnits.Percent,
            "Help Desk · Tickets", "Share of responded or resolved tickets that met their resolution target."),
        new("helpdesk.csat_average", "CSAT average", MetricUnits.Score,
            "Help Desk · CSAT", "Average customer satisfaction rating out of five."),
        new("workspace.open_snags", "Open snags", MetricUnits.Number,
            "Workspace · Snags", "Snags that are open or in progress."),
        new("workspace.active_projects", "Active projects", MetricUnits.Number,
            "Workspace · Projects", "Projects currently in flight."),
        new("marketing.attributed_revenue", "Attributed campaign revenue", MetricUnits.Currency,
            "Marketing · Campaigns", "Attributed revenue recorded across campaigns."),
        new("assets.register_cost", "Asset register cost", MetricUnits.Currency,
            "Assets · Register", "Purchase cost of assets still on the register."),
        new("crm.leads_won", "Leads won", MetricUnits.Number,
            "CRM · Leads", "Leads marked as won."),
        new("hr.headcount", "Active headcount", MetricUnits.Number,
            "People · Employees", "Employees in active status.")
    ];

    public static readonly IReadOnlyDictionary<string, MetricDescriptor> ByCode =
        All.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);

    public static bool Contains(string? code) => Find(code) is not null;

    public static MetricDescriptor? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : ByCode.GetValueOrDefault(code.Trim());

    public static string? Normalize(string? code) => Find(code)?.Code;
}

public sealed record DatasetColumnDescriptor(string Key, string Label, string Type);

public sealed record DatasetDescriptor(
    string Code,
    string Name,
    string Description,
    string Source,
    IReadOnlyList<DatasetColumnDescriptor> Columns);

public static class DatasetColumnTypes
{
    public const string Text = "text";
    public const string Number = "number";
    public const string Currency = "currency";
    public const string Date = "date";
    public const string DateTime = "datetime";
}

/// <summary>
/// Catalogue of the read-only datasets that saved views and schedules can run.
/// A dataset is the stable, whitelisted query contract between the reports module and the
/// operational modules; callers only ever pass a catalogue code, never SQL.
/// </summary>
public static class DatasetCatalog
{
    public static readonly IReadOnlyList<DatasetDescriptor> All =
    [
        new("sales-contracts", "Sales contracts",
            "Every sale contract with its customer, development, status and value.",
            "Sales · Contracts",
            [
                new("contract", "Contract", DatasetColumnTypes.Text),
                new("customer", "Customer", DatasetColumnTypes.Text),
                new("development", "Development", DatasetColumnTypes.Text),
                new("status", "Status", DatasetColumnTypes.Text),
                new("contractDate", "Contract date", DatasetColumnTypes.Date),
                new("contractValue", "Contract value", DatasetColumnTypes.Currency)
            ]),
        new("collections-ageing", "Collections ageing",
            "Instalment balances with days overdue so finance can chase the oldest debt first.",
            "Sales · Instalments",
            [
                new("contract", "Contract", DatasetColumnTypes.Text),
                new("instalment", "Instalment", DatasetColumnTypes.Text),
                new("customer", "Customer", DatasetColumnTypes.Text),
                new("dueDate", "Due date", DatasetColumnTypes.Date),
                new("amountDue", "Amount due", DatasetColumnTypes.Currency),
                new("balance", "Balance", DatasetColumnTypes.Currency),
                new("daysOverdue", "Days overdue", DatasetColumnTypes.Number),
                new("status", "Status", DatasetColumnTypes.Text)
            ]),
        new("helpdesk-sla", "Help desk SLA",
            "Support tickets with priority, ownership, resolution deadline and derived SLA state.",
            "Help Desk · Tickets",
            [
                new("ticket", "Ticket", DatasetColumnTypes.Text),
                new("subject", "Subject", DatasetColumnTypes.Text),
                new("priority", "Priority", DatasetColumnTypes.Text),
                new("status", "Status", DatasetColumnTypes.Text),
                new("assignee", "Assignee", DatasetColumnTypes.Text),
                new("resolutionDue", "Resolution due", DatasetColumnTypes.DateTime),
                new("slaState", "SLA", DatasetColumnTypes.Text)
            ]),
        new("workspace-delivery", "Workspace delivery",
            "Projects with site, manager, target date and open task and snag counts.",
            "Workspace · Projects",
            [
                new("project", "Project", DatasetColumnTypes.Text),
                new("projectName", "Project name", DatasetColumnTypes.Text),
                new("site", "Site", DatasetColumnTypes.Text),
                new("manager", "Manager", DatasetColumnTypes.Text),
                new("status", "Status", DatasetColumnTypes.Text),
                new("targetEnd", "Target end", DatasetColumnTypes.Date),
                new("openTasks", "Open tasks", DatasetColumnTypes.Number),
                new("openSnags", "Open snags", DatasetColumnTypes.Number)
            ]),
        new("marketing-performance", "Marketing performance",
            "Campaign budgets, spend, lead generation, conversions and attributed revenue.",
            "Marketing · Campaigns",
            [
                new("campaign", "Campaign", DatasetColumnTypes.Text),
                new("channel", "Channel", DatasetColumnTypes.Text),
                new("status", "Status", DatasetColumnTypes.Text),
                new("budget", "Budget", DatasetColumnTypes.Currency),
                new("spend", "Actual spend", DatasetColumnTypes.Currency),
                new("leads", "Leads", DatasetColumnTypes.Number),
                new("conversions", "Conversions", DatasetColumnTypes.Number),
                new("attributedRevenue", "Attributed revenue", DatasetColumnTypes.Currency)
            ]),
        new("asset-register", "Asset register",
            "Fixed assets with category, location, custodian, purchase cost and status.",
            "Assets · Register",
            [
                new("asset", "Asset", DatasetColumnTypes.Text),
                new("name", "Name", DatasetColumnTypes.Text),
                new("category", "Category", DatasetColumnTypes.Text),
                new("location", "Location", DatasetColumnTypes.Text),
                new("custodian", "Custodian", DatasetColumnTypes.Text),
                new("purchaseDate", "Purchase date", DatasetColumnTypes.Date),
                new("purchaseCost", "Purchase cost", DatasetColumnTypes.Currency),
                new("status", "Status", DatasetColumnTypes.Text)
            ])
    ];

    public static readonly IReadOnlyDictionary<string, DatasetDescriptor> ByCode =
        All.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

    public static bool Contains(string? code) => Find(code) is not null;

    public static DatasetDescriptor? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : ByCode.GetValueOrDefault(code.Trim());

    public static string? Normalize(string? code) => Find(code)?.Code;
}
