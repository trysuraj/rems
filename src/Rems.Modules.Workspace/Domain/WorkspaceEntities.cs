using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Workspace.Domain;

public enum ProjectStatus { Planned, Active, OnHold, Completed, Cancelled }

public enum TaskPriority { Low, Medium, High, Critical }

public enum WorkTaskStatus { Todo, InProgress, Blocked, Done }

public enum SnagSeverity { Low, Medium, High, Critical }

public enum SnagStatus { Open, InProgress, Resolved, Closed }

public enum DiaryWeather { Sunny, Cloudy, Rainy, Windy }

/// <summary>
/// A delivery project tracked by the workspace team. Projects move through
/// Planned -> Active -> Completed, may be placed OnHold while active, and can be cancelled
/// from any open state. Codes are generated as PRJ-YYYY-####.
/// </summary>
public sealed class WorkspaceProject : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxNameLength = 140;
    public const int MaxSiteLength = 160;
    public const int MaxManagerLength = 120;
    public const int MaxDescriptionLength = 600;
    public const int MaxNotesLength = 600;
    public const int MaxCancelReasonLength = 300;

    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Site { get; set; } = string.Empty;
    public string? Manager { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly TargetEndDate { get; set; }
    public decimal Budget { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public static WorkspaceProject Create(
        string number,
        string name,
        string site,
        string? manager,
        DateOnly startDate,
        DateOnly targetEndDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("workspace.project.number", "A project number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("workspace.project.number",
                $"The project number must be {MaxNumberLength} characters or fewer.");

        Validate(name, site, manager, startDate, targetEndDate, budget, description, notes);

        return new WorkspaceProject
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Site = site.Trim(),
            Manager = Clean(manager),
            StartDate = startDate,
            TargetEndDate = targetEndDate,
            Budget = budget,
            Description = Clean(description),
            Notes = Clean(notes),
            Status = ProjectStatus.Planned
        };
    }

    public void Update(
        string name,
        string site,
        string? manager,
        DateOnly startDate,
        DateOnly targetEndDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            throw new DomainException("workspace.project.locked",
                "Completed or cancelled projects cannot be edited.");

        Validate(name, site, manager, startDate, targetEndDate, budget, description, notes);

        Name = name.Trim();
        Site = site.Trim();
        Manager = Clean(manager);
        StartDate = startDate;
        TargetEndDate = targetEndDate;
        Budget = budget;
        Description = Clean(description);
        Notes = Clean(notes);
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status != ProjectStatus.Planned)
            throw new DomainException("workspace.project.cannot_activate",
                "Only a planned project can be activated.");

        Status = ProjectStatus.Active;
        StartedAt = now;
    }

    public void Hold()
    {
        if (Status != ProjectStatus.Active)
            throw new DomainException("workspace.project.cannot_hold",
                "Only an active project can be placed on hold.");

        Status = ProjectStatus.OnHold;
    }

    public void Resume()
    {
        if (Status != ProjectStatus.OnHold)
            throw new DomainException("workspace.project.cannot_resume",
                "Only a project on hold can be resumed.");

        Status = ProjectStatus.Active;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != ProjectStatus.Active)
            throw new DomainException("workspace.project.cannot_complete",
                "Only an active project can be completed.");

        Status = ProjectStatus.Completed;
        CompletedAt = now;
    }

    public void Cancel(DateTimeOffset now, string? reason)
    {
        if (Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            throw new DomainException("workspace.project.cannot_cancel",
                "Only a planned, active or on-hold project can be cancelled.");

        var cleanReason = Clean(reason);
        if (cleanReason is { Length: > MaxCancelReasonLength })
            throw new DomainException("workspace.project.cancel_reason",
                $"The cancellation reason must be {MaxCancelReasonLength} characters or fewer.");

        Status = ProjectStatus.Cancelled;
        CancelledAt = now;
        CancelReason = cleanReason ?? "Cancelled by user.";
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string name,
        string site,
        string? manager,
        DateOnly startDate,
        DateOnly targetEndDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("workspace.project.name", "A project name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("workspace.project.name",
                $"The project name must be {MaxNameLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(site))
            throw new DomainException("workspace.project.site", "A site or location is required.");
        if (site.Trim().Length > MaxSiteLength)
            throw new DomainException("workspace.project.site",
                $"The site must be {MaxSiteLength} characters or fewer.");
        if (manager is not null && manager.Trim().Length > MaxManagerLength)
            throw new DomainException("workspace.project.manager",
                $"The manager must be {MaxManagerLength} characters or fewer.");
        if (startDate == default || targetEndDate == default)
            throw new DomainException("workspace.project.dates", "Enter a valid start and target end date.");
        if (targetEndDate < startDate)
            throw new DomainException("workspace.project.dates",
                "The target end date cannot be before the start date.");
        if (budget < 0)
            throw new DomainException("workspace.project.budget", "Budget cannot be negative.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("workspace.project.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (notes is not null && notes.Trim().Length > MaxNotesLength)
            throw new DomainException("workspace.project.notes",
                $"The notes must be {MaxNotesLength} characters or fewer.");
    }
}

/// <summary>
/// A task on a workspace project. Tasks move Todo -> InProgress -> Done, may be blocked
/// while in progress and reopened from Done. Codes are generated as TSK-YYYY-####.
/// </summary>
public sealed class ProjectTask : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxTitleLength = 160;
    public const int MaxDescriptionLength = 600;
    public const int MaxAssigneeLength = 120;
    public const int MaxBlockedReasonLength = 300;

    public Guid ProjectId { get; set; }
    public WorkspaceProject? Project { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Assignee { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateOnly DueDate { get; set; }
    public WorkTaskStatus Status { get; set; } = WorkTaskStatus.Todo;
    public string? BlockedReason { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public static ProjectTask Create(
        Guid projectId,
        string number,
        string title,
        string? description,
        string? assignee,
        TaskPriority priority,
        DateOnly dueDate)
    {
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.task.project", "Select a project for the task.");
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("workspace.task.number", "A task number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("workspace.task.number",
                $"The task number must be {MaxNumberLength} characters or fewer.");

        Validate(title, description, assignee, priority, dueDate);

        return new ProjectTask
        {
            ProjectId = projectId,
            Number = number.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Description = Clean(description),
            Assignee = Clean(assignee),
            Priority = priority,
            DueDate = dueDate,
            Status = WorkTaskStatus.Todo
        };
    }

    public void Update(
        Guid projectId,
        string title,
        string? description,
        string? assignee,
        TaskPriority priority,
        DateOnly dueDate)
    {
        if (Status == WorkTaskStatus.Done)
            throw new DomainException("workspace.task.locked", "Completed tasks cannot be edited.");
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.task.project", "Select a project for the task.");

        Validate(title, description, assignee, priority, dueDate);

        ProjectId = projectId;
        Title = title.Trim();
        Description = Clean(description);
        Assignee = Clean(assignee);
        Priority = priority;
        DueDate = dueDate;
    }

    public void Start()
    {
        if (Status != WorkTaskStatus.Todo)
            throw new DomainException("workspace.task.cannot_start",
                "Only a task in the todo column can be started.");

        Status = WorkTaskStatus.InProgress;
    }

    public void Block(string? reason)
    {
        if (Status != WorkTaskStatus.InProgress)
            throw new DomainException("workspace.task.cannot_block",
                "Only an in-progress task can be blocked.");

        var cleanReason = Clean(reason);
        if (cleanReason is null)
            throw new DomainException("workspace.task.blocked_reason", "A blocked reason is required.");
        if (cleanReason.Length > MaxBlockedReasonLength)
            throw new DomainException("workspace.task.blocked_reason",
                $"The blocked reason must be {MaxBlockedReasonLength} characters or fewer.");

        Status = WorkTaskStatus.Blocked;
        BlockedReason = cleanReason;
    }

    public void Unblock()
    {
        if (Status != WorkTaskStatus.Blocked)
            throw new DomainException("workspace.task.not_blocked",
                "Only a blocked task can be unblocked.");

        Status = WorkTaskStatus.InProgress;
        BlockedReason = null;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != WorkTaskStatus.InProgress)
            throw new DomainException("workspace.task.cannot_complete",
                "Only an in-progress task can be completed.");

        Status = WorkTaskStatus.Done;
        CompletedAt = now;
        BlockedReason = null;
    }

    public void Reopen()
    {
        if (Status != WorkTaskStatus.Done)
            throw new DomainException("workspace.task.not_done", "Only a completed task can be reopened.");

        Status = WorkTaskStatus.InProgress;
        CompletedAt = null;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string title,
        string? description,
        string? assignee,
        TaskPriority priority,
        DateOnly dueDate)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("workspace.task.title", "A task title is required.");
        if (title.Trim().Length > MaxTitleLength)
            throw new DomainException("workspace.task.title",
                $"The task title must be {MaxTitleLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("workspace.task.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (assignee is not null && assignee.Trim().Length > MaxAssigneeLength)
            throw new DomainException("workspace.task.assignee",
                $"The assignee must be {MaxAssigneeLength} characters or fewer.");
        if (!Enum.IsDefined(priority))
            throw new DomainException("workspace.task.priority", "Select a valid task priority.");
        if (dueDate == default)
            throw new DomainException("workspace.task.due_date", "Enter a valid due date.");
    }
}

/// <summary>
/// A construction snag or defect. Snags move Open -> InProgress -> Resolved -> Closed and may be
/// reopened from resolved or closed. Codes are generated as SNG-YYYY-####.
/// </summary>
public sealed class Snag : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxTitleLength = 160;
    public const int MaxDescriptionLength = 600;
    public const int MaxLocationLength = 120;
    public const int MaxPersonLength = 120;
    public const int MaxNotesLength = 600;

    public Guid ProjectId { get; set; }
    public WorkspaceProject? Project { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Location { get; set; } = string.Empty;
    public string? RaisedBy { get; set; }
    public string? Assignee { get; set; }
    public SnagSeverity Severity { get; set; } = SnagSeverity.Medium;
    public DateOnly RaisedDate { get; set; }
    public DateOnly DueDate { get; set; }
    public SnagStatus Status { get; set; } = SnagStatus.Open;
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public string? ResolutionNotes { get; set; }

    public static Snag Create(
        Guid projectId,
        string number,
        string title,
        string? description,
        string location,
        string? raisedBy,
        string? assignee,
        SnagSeverity severity,
        DateOnly raisedDate,
        DateOnly dueDate)
    {
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.snag.project", "Select a project for the snag.");
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("workspace.snag.number", "A snag number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("workspace.snag.number",
                $"The snag number must be {MaxNumberLength} characters or fewer.");

        Validate(title, description, location, raisedBy, assignee, severity, raisedDate, dueDate);

        return new Snag
        {
            ProjectId = projectId,
            Number = number.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Description = Clean(description),
            Location = location.Trim(),
            RaisedBy = Clean(raisedBy),
            Assignee = Clean(assignee),
            Severity = severity,
            RaisedDate = raisedDate,
            DueDate = dueDate,
            Status = SnagStatus.Open
        };
    }

    public void Update(
        Guid projectId,
        string title,
        string? description,
        string location,
        string? raisedBy,
        string? assignee,
        SnagSeverity severity,
        DateOnly raisedDate,
        DateOnly dueDate)
    {
        if (Status is SnagStatus.Resolved or SnagStatus.Closed)
            throw new DomainException("workspace.snag.locked",
                "Resolved or closed snags cannot be edited.");
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.snag.project", "Select a project for the snag.");

        Validate(title, description, location, raisedBy, assignee, severity, raisedDate, dueDate);

        ProjectId = projectId;
        Title = title.Trim();
        Description = Clean(description);
        Location = location.Trim();
        RaisedBy = Clean(raisedBy);
        Assignee = Clean(assignee);
        Severity = severity;
        RaisedDate = raisedDate;
        DueDate = dueDate;
    }

    public void Start()
    {
        if (Status != SnagStatus.Open)
            throw new DomainException("workspace.snag.cannot_start",
                "Only an open snag can be started.");

        Status = SnagStatus.InProgress;
    }

    public void Resolve(DateTimeOffset now, string? resolutionNotes)
    {
        if (Status != SnagStatus.InProgress)
            throw new DomainException("workspace.snag.cannot_resolve",
                "Only an in-progress snag can be resolved.");

        var notes = Clean(resolutionNotes);
        if (notes is null)
            throw new DomainException("workspace.snag.resolution_notes", "Resolution notes are required.");
        if (notes.Length > MaxNotesLength)
            throw new DomainException("workspace.snag.resolution_notes",
                $"The resolution notes must be {MaxNotesLength} characters or fewer.");

        Status = SnagStatus.Resolved;
        ResolvedAt = now;
        ResolutionNotes = notes;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != SnagStatus.Resolved)
            throw new DomainException("workspace.snag.cannot_close",
                "Only a resolved snag can be closed.");

        Status = SnagStatus.Closed;
        ClosedAt = now;
    }

    public void Reopen()
    {
        if (Status is not (SnagStatus.Resolved or SnagStatus.Closed))
            throw new DomainException("workspace.snag.cannot_reopen",
                "Only a resolved or closed snag can be reopened.");

        Status = SnagStatus.Open;
        ResolvedAt = null;
        ClosedAt = null;
        ResolutionNotes = null;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string title,
        string? description,
        string location,
        string? raisedBy,
        string? assignee,
        SnagSeverity severity,
        DateOnly raisedDate,
        DateOnly dueDate)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("workspace.snag.title", "A snag title is required.");
        if (title.Trim().Length > MaxTitleLength)
            throw new DomainException("workspace.snag.title",
                $"The snag title must be {MaxTitleLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("workspace.snag.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(location))
            throw new DomainException("workspace.snag.location", "A location is required.");
        if (location.Trim().Length > MaxLocationLength)
            throw new DomainException("workspace.snag.location",
                $"The location must be {MaxLocationLength} characters or fewer.");
        if (raisedBy is not null && raisedBy.Trim().Length > MaxPersonLength)
            throw new DomainException("workspace.snag.raised_by",
                $"Raised by must be {MaxPersonLength} characters or fewer.");
        if (assignee is not null && assignee.Trim().Length > MaxPersonLength)
            throw new DomainException("workspace.snag.assignee",
                $"The assignee must be {MaxPersonLength} characters or fewer.");
        if (!Enum.IsDefined(severity))
            throw new DomainException("workspace.snag.severity", "Select a valid snag severity.");
        if (raisedDate == default || dueDate == default)
            throw new DomainException("workspace.snag.dates", "Enter a valid raised and due date.");
        if (dueDate < raisedDate)
            throw new DomainException("workspace.snag.dates",
                "The due date cannot be before the raised date.");
    }
}

/// <summary>
/// A site diary entry capturing daily progress, weather, workforce and issues for a project.
/// Codes are generated as SD-YYYY-####.
/// </summary>
public sealed class SiteDiary : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxWorkDoneLength = 1000;
    public const int MaxIssuesLength = 600;
    public const int MaxAuthorLength = 120;

    public Guid ProjectId { get; set; }
    public WorkspaceProject? Project { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateOnly EntryDate { get; set; }
    public DiaryWeather Weather { get; set; } = DiaryWeather.Sunny;
    public int WorkforceCount { get; set; }
    public string WorkDone { get; set; } = string.Empty;
    public string? Issues { get; set; }
    public string? Author { get; set; }

    public static SiteDiary Create(
        Guid projectId,
        string number,
        DateOnly entryDate,
        DiaryWeather weather,
        int workforceCount,
        string workDone,
        string? issues,
        string? author)
    {
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.diary.project", "Select a project for the diary entry.");
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("workspace.diary.number", "A diary number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("workspace.diary.number",
                $"The diary number must be {MaxNumberLength} characters or fewer.");

        Validate(entryDate, weather, workforceCount, workDone, issues, author);

        return new SiteDiary
        {
            ProjectId = projectId,
            Number = number.Trim().ToUpperInvariant(),
            EntryDate = entryDate,
            Weather = weather,
            WorkforceCount = workforceCount,
            WorkDone = workDone.Trim(),
            Issues = Clean(issues),
            Author = Clean(author)
        };
    }

    public void Update(
        Guid projectId,
        DateOnly entryDate,
        DiaryWeather weather,
        int workforceCount,
        string workDone,
        string? issues,
        string? author)
    {
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.diary.project", "Select a project for the diary entry.");

        Validate(entryDate, weather, workforceCount, workDone, issues, author);

        ProjectId = projectId;
        EntryDate = entryDate;
        Weather = weather;
        WorkforceCount = workforceCount;
        WorkDone = workDone.Trim();
        Issues = Clean(issues);
        Author = Clean(author);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        DateOnly entryDate,
        DiaryWeather weather,
        int workforceCount,
        string workDone,
        string? issues,
        string? author)
    {
        if (entryDate == default)
            throw new DomainException("workspace.diary.date", "Enter a valid diary date.");
        if (!Enum.IsDefined(weather))
            throw new DomainException("workspace.diary.weather", "Select valid weather conditions.");
        if (workforceCount < 0)
            throw new DomainException("workspace.diary.workforce", "Workforce count cannot be negative.");
        if (string.IsNullOrWhiteSpace(workDone))
            throw new DomainException("workspace.diary.work_done", "Describe the work completed.");
        if (workDone.Trim().Length > MaxWorkDoneLength)
            throw new DomainException("workspace.diary.work_done",
                $"The work done summary must be {MaxWorkDoneLength} characters or fewer.");
        if (issues is not null && issues.Trim().Length > MaxIssuesLength)
            throw new DomainException("workspace.diary.issues",
                $"The issues must be {MaxIssuesLength} characters or fewer.");
        if (author is not null && author.Trim().Length > MaxAuthorLength)
            throw new DomainException("workspace.diary.author",
                $"The author must be {MaxAuthorLength} characters or fewer.");
    }
}
