using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Evaluation;
using Rems.Modules.Reports.Features.Kpis;
using Rems.Modules.Reports.Features.Runs;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Reports.Features.Dashboard;

public sealed record ReportChartPointDto(string Label, int Value);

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

public sealed record GetReportsDashboardQuery : IQuery<ReportsDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.dashboard.read";
}

internal sealed class GetReportsDashboardHandler(
    IApplicationDbContext db,
    IClock clock,
    ReportQueryRunner runner)
    : IQueryHandler<GetReportsDashboardQuery, ReportsDashboardDto>
{
    public async Task<ReportsDashboardDto> Handle(
        GetReportsDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var kpis = await db.Set<KpiDefinition>().AsNoTracking().ToListAsync(cancellationToken);
        var views = await db.Set<SavedReportView>().AsNoTracking()
            .Select(v => new { v.Status, v.IsShared })
            .ToListAsync(cancellationToken);
        var schedules = await db.Set<ReportSchedule>().AsNoTracking()
            .Select(s => new { s.Frequency, s.Status })
            .ToListAsync(cancellationToken);
        var runs = await db.Set<ReportRun>().AsNoTracking().ToListAsync(cancellationToken);

        var activeKpis = kpis.Where(k => k.Status == KpiStatus.Active).ToList();
        var metricValues = await runner.EvaluateMetricsAsync(activeKpis.Select(k => k.Metric), cancellationToken);
        var activeDtos = activeKpis
            .Select(k => KpiProjection.Detail(k,
                metricValues.TryGetValue(k.Metric, out var current) ? current : null))
            .ToArray();

        static int HealthRank(KpiDto kpi) => kpi.Health switch
        {
            "Off track" => 0,
            "No target" => 1,
            _ => 2
        };

        var priorityKpis = activeDtos
            .OrderBy(HealthRank)
            .ThenBy(k => k.Name, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();

        var kpisByCategory = KpiCategories.All
            .Select(category => new ReportChartPointDto(
                category,
                activeKpis.Count(k => k.Category == category)))
            .ToArray();

        var kpiHealth = new[]
        {
            new ReportChartPointDto("On track", activeDtos.Count(k => k.Health == "On track")),
            new ReportChartPointDto("Off track", activeDtos.Count(k => k.Health == "Off track")),
            new ReportChartPointDto("No target", activeDtos.Count(k => k.Health == "No target"))
        };

        var schedulesByFrequency = new[]
        {
            ScheduleFrequency.Daily, ScheduleFrequency.Weekly, ScheduleFrequency.Monthly
        }
            .Select(frequency => new ReportChartPointDto(
                frequency.ToString(),
                schedules.Count(s => s.Frequency == frequency)))
            .ToArray();

        var year = today.Year;
        var runsByMonth = Enumerable.Range(1, 12)
            .Select(month => new ReportChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                runs.Count(r => r.RunAt.Year == year && r.RunAt.Month == month)))
            .ToArray();

        var recentRuns = runs
            .OrderByDescending(r => r.RunAt)
            .ThenByDescending(r => r.ScheduleNumber)
            .Take(5)
            .Select(RunProjection.Detail)
            .ToArray();

        var runsThisMonth = runs.Count(r => r.RunAt.Year == today.Year && r.RunAt.Month == today.Month);

        return new ReportsDashboardDto(
            kpis.Count,
            activeKpis.Count,
            kpis.Count - activeKpis.Count,
            activeDtos.Count(k => k.Health == "On track"),
            activeDtos.Count(k => k.Health == "Off track"),
            activeDtos.Count(k => k.Health == "No target"),
            views.Count,
            views.Count(v => v.Status == SavedViewStatus.Active),
            views.Count(v => v.Status == SavedViewStatus.Archived),
            views.Count(v => v.IsShared),
            schedules.Count,
            schedules.Count(s => s.Status == ScheduleStatus.Active),
            schedules.Count(s => s.Status == ScheduleStatus.Paused),
            runs.Count,
            runsThisMonth,
            today,
            kpisByCategory,
            kpiHealth,
            schedulesByFrequency,
            runsByMonth,
            priorityKpis,
            recentRuns);
    }
}
