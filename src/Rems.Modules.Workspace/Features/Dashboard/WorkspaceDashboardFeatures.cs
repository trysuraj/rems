using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.Workspace.Features.Projects;
using Rems.Modules.Workspace.Features.Snags;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Workspace.Features.Dashboard;

public sealed record WorkspaceChartPointDto(string Label, decimal Value);

public sealed record WorkspaceDashboardDto(
    int TotalProjects,
    int PlannedProjects,
    int ActiveProjects,
    int OnHoldProjects,
    int CompletedProjects,
    decimal TotalBudget,
    decimal ActiveBudget,
    int TotalTasks,
    int OpenTasks,
    int BlockedTasks,
    int CompletedTasks,
    int TotalSnags,
    int OpenSnags,
    int ResolvedSnags,
    int CriticalSnags,
    int TotalDiaries,
    int DiariesThisMonth,
    DateOnly AsOf,
    IReadOnlyList<WorkspaceChartPointDto> ProjectsByStatus,
    IReadOnlyList<WorkspaceChartPointDto> TasksByStatus,
    IReadOnlyList<WorkspaceChartPointDto> OpenSnagsBySeverity,
    IReadOnlyList<WorkspaceChartPointDto> DiariesByMonth,
    IReadOnlyList<ProjectListItemDto> RecentProjects,
    IReadOnlyList<SnagListItemDto> PrioritySnags);

public sealed record GetWorkspaceDashboardQuery : IQuery<WorkspaceDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.dashboard.read";
}

internal sealed class GetWorkspaceDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetWorkspaceDashboardQuery, WorkspaceDashboardDto>
{
    public async Task<WorkspaceDashboardDto> Handle(
        GetWorkspaceDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var projects = await db.Set<WorkspaceProject>().AsNoTracking().ToListAsync(cancellationToken);
        var tasks = await db.Set<ProjectTask>().AsNoTracking()
            .Select(t => new { t.Status })
            .ToListAsync(cancellationToken);
        var snags = await db.Set<Snag>().AsNoTracking()
            .Select(s => new { s.Status, s.Severity })
            .ToListAsync(cancellationToken);
        var diaryDates = await db.Set<SiteDiary>().AsNoTracking()
            .Select(d => new { d.EntryDate })
            .ToListAsync(cancellationToken);

        var projectsByStatus = projects
            .GroupBy(p => p.Status.ToString())
            .Select(g => new WorkspaceChartPointDto(g.Key, g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToArray();

        var taskStatuses = new[]
        {
            WorkTaskStatus.Todo, WorkTaskStatus.InProgress, WorkTaskStatus.Blocked, WorkTaskStatus.Done
        };
        var tasksByStatus = taskStatuses
            .Select(status => new WorkspaceChartPointDto(
                WorkTaskStatusLabel(status),
                tasks.Count(t => t.Status == status)))
            .ToArray();

        var openSnags = snags.Where(s => s.Status is SnagStatus.Open or SnagStatus.InProgress).ToArray();
        var severityOrder = new[]
        {
            SnagSeverity.Critical, SnagSeverity.High, SnagSeverity.Medium, SnagSeverity.Low
        };
        var openBySeverity = severityOrder
            .Select(severity => new WorkspaceChartPointDto(
                severity.ToString(),
                openSnags.Count(s => s.Severity == severity)))
            .ToArray();

        var year = today.Year;
        var diaryMonths = diaryDates
            .Where(d => d.EntryDate.Year == year)
            .GroupBy(d => d.EntryDate.Month)
            .ToDictionary(g => g.Key, g => g.Count());
        var diariesByMonth = Enumerable.Range(1, 12)
            .Select(month => new WorkspaceChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                diaryMonths.GetValueOrDefault(month)))
            .ToArray();

        var recentProjects = projects
            .OrderByDescending(p => p.ModifiedAt ?? p.CreatedAt)
            .ThenByDescending(p => p.Number)
            .Take(5)
            .Select(ProjectProjection.ListItem)
            .ToArray();

        var prioritySnags = await db.Set<Snag>().AsNoTracking()
            .Include(s => s.Project)
            .Where(s => s.Status == SnagStatus.Open || s.Status == SnagStatus.InProgress)
            .OrderByDescending(s => s.Severity)
            .ThenBy(s => s.DueDate)
            .ThenByDescending(s => s.Number)
            .Take(5)
            .ToListAsync(cancellationToken);

        return new WorkspaceDashboardDto(
            projects.Count,
            projects.Count(p => p.Status == ProjectStatus.Planned),
            projects.Count(p => p.Status == ProjectStatus.Active),
            projects.Count(p => p.Status == ProjectStatus.OnHold),
            projects.Count(p => p.Status == ProjectStatus.Completed),
            projects.Sum(p => p.Budget),
            projects.Where(p => p.Status == ProjectStatus.Active).Sum(p => p.Budget),
            tasks.Count,
            tasks.Count(t => t.Status != WorkTaskStatus.Done),
            tasks.Count(t => t.Status == WorkTaskStatus.Blocked),
            tasks.Count(t => t.Status == WorkTaskStatus.Done),
            snags.Count,
            openSnags.Length,
            snags.Count(s => s.Status == SnagStatus.Resolved),
            openSnags.Count(s => s.Severity == SnagSeverity.Critical),
            diaryDates.Count,
            diaryDates.Count(d => d.EntryDate.Year == today.Year && d.EntryDate.Month == today.Month),
            today,
            projectsByStatus,
            tasksByStatus,
            openBySeverity,
            diariesByMonth,
            recentProjects,
            prioritySnags.Select(SnagProjection.ListItem).ToArray());
    }

    private static string WorkTaskStatusLabel(WorkTaskStatus status) => status switch
    {
        WorkTaskStatus.Todo => "To do",
        WorkTaskStatus.InProgress => "In progress",
        _ => status.ToString()
    };
}
