using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.Workspace.Features.Projects;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Workspace.Features.Tasks;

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

internal static class TaskProjection
{
    public static TaskDto Detail(ProjectTask task) =>
        new(
            task.Id,
            task.ProjectId,
            task.Project?.Number ?? string.Empty,
            task.Project?.Name ?? string.Empty,
            task.Number,
            task.Title,
            task.Description,
            task.Assignee,
            task.Priority.ToString(),
            task.DueDate,
            task.Status.ToString(),
            task.BlockedReason,
            task.CompletedAt,
            task.CreatedAt,
            task.ModifiedAt);

    public static TaskListItemDto ListItem(ProjectTask task) =>
        new(
            task.Id,
            task.ProjectId,
            task.Project?.Number ?? string.Empty,
            task.Project?.Name ?? string.Empty,
            task.Number,
            task.Title,
            task.Assignee,
            task.Priority.ToString(),
            task.DueDate,
            task.Status.ToString(),
            task.ModifiedAt);
}

internal static class TaskLoader
{
    public static async Task<ProjectTask> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<ProjectTask>()
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
        ?? throw new NotFoundException("Project task", id);

    public static async Task<TaskDto> DetailAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        var task = await db.Set<ProjectTask>().AsNoTracking()
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("Project task", id);

        return TaskProjection.Detail(task);
    }
}

internal static class TaskNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"TSK-{clock.Today.Year:0000}-";
        var last = await db.Set<ProjectTask>()
            .IgnoreQueryFilters()
            .Where(t => t.Number.StartsWith(prefix))
            .OrderByDescending(t => t.Number)
            .Select(t => t.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListTasksQuery(
    string? Search,
    Guid? ProjectId,
    WorkTaskStatus? Status,
    TaskPriority? Priority,
    PageRequest Page) : IQuery<PagedResult<TaskListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.read";
}

internal sealed class ListTasksHandler(IApplicationDbContext db)
    : IQueryHandler<ListTasksQuery, PagedResult<TaskListItemDto>>
{
    public async Task<PagedResult<TaskListItemDto>> Handle(
        ListTasksQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<ProjectTask>().AsNoTracking()
            .Include(t => t.Project)
            .AsQueryable();

        if (request.ProjectId.HasValue) query = query.Where(t => t.ProjectId == request.ProjectId.Value);
        if (request.Status.HasValue) query = query.Where(t => t.Status == request.Status.Value);
        if (request.Priority.HasValue) query = query.Where(t => t.Priority == request.Priority.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Number.Contains(term)
                || t.Title.Contains(term)
                || (t.Assignee != null && t.Assignee.Contains(term))
                || (t.Description != null && t.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var tasks = await query
            .OrderByDescending(t => t.ModifiedAt ?? t.CreatedAt)
            .ThenByDescending(t => t.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TaskListItemDto>(
            tasks.Select(TaskProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetTaskQuery(Guid Id) : IQuery<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.read";
}

internal sealed class GetTaskHandler(IApplicationDbContext db)
    : IQueryHandler<GetTaskQuery, TaskDto>
{
    public async Task<TaskDto> Handle(GetTaskQuery request, CancellationToken cancellationToken) =>
        await TaskLoader.DetailAsync(db, request.Id, cancellationToken);
}

public sealed record CreateTaskCommand(
    Guid ProjectId,
    string Title,
    string? Description,
    string? Assignee,
    TaskPriority Priority,
    DateOnly DueDate) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.create";
}

internal sealed class CreateTaskValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskValidator()
    {
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ProjectTask.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(ProjectTask.MaxDescriptionLength);
        RuleFor(x => x.Assignee).MaximumLength(ProjectTask.MaxAssigneeLength);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.DueDate).NotEqual(default(DateOnly));
    }
}

internal sealed class CreateTaskHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(CreateTaskCommand request, CancellationToken cancellationToken)
    {
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        var number = await TaskNumbers.NextAsync(db, clock, cancellationToken);
        var task = ProjectTask.Create(projectId, number, request.Title, request.Description,
            request.Assignee, request.Priority, request.DueDate);
        db.Set<ProjectTask>().Add(task);
        await db.SaveChangesAsync(cancellationToken);

        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record UpdateTaskCommand(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? Description,
    string? Assignee,
    TaskPriority Priority,
    DateOnly DueDate) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.update";
}

internal sealed class UpdateTaskValidator : AbstractValidator<UpdateTaskCommand>
{
    public UpdateTaskValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ProjectTask.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(ProjectTask.MaxDescriptionLength);
        RuleFor(x => x.Assignee).MaximumLength(ProjectTask.MaxAssigneeLength);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.DueDate).NotEqual(default(DateOnly));
    }
}

internal sealed class UpdateTaskHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(UpdateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        task.Update(projectId, request.Title, request.Description, request.Assignee,
            request.Priority, request.DueDate);
        await db.SaveChangesAsync(cancellationToken);

        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record StartTaskCommand(Guid Id) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.start";
}

internal sealed class StartTaskHandler(IApplicationDbContext db)
    : ICommandHandler<StartTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(StartTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        task.Start();
        await db.SaveChangesAsync(cancellationToken);
        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record BlockTaskCommand(Guid Id, string? Reason) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.block";
}

internal sealed class BlockTaskHandler(IApplicationDbContext db)
    : ICommandHandler<BlockTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(BlockTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        task.Block(request.Reason);
        await db.SaveChangesAsync(cancellationToken);
        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record UnblockTaskCommand(Guid Id) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.block";
}

internal sealed class UnblockTaskHandler(IApplicationDbContext db)
    : ICommandHandler<UnblockTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(UnblockTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        task.Unblock();
        await db.SaveChangesAsync(cancellationToken);
        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record CompleteTaskCommand(Guid Id) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.complete";
}

internal sealed class CompleteTaskHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(CompleteTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        task.Complete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}

public sealed record ReopenTaskCommand(Guid Id) : ICommand<TaskDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.tasks.reopen";
}

internal sealed class ReopenTaskHandler(IApplicationDbContext db)
    : ICommandHandler<ReopenTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(ReopenTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await TaskLoader.LoadAsync(db, request.Id, cancellationToken);
        task.Reopen();
        await db.SaveChangesAsync(cancellationToken);
        return await TaskLoader.DetailAsync(db, task.Id, cancellationToken);
    }
}
