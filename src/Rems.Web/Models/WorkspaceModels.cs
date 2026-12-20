namespace Rems.Web.Models;

public sealed record WorkspaceChartPointDto(string Label, decimal Value);

public sealed record ProjectDto(
    Guid Id,
    string Number,
    string Name,
    string Site,
    string? Manager,
    DateOnly StartDate,
    DateOnly TargetEndDate,
    decimal Budget,
    string? Description,
    string? Notes,
    string Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    int TaskCount,
    int OpenTaskCount,
    int SnagCount,
    int OpenSnagCount,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ProjectListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Site,
    string? Manager,
    DateOnly StartDate,
    DateOnly TargetEndDate,
    decimal Budget,
    string Status,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset? CreatedAt);

public sealed record ProjectOptionDto(
    Guid Id,
    string Number,
    string Name,
    string Site,
    string Status);

public sealed record TaskDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    string Title,
    string? Description,
    string? Assignee,
    string Priority,
    DateOnly DueDate,
    string Status,
    string? BlockedReason,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record TaskListItemDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    string Title,
    string? Assignee,
    string Priority,
    DateOnly DueDate,
    string Status,
    DateTimeOffset? ModifiedAt);

public sealed record SnagDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    string Title,
    string? Description,
    string Location,
    string? RaisedBy,
    string? Assignee,
    string Severity,
    DateOnly RaisedDate,
    DateOnly DueDate,
    string Status,
    string? ResolutionNotes,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record SnagListItemDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    string Title,
    string Location,
    string? Assignee,
    string Severity,
    DateOnly DueDate,
    string Status,
    DateTimeOffset? ModifiedAt);

public sealed record SiteDiaryDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    DateOnly EntryDate,
    string Weather,
    int WorkforceCount,
    string WorkDone,
    string? Issues,
    string? Author,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record SiteDiaryListItemDto(
    Guid Id,
    Guid ProjectId,
    string ProjectNumber,
    string ProjectName,
    string Number,
    DateOnly EntryDate,
    string Weather,
    int WorkforceCount,
    string WorkDone,
    string? Author,
    DateTimeOffset? ModifiedAt);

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
