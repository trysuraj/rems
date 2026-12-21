using System.Text.Json;

namespace Rems.Web.Models;

public sealed record ReportChartPointDto(string Label, int Value);

public sealed record KpiDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Description,
    string Metric,
    string MetricName,
    string Unit,
    string Source,
    string Direction,
    decimal? TargetValue,
    decimal? CurrentValue,
    string Health,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ReportMetricOptionDto(
    string Code,
    string Name,
    string Unit,
    string Source,
    string Description);

public sealed record KpiCatalogDto(
    IReadOnlyList<string> Categories,
    IReadOnlyList<ReportMetricOptionDto> Metrics,
    IReadOnlyList<string> Directions);

public sealed record SavedViewDto(
    Guid Id,
    string Number,
    string Name,
    string? Description,
    string Dataset,
    string DatasetName,
    string Owner,
    bool IsShared,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ReportDatasetColumnDto(string Key, string Label, string Type);

public sealed record ReportDatasetDto(
    string Code,
    string Name,
    string Description,
    string Source,
    IReadOnlyList<ReportDatasetColumnDto> Columns);

public sealed record ReportDatasetResultDto(
    string Dataset,
    string Name,
    IReadOnlyList<ReportDatasetColumnDto> Columns,
    IReadOnlyList<Dictionary<string, JsonElement>> Rows,
    int RowCount,
    DateTimeOffset GeneratedAt);

public sealed record ReportScheduleDto(
    Guid Id,
    string Number,
    string Name,
    string Dataset,
    string DatasetName,
    string Format,
    string Frequency,
    string Recipients,
    string Status,
    DateTimeOffset? NextRunAt,
    DateTimeOffset? LastRunAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ReportRunDto(
    Guid Id,
    Guid ScheduleId,
    string ScheduleNumber,
    string ScheduleName,
    string Dataset,
    string DatasetName,
    string Format,
    string Frequency,
    string Recipients,
    int RowCount,
    DateTimeOffset RunAt,
    string? TriggeredBy,
    DateTimeOffset? CreatedAt);

public sealed record ReportsDashboardDto(
    int TotalKpis,
    int ActiveKpis,
    int ArchivedKpis,
    int KpisOnTrack,
    int KpisOffTrack,
    int KpisNoTarget,
    int TotalViews,
    int ActiveViews,
    int ArchivedViews,
    int SharedViews,
    int TotalSchedules,
    int ActiveSchedules,
    int PausedSchedules,
    int TotalRuns,
    int RunsThisMonth,
    DateOnly AsOf,
    IReadOnlyList<ReportChartPointDto> KpisByCategory,
    IReadOnlyList<ReportChartPointDto> KpiHealth,
    IReadOnlyList<ReportChartPointDto> SchedulesByFrequency,
    IReadOnlyList<ReportChartPointDto> RunsByMonth,
    IReadOnlyList<KpiDto> PriorityKpis,
    IReadOnlyList<ReportRunDto> RecentRuns);
