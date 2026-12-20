using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Workspace.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Workspace.Features.Projects;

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

internal static class ProjectProjection
{
    public static ProjectDto Detail(
        WorkspaceProject project,
        int taskCount,
        int openTaskCount,
        int snagCount,
        int openSnagCount) =>
        new(
            project.Id,
            project.Number,
            project.Name,
            project.Site,
            project.Manager,
            project.StartDate,
            project.TargetEndDate,
            project.Budget,
            project.Description,
            project.Notes,
            project.Status.ToString(),
            project.StartedAt,
            project.CompletedAt,
            project.CancelledAt,
            project.CancelReason,
            taskCount,
            openTaskCount,
            snagCount,
            openSnagCount,
            project.CreatedAt,
            project.ModifiedAt);

    public static ProjectListItemDto ListItem(WorkspaceProject project) =>
        new(
            project.Id,
            project.Number,
            project.Name,
            project.Site,
            project.Manager,
            project.StartDate,
            project.TargetEndDate,
            project.Budget,
            project.Status.ToString(),
            project.ModifiedAt,
            project.CreatedAt);

    public static ProjectOptionDto Option(WorkspaceProject project) =>
        new(
            project.Id,
            project.Number,
            project.Name,
            project.Site,
            project.Status.ToString());
}

internal static class ProjectLoader
{
    public static async Task<WorkspaceProject> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<WorkspaceProject>()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
        ?? throw new NotFoundException("Workspace project", id);

    public static async Task<ProjectDto> DetailAsync(
        IApplicationDbContext db,
        WorkspaceProject project,
        CancellationToken cancellationToken)
    {
        var taskCount = await db.Set<ProjectTask>().CountAsync(t => t.ProjectId == project.Id, cancellationToken);
        var openTaskCount = await db.Set<ProjectTask>()
            .CountAsync(t => t.ProjectId == project.Id && t.Status != WorkTaskStatus.Done, cancellationToken);
        var snagCount = await db.Set<Snag>().CountAsync(s => s.ProjectId == project.Id, cancellationToken);
        var openSnagCount = await db.Set<Snag>()
            .CountAsync(s => s.ProjectId == project.Id
                && (s.Status == SnagStatus.Open || s.Status == SnagStatus.InProgress), cancellationToken);

        return ProjectProjection.Detail(project, taskCount, openTaskCount, snagCount, openSnagCount);
    }
}

internal static class ProjectNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"PRJ-{clock.Today.Year:0000}-";
        var last = await db.Set<WorkspaceProject>()
            .IgnoreQueryFilters()
            .Where(p => p.Number.StartsWith(prefix))
            .OrderByDescending(p => p.Number)
            .Select(p => p.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal static class ProjectReference
{
    public static async Task<Guid> ResolveAsync(
        IApplicationDbContext db,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty)
            throw new DomainException("workspace.project.required", "Select a valid project.");

        var project = await db.Set<WorkspaceProject>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken)
            ?? throw new NotFoundException("Workspace project", projectId);

        if (project.Status == ProjectStatus.Cancelled)
            throw new DomainException("workspace.project.cancelled",
                "Cancelled projects cannot accept new work.");

        return project.Id;
    }
}

public sealed record ListProjectsQuery(
    string? Search,
    ProjectStatus? Status,
    PageRequest Page) : IQuery<PagedResult<ProjectListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.read";
}

internal sealed class ListProjectsHandler(IApplicationDbContext db)
    : IQueryHandler<ListProjectsQuery, PagedResult<ProjectListItemDto>>
{
    public async Task<PagedResult<ProjectListItemDto>> Handle(
        ListProjectsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<WorkspaceProject>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue) query = query.Where(p => p.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p => p.Number.Contains(term)
                || p.Name.Contains(term)
                || p.Site.Contains(term)
                || (p.Manager != null && p.Manager.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var projects = await query
            .OrderByDescending(p => p.ModifiedAt ?? p.CreatedAt)
            .ThenByDescending(p => p.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ProjectListItemDto>(
            projects.Select(ProjectProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record ListProjectOptionsQuery
    : IQuery<IReadOnlyList<ProjectOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.read";
}

internal sealed class ListProjectOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListProjectOptionsQuery, IReadOnlyList<ProjectOptionDto>>
{
    public async Task<IReadOnlyList<ProjectOptionDto>> Handle(
        ListProjectOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var projects = await db.Set<WorkspaceProject>().AsNoTracking()
            .Where(p => p.Status != ProjectStatus.Cancelled)
            .OrderBy(p => p.Number)
            .ToListAsync(cancellationToken);

        return projects.Select(ProjectProjection.Option).ToArray();
    }
}

public sealed record GetProjectQuery(Guid Id) : IQuery<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.read";
}

internal sealed class GetProjectHandler(IApplicationDbContext db)
    : IQueryHandler<GetProjectQuery, ProjectDto>
{
    public async Task<ProjectDto> Handle(GetProjectQuery request, CancellationToken cancellationToken)
    {
        var project = await db.Set<WorkspaceProject>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Workspace project", request.Id);

        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record CreateProjectCommand(
    string Name,
    string Site,
    string? Manager,
    DateOnly StartDate,
    DateOnly TargetEndDate,
    decimal Budget,
    string? Description,
    string? Notes) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.create";
}

internal sealed class CreateProjectValidator : AbstractValidator<CreateProjectCommand>
{
    public CreateProjectValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(WorkspaceProject.MaxNameLength);
        RuleFor(x => x.Site).NotEmpty().MaximumLength(WorkspaceProject.MaxSiteLength);
        RuleFor(x => x.Manager).MaximumLength(WorkspaceProject.MaxManagerLength);
        RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
        RuleFor(x => x.TargetEndDate).NotEqual(default(DateOnly)).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).MaximumLength(WorkspaceProject.MaxDescriptionLength);
        RuleFor(x => x.Notes).MaximumLength(WorkspaceProject.MaxNotesLength);
    }
}

internal sealed class CreateProjectHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(CreateProjectCommand request, CancellationToken cancellationToken)
    {
        var number = await ProjectNumbers.NextAsync(db, clock, cancellationToken);
        var project = WorkspaceProject.Create(number, request.Name, request.Site, request.Manager,
            request.StartDate, request.TargetEndDate, request.Budget, request.Description, request.Notes);
        db.Set<WorkspaceProject>().Add(project);
        await db.SaveChangesAsync(cancellationToken);

        return ProjectProjection.Detail(project, 0, 0, 0, 0);
    }
}

public sealed record UpdateProjectCommand(
    Guid Id,
    string Name,
    string Site,
    string? Manager,
    DateOnly StartDate,
    DateOnly TargetEndDate,
    decimal Budget,
    string? Description,
    string? Notes) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.update";
}

internal sealed class UpdateProjectValidator : AbstractValidator<UpdateProjectCommand>
{
    public UpdateProjectValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(WorkspaceProject.MaxNameLength);
        RuleFor(x => x.Site).NotEmpty().MaximumLength(WorkspaceProject.MaxSiteLength);
        RuleFor(x => x.Manager).MaximumLength(WorkspaceProject.MaxManagerLength);
        RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
        RuleFor(x => x.TargetEndDate).NotEqual(default(DateOnly)).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).MaximumLength(WorkspaceProject.MaxDescriptionLength);
        RuleFor(x => x.Notes).MaximumLength(WorkspaceProject.MaxNotesLength);
    }
}

internal sealed class UpdateProjectHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(UpdateProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Update(request.Name, request.Site, request.Manager, request.StartDate,
            request.TargetEndDate, request.Budget, request.Description, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record ActivateProjectCommand(Guid Id) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.activate";
}

internal sealed class ActivateProjectHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ActivateProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(ActivateProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Activate(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record HoldProjectCommand(Guid Id) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.hold";
}

internal sealed class HoldProjectHandler(IApplicationDbContext db)
    : ICommandHandler<HoldProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(HoldProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Hold();
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record ResumeProjectCommand(Guid Id) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.resume";
}

internal sealed class ResumeProjectHandler(IApplicationDbContext db)
    : ICommandHandler<ResumeProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(ResumeProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Resume();
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record CompleteProjectCommand(Guid Id) : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.complete";
}

internal sealed class CompleteProjectHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(CompleteProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Complete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}

public sealed record CancelProjectCommand(Guid Id, string? Reason)
    : ICommand<ProjectDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.projects.cancel";
}

internal sealed class CancelProjectHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(CancelProjectCommand request, CancellationToken cancellationToken)
    {
        var project = await ProjectLoader.LoadAsync(db, request.Id, cancellationToken);
        project.Cancel(clock.UtcNow, request.Reason);
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectLoader.DetailAsync(db, project, cancellationToken);
    }
}
