namespace Rems.Core.Access;

/// <summary>Static catalogue of every module the platform ships. Seeded into the database on startup.</summary>
public sealed record ModuleDescriptor(
    string Code,
    string ShortCode,
    string Name,
    string Description,
    string Icon,
    string Route,
    int SortOrder,
    bool IsCore = false);

public static class ModuleCatalog
{
    public static readonly IReadOnlyList<ModuleDescriptor> All =
    [
        new("core",        "SYS", "Administration", "Users, roles, permissions, branding and audit evidence.", "shield-check", "/admin", 0, IsCore: true),
        new("properties",  "PRP", "Properties",     "Developments, plots, pricing, reservations and handover.", "buildings", "/properties", 10),
        new("crm",         "CRM", "CRM",            "Leads, pipelines, activities and inspections.", "person-lines-fill", "/crm", 20),
        new("customers",   "CRX", "Customers",      "Customer 360, contracts and portal accounts.", "people-fill", "/customers", 30),
        new("sales",       "SOR", "Sales",          "Quotations, contracts and revenue operations.", "receipt", "/sales", 40),
        new("accounting",  "ACC", "Accounting",     "Journals, ledgers, receivables and period close.", "calculator", "/accounting", 50),
        new("procurement", "PRC", "Procurement",    "Vendors, RFQs, purchase orders and goods receipt.", "cart", "/procurement", 60),
        new("inventory",   "INV", "Inventory",      "Stores, items, issues, transfers and counts.", "box-seam", "/inventory", 70),
        new("investment",  "IVS", "Investment",     "Investors, capital calls and distributions.", "graph-up-arrow", "/investment", 80),
        new("budgeting",   "BUD", "Budgeting",      "Budgets, forecasts and variance analysis.", "wallet2", "/budgeting", 90),
        new("assets",      "AST", "Assets",         "Asset register, maintenance and depreciation.", "tools", "/assets", 100),
        new("hr",          "HRM", "People",         "Employees, leave, timesheets and payroll prep.", "person-badge", "/people", 110),
        new("documents",   "DOC", "Documents",      "Document library, versions and e-signature.", "folder2-open", "/documents", 120),
        new("messaging",   "MSG", "Messaging",      "Email, SMS and notification templates.", "chat-dots", "/messaging", 130),
        new("marketing",   "MKT", "Marketing",      "Campaigns, audiences and attribution.", "megaphone", "/marketing", 140),
        new("workspace",   "WSP", "Workspace",      "Projects, tasks, snags and site diaries.", "kanban", "/workspace", 150),
        new("helpdesk",    "HLP", "Help Desk",      "Tickets, SLA, knowledge base and CSAT.", "life-preserver", "/helpdesk", 160),
        new("reports",     "RPT", "Reports",        "KPI library, saved views and scheduled exports.", "bar-chart", "/reports", 170),
        new("settings",    "SET", "Settings",       "Lookups, custom fields, sequences and localisation.", "gear", "/settings", 180)
    ];

    public static readonly IReadOnlyDictionary<string, ModuleDescriptor> ByCode =
        All.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
}
