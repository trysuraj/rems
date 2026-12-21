using System.Data;
using Dapper;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Reports.Features.Evaluation;

public sealed record ReportDatasetColumnDto(string Key, string Label, string Type);

public sealed record ReportDatasetResultDto(
    string Dataset,
    string Name,
    IReadOnlyList<ReportDatasetColumnDto> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int RowCount,
    DateTimeOffset GeneratedAt);

/// <summary>
/// Executes the whitelisted, parameterised read-only SQL behind live KPI metrics and report
/// datasets. Callers only ever pass a catalogue code; no SQL is accepted from the client.
/// </summary>
public sealed class ReportQueryRunner(ISqlConnectionFactory connections, IClock clock)
{
    private static readonly IReadOnlyDictionary<string, string> MetricSql = BuildMetricSql();
    private static readonly IReadOnlyDictionary<string, string> DatasetSql = BuildDatasetSql();

    public async Task<decimal?> EvaluateMetricAsync(string metric, CancellationToken cancellationToken)
    {
        var code = MetricCatalog.Normalize(metric);
        if (code is null) return null;
        var values = await EvaluateMetricsAsync([code], cancellationToken);
        return values.TryGetValue(code, out var value) ? value : null;
    }

    public async Task<IReadOnlyDictionary<string, decimal>> EvaluateMetricsAsync(
        IEnumerable<string> metrics,
        CancellationToken cancellationToken)
    {
        var codes = metrics
            .Select(MetricCatalog.Normalize)
            .Where(code => code is not null)
            .Select(code => code!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var result = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (codes.Length == 0) return result;

        using var connection = connections.Create();
        if (connection.State != ConnectionState.Open) connection.Open();

        var parameters = Parameters();
        foreach (var code in codes)
        {
            if (!MetricSql.TryGetValue(code, out var sql)) continue;
            var raw = await connection.ExecuteScalarAsync<decimal?>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
            result[code] = RoundMetric(code, raw ?? 0m);
        }

        return result;
    }

    public async Task<ReportDatasetResultDto> QueryDatasetAsync(
        string dataset,
        CancellationToken cancellationToken)
    {
        var descriptor = DatasetCatalog.Find(dataset)
            ?? throw new DomainException("reports.dataset.unknown", "Select a valid report dataset.");
        if (!DatasetSql.TryGetValue(descriptor.Code, out var sql))
            throw new DomainException("reports.dataset.unknown", "Select a valid report dataset.");

        using var connection = connections.Create();
        if (connection.State != ConnectionState.Open) connection.Open();

        var rawRows = await connection.QueryAsync(
            new CommandDefinition(sql, Parameters(), cancellationToken: cancellationToken));

        var rows = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var rawRow in rawRows)
        {
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in (IDictionary<string, object?>)rawRow)
            {
                values[pair.Key] = NormalizeValue(pair.Value);
            }

            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in descriptor.Columns)
            {
                row[column.Key] = values.TryGetValue(column.Key, out var value) ? value : null;
            }
            rows.Add(row);
        }

        return new ReportDatasetResultDto(
            descriptor.Code,
            descriptor.Name,
            descriptor.Columns.Select(c => new ReportDatasetColumnDto(c.Key, c.Label, c.Type)).ToArray(),
            rows,
            rows.Count,
            clock.UtcNow);
    }

    public async Task<int> CountDatasetRowsAsync(string dataset, CancellationToken cancellationToken) =>
        (await QueryDatasetAsync(dataset, cancellationToken)).RowCount;

    private object Parameters() => new
    {
        Today = clock.Today.ToDateTime(TimeOnly.MinValue),
        Now = clock.UtcNow
    };

    private static decimal RoundMetric(string code, decimal value) =>
        MetricCatalog.Find(code)?.Unit switch
        {
            MetricUnits.Percent => Math.Round(value, 1, MidpointRounding.AwayFromZero),
            MetricUnits.Currency => Math.Round(value, 2, MidpointRounding.AwayFromZero),
            MetricUnits.Score => Math.Round(value, 2, MidpointRounding.AwayFromZero),
            _ => Math.Round(value, 0, MidpointRounding.AwayFromZero)
        };

    private static object? NormalizeValue(object? value) => value is null or DBNull ? null : value;

    private static IReadOnlyDictionary<string, string> BuildMetricSql() =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["sales.contract_value"] =
                "SELECT CAST(COALESCE(SUM(ContractValue), 0) AS decimal(18,2)) FROM sor.Contracts WHERE IsDeleted = 0 AND Status = 'Active'",

            ["sales.collections_outstanding"] =
                "SELECT CAST(COALESCE(SUM(AmountDue - AmountPaid), 0) AS decimal(18,2)) FROM sor.Instalments WHERE IsDeleted = 0 AND Status <> 'Paid'",

            ["sales.collections_overdue"] =
                "SELECT CAST(COALESCE(SUM(AmountDue - AmountPaid), 0) AS decimal(18,2)) FROM sor.Instalments WHERE IsDeleted = 0 AND Status <> 'Paid' AND DueDate < @Today",

            ["sales.pipeline_value"] =
                "SELECT CAST(COALESCE(SUM(Amount * Probability / 100.0), 0) AS decimal(18,2)) FROM crm.Opportunities WHERE IsDeleted = 0 AND Stage NOT IN ('Won', 'Lost')",

            ["properties.plots_sold"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM prop.Plots WHERE IsDeleted = 0 AND Status = 'Sold'",

            ["properties.plots_available"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM prop.Plots WHERE IsDeleted = 0 AND Status = 'Available'",

            ["customers.active"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM crx.Customers WHERE IsDeleted = 0 AND Status = 'Active'",

            ["helpdesk.open_tickets"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM helpdesk.Tickets WHERE IsDeleted = 0 AND Status IN ('New', 'InProgress', 'Pending')",

            ["helpdesk.sla_compliance"] = """
                WITH sla AS (
                    SELECT
                        CASE WHEN Status IN ('Resolved', 'Closed')
                                  AND ResolvedAt IS NOT NULL
                                  AND ResolvedAt <= ResolutionDueAt THEN 1 ELSE 0 END AS Met,
                        CASE
                            WHEN Status IN ('Resolved', 'Closed')
                                 AND (ResolvedAt IS NULL OR ResolvedAt > ResolutionDueAt) THEN 1
                            WHEN Status NOT IN ('Resolved', 'Closed', 'Cancelled')
                                 AND ((FirstRespondedAt IS NULL AND @Now > ResponseDueAt)
                                      OR @Now > ResolutionDueAt) THEN 1
                            ELSE 0
                        END AS Breached
                    FROM helpdesk.Tickets
                    WHERE IsDeleted = 0 AND Status <> 'Cancelled'
                )
                SELECT CAST(COALESCE(ROUND(SUM(Met) * 100.0 / NULLIF(SUM(Met) + SUM(Breached), 0), 1), 0) AS decimal(18,2))
                FROM sla
                """,

            ["helpdesk.csat_average"] =
                "SELECT CAST(COALESCE(ROUND(AVG(CAST(Rating AS decimal(9,2))), 2), 0) AS decimal(18,2)) FROM helpdesk.CsatResponses WHERE IsDeleted = 0",

            ["workspace.open_snags"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM workspace.Snags WHERE IsDeleted = 0 AND Status IN ('Open', 'InProgress')",

            ["workspace.active_projects"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM workspace.Projects WHERE IsDeleted = 0 AND Status = 'Active'",

            ["marketing.attributed_revenue"] =
                "SELECT CAST(COALESCE(SUM(AttributedRevenue), 0) AS decimal(18,2)) FROM marketing.Campaigns WHERE IsDeleted = 0",

            ["assets.register_cost"] =
                "SELECT CAST(COALESCE(SUM(PurchaseCost), 0) AS decimal(18,2)) FROM ast.Assets WHERE IsDeleted = 0 AND Status <> 'Disposed'",

            ["crm.leads_won"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM crm.Leads WHERE IsDeleted = 0 AND Status = 'Won'",

            ["hr.headcount"] =
                "SELECT CAST(COUNT(*) AS decimal(18,2)) FROM hr.Employees WHERE IsDeleted = 0 AND Status = 'Active'"
        };

    private static IReadOnlyDictionary<string, string> BuildDatasetSql() =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["sales-contracts"] = """
                SELECT c.Number AS [contract],
                       COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(cu.FirstName, ' ', cu.LastName))), ''), cu.CompanyName, cu.Number) AS [customer],
                       d.Name AS [development],
                       c.Status AS [status],
                       CONVERT(varchar(10), c.ContractDate, 23) AS [contractDate],
                       c.ContractValue AS [contractValue]
                FROM sor.Contracts c
                LEFT JOIN crx.Customers cu ON cu.Id = c.CustomerId
                LEFT JOIN prop.Developments d ON d.Id = c.DevelopmentId
                WHERE c.IsDeleted = 0
                ORDER BY c.Number
                """,

            ["collections-ageing"] = """
                SELECT c.Number AS [contract],
                       CONCAT('Instalment ', i.Number) AS [instalment],
                       COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(cu.FirstName, ' ', cu.LastName))), ''), cu.CompanyName, cu.Number) AS [customer],
                       CONVERT(varchar(10), i.DueDate, 23) AS [dueDate],
                       i.AmountDue AS [amountDue],
                       CAST(i.AmountDue - i.AmountPaid AS decimal(18,2)) AS [balance],
                       CASE WHEN i.Status <> 'Paid' AND i.DueDate < @Today
                            THEN DATEDIFF(day, i.DueDate, @Today) ELSE 0 END AS [daysOverdue],
                       i.Status AS [status]
                FROM sor.Instalments i
                INNER JOIN sor.Contracts c ON c.Id = i.ContractId
                LEFT JOIN crx.Customers cu ON cu.Id = c.CustomerId
                WHERE i.IsDeleted = 0 AND c.IsDeleted = 0
                ORDER BY i.DueDate, c.Number, i.Number
                """,

            ["helpdesk-sla"] = """
                SELECT t.Number AS [ticket],
                       t.Subject AS [subject],
                       t.Priority AS [priority],
                       t.Status AS [status],
                       t.Assignee AS [assignee],
                       CONVERT(varchar(16), SWITCHOFFSET(t.ResolutionDueAt, 0), 120) AS [resolutionDue],
                       CASE
                           WHEN t.Status = 'Cancelled' THEN 'Closed'
                           WHEN t.Status IN ('Resolved', 'Closed') THEN
                               CASE WHEN t.ResolvedAt IS NOT NULL AND t.ResolvedAt <= t.ResolutionDueAt
                                    THEN 'Met' ELSE 'Breached' END
                           WHEN (t.FirstRespondedAt IS NULL AND @Now > t.ResponseDueAt)
                                OR @Now > t.ResolutionDueAt THEN 'Breached'
                           ELSE 'On track'
                       END AS [slaState]
                FROM helpdesk.Tickets t
                WHERE t.IsDeleted = 0
                ORDER BY t.Number
                """,

            ["workspace-delivery"] = """
                SELECT p.Number AS [project],
                       p.Name AS [projectName],
                       p.Site AS [site],
                       p.Manager AS [manager],
                       p.Status AS [status],
                       CONVERT(varchar(10), p.TargetEndDate, 23) AS [targetEnd],
                       (SELECT COUNT(*) FROM workspace.Tasks t
                         WHERE t.ProjectId = p.Id AND t.IsDeleted = 0 AND t.Status <> 'Done') AS [openTasks],
                       (SELECT COUNT(*) FROM workspace.Snags s
                         WHERE s.ProjectId = p.Id AND s.IsDeleted = 0 AND s.Status IN ('Open', 'InProgress')) AS [openSnags]
                FROM workspace.Projects p
                WHERE p.IsDeleted = 0
                ORDER BY p.Number
                """,

            ["marketing-performance"] = """
                SELECT m.Number AS [campaign],
                       m.Channel AS [channel],
                       m.Status AS [status],
                       m.Budget AS [budget],
                       m.ActualSpend AS [spend],
                       m.LeadsGenerated AS [leads],
                       m.Conversions AS [conversions],
                       m.AttributedRevenue AS [attributedRevenue]
                FROM marketing.Campaigns m
                WHERE m.IsDeleted = 0
                ORDER BY m.Number
                """,

            ["asset-register"] = """
                SELECT a.Number AS [asset],
                       a.Name AS [name],
                       a.Category AS [category],
                       a.Location AS [location],
                       a.Custodian AS [custodian],
                       CONVERT(varchar(10), a.PurchaseDate, 23) AS [purchaseDate],
                       a.PurchaseCost AS [purchaseCost],
                       a.Status AS [status]
                FROM ast.Assets a
                WHERE a.IsDeleted = 0
                ORDER BY a.Number
                """
        };
}
