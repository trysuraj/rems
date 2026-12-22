namespace Rems.Core.Access;

public sealed record PermissionDescriptor(
    string Code,
    string ModuleCode,
    string Resource,
    string Action,
    string Description,
    bool IsSensitive = false);

public static class PermissionCatalog
{
    public static readonly IReadOnlyList<PermissionDescriptor> All = Build();

    public static readonly IReadOnlyDictionary<string, PermissionDescriptor> ByCode =
        All.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> CodesForModule(string moduleCode) =>
        All.Where(p => p.ModuleCode.Equals(moduleCode, StringComparison.OrdinalIgnoreCase))
           .Select(p => p.Code)
           .ToArray();

    private static IReadOnlyList<PermissionDescriptor> Build()
    {
        var list = new List<PermissionDescriptor>();

        void Add(string module, string resource, params string[] actions)
        {
            foreach (var action in actions)
            {
                var code = $"{module}.{resource}.{action}";
                list.Add(new PermissionDescriptor(code, module, resource, action,
                    $"{action} {resource.Replace('-', ' ')} in {module}.",
                    IsSensitive: resource == "sensitive"));
            }
        }

        // Platform administration
        Add("core", "users", "read", "create", "update", "delete", "invite", "assign-role", "assign-permission", "assign-module", "revoke-sessions");
        Add("core", "roles", "read", "create", "update", "delete", "clone", "assign");
        Add("core", "permissions", "read", "configure");
        Add("core", "modules", "read", "configure", "assign");
        Add("core", "audit", "read", "export", "verify");
        Add("core", "settings", "read", "configure");
        Add("core", "health", "read");
        Add("core", "files", "read", "upload", "download", "delete");

        // Properties
        Add("properties", "developments", "read", "create", "update", "delete");
        Add("properties", "phases", "read", "create", "update", "delete");
        Add("properties", "blocks", "read", "create", "update", "delete");
        Add("properties", "plots", "read", "create", "update", "delete");
        Add("properties", "units", "read", "create", "update", "delete");
        Add("properties", "reservations", "read", "create", "update", "cancel", "extend", "convert");
        Add("properties", "allocations", "read", "create", "approve");
        Add("properties", "transfers", "read", "create", "approve");
        Add("properties", "handovers", "read", "create", "certify");

        // CRM
        Add("crm", "leads", "read", "create", "update", "delete", "assign", "convert", "import", "export");
        Add("crm", "activities", "read", "create", "update", "delete");
        Add("crm", "opportunities", "read", "create", "update", "delete");
        Add("crm", "inspections", "read", "create", "update", "cancel");
        Add("crm", "pipelines", "read", "configure");
        Add("crm", "teams", "read", "create", "update");

        // Customers (CRM-Plus)
        Add("customers", "customers", "read", "create", "update", "delete", "export", "merge");
        Add("customers", "kyc", "read", "create", "verify");
        Add("customers", "interactions", "read", "create");
        Add("customers", "sensitive", "read");

        // Sales / Revenue Operations (SOR)
        Add("sales", "quotes", "read", "create", "update", "delete", "send", "accept", "reject", "convert");
        Add("sales", "contracts", "read", "create", "update", "delete", "submit", "activate", "suspend", "resume", "cancel", "complete");
        Add("sales", "payment-plans", "read", "preview", "create");
        Add("sales", "instalments", "read", "pay", "waive");
        Add("sales", "discounts", "read", "request", "approve", "reject");
        Add("sales", "targets", "read", "create", "update", "delete");
        Add("sales", "dashboard", "read");
        Add("sales", "lookups", "read");

        // Accounting / Finance (ACC)
        Add("accounting", "accounts", "read", "create", "update");
        Add("accounting", "journals", "read", "create", "post", "delete");
        Add("accounting", "invoices", "read", "create", "issue", "void");
        Add("accounting", "receipts", "read", "create");
        Add("accounting", "reports", "read");
        Add("accounting", "dashboard", "read");
        Add("accounting", "lookups", "read");

        // Procurement / Supply chain (PRC)
        Add("procurement", "vendors", "read", "create", "update");
        Add("procurement", "orders", "read", "create", "issue", "cancel");
        Add("procurement", "receipts", "read", "create");
        Add("procurement", "reports", "read");
        Add("procurement", "dashboard", "read");

        // Inventory / Stores (INV)
        Add("inventory", "stores", "read", "create", "update");
        Add("inventory", "items", "read", "create", "update");
        Add("inventory", "movements", "read", "create");
        Add("inventory", "transfers", "read", "create", "complete");
        Add("inventory", "counts", "read", "create", "complete");
        Add("inventory", "reports", "read");
        Add("inventory", "dashboard", "read");

        // Investment / Fund management (IVS)
        Add("investment", "investors", "read", "create", "update");
        Add("investment", "investments", "read", "create", "update");
        Add("investment", "commitments", "read", "create", "withdraw");
        Add("investment", "calls", "read", "create", "issue", "settle");
        Add("investment", "distributions", "read", "create", "approve", "pay");
        Add("investment", "reports", "read");
        Add("investment", "dashboard", "read");

        // Budgeting / Plans (BUD)
        Add("budgeting", "budgets", "read", "create", "update", "approve", "activate", "close", "cancel");
        Add("budgeting", "reports", "read");
        Add("budgeting", "dashboard", "read");

        // Assets / Fixed-asset register (AST)
        Add("assets", "assets", "read", "create", "update", "dispose");
        Add("assets", "maintenance", "read", "create", "update", "start", "complete", "cancel");
        Add("assets", "dashboard", "read");

        // People / HR (HRM)
        Add("hr", "employees", "read", "create", "update", "suspend", "resume", "exit");
        Add("hr", "departments", "read", "create", "update");
        Add("hr", "leave", "read", "create", "approve", "cancel");
        Add("hr", "timesheets", "read", "create", "update", "submit", "approve");
        Add("hr", "payroll", "read");
        Add("hr", "dashboard", "read");

        // Documents (DOC)
        Add("documents", "documents", "read", "create", "update", "submit", "approve", "reject", "archive", "download");
        Add("documents", "versions", "read", "create");
        Add("documents", "dashboard", "read");

        // Messaging (MSG)
        Add("messaging", "templates", "read", "create", "update", "activate");
        Add("messaging", "messages", "read", "create", "update", "send", "fail", "retry", "cancel");
        Add("messaging", "dashboard", "read");

        // Marketing (MKT)
        Add("marketing", "audiences", "read", "create", "update", "activate");
        Add("marketing", "campaigns", "read", "create", "update", "schedule", "start", "complete", "cancel", "results");
        Add("marketing", "dashboard", "read");

        // Workspace (WSP)
        Add("workspace", "projects", "read", "create", "update", "activate", "hold", "resume", "complete", "cancel");
        Add("workspace", "tasks", "read", "create", "update", "start", "block", "complete", "reopen");
        Add("workspace", "snags", "read", "create", "update", "start", "resolve", "close", "reopen");
        Add("workspace", "diaries", "read", "create", "update", "delete");
        Add("workspace", "dashboard", "read");

        // Help Desk (HLP)
        Add("helpdesk", "tickets", "read", "create", "update", "start", "pend", "resume", "resolve", "close", "reopen", "cancel");
        Add("helpdesk", "knowledge", "read", "create", "update", "publish", "archive");
        Add("helpdesk", "csat", "read", "record");
        Add("helpdesk", "dashboard", "read");

        // Reports (RPT)
        Add("reports", "kpis", "read", "create", "update", "archive", "reactivate");
        Add("reports", "views", "read", "create", "update", "archive", "restore", "export");
        Add("reports", "schedules", "read", "create", "update", "pause", "resume", "run");
        Add("reports", "runs", "read");
        Add("reports", "dashboard", "read");

        // Settings (SET)
        Add("settings", "lookups", "read", "create", "update", "archive", "restore");
        Add("settings", "sequences", "read", "create", "update", "archive", "restore");
        Add("settings", "fields", "read", "create", "update", "archive", "restore");
        Add("settings", "locales", "read", "create", "update", "archive", "restore", "default");
        Add("settings", "dashboard", "read");

        // Every other shipped module gets a read + manage baseline so role composition works
        // before the module is implemented.
        foreach (var module in ModuleCatalog.All.Where(m => !m.IsCore))
        {
            var resource = module.Code switch
            {
                "properties" => null,
                "crm" => null,
                "customers" => null,
                "sales" => null,
                "accounting" => null,
                "procurement" => null,
                "inventory" => null,
                "investment" => null,
                "budgeting" => null,
                "assets" => null,
                "hr" => null,
                "documents" => null,
                "messaging" => null,
                "marketing" => null,
                "workspace" => null,
                "helpdesk" => null,
                "reports" => null,
                "settings" => null,
                _ => module.Code + "-records"
            };

            if (resource is null) continue;

            var moduleKey = module.Code;
            if (moduleKey == "hr") moduleKey = "hr";

            Add(moduleKey, resource, "read", "create", "update", "delete", "export", "configure");
        }

        return list
            .GroupBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(p => p.ModuleCode)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToArray();
    }
}
