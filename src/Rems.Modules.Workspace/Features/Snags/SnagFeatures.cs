using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.Workspace.Features.Projects;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Workspace.Features.Snags;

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

internal static class SnagProjection
{
    public static SnagDto Detail(Snag snag) =>
        new(
            snag.Id,
            snag.ProjectId,
            snag.Project?.Number ?? string.Empty,
            snag.Project?.Name ?? string.Empty,
            snag.Number,
            snag.Title,
            snag.Description,
            snag.Location,
            snag.RaisedBy,
            snag.Assignee,
            snag.Severity.ToString(),
            snag.RaisedDate,
            snag.DueDate,
            snag.Status.ToString(),
            snag.ResolutionNotes,
            snag.ResolvedAt,
            snag.ClosedAt,
            snag.CreatedAt,
            snag.ModifiedAt);

    public static SnagListItemDto ListItem(Snag snag) =>
        new(
            snag.Id,
            snag.ProjectId,
            snag.Project?.Number ?? string.Empty,
            snag.Project?.Name ?? string.Empty,
            snag.Number,
            snag.Title,
            snag.Location,
            snag.Assignee,
            snag.Severity.ToString(),
            snag.DueDate,
            snag.Status.ToString(),
            snag.ModifiedAt);
}

internal static class SnagLoader
{
    public static async Task<Snag> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Snag>()
            .Include(s => s.Project)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new NotFoundException("Snag", id);

    public static async Task<SnagDto> DetailAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        var snag = await db.Set<Snag>().AsNoTracking()
            .Include(s => s.Project)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException("Snag", id);

        return SnagProjection.Detail(snag);
    }
}

internal static class SnagNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"SNG-{clock.Today.Year:0000}-";
        var last = await db.Set<Snag>()
            .IgnoreQueryFilters()
            .Where(s => s.Number.StartsWith(prefix))
            .OrderByDescending(s => s.Number)
            .Select(s => s.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListSnagsQuery(
    string? Search,
    Guid? ProjectId,
    SnagStatus? Status,
    SnagSeverity? Severity,
    PageRequest Page) : IQuery<PagedResult<SnagListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.read";
}

internal sealed class ListSnagsHandler(IApplicationDbContext db)
    : IQueryHandler<ListSnagsQuery, PagedResult<SnagListItemDto>>
{
    public async Task<PagedResult<SnagListItemDto>> Handle(
        ListSnagsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Snag>().AsNoTracking()
            .Include(s => s.Project)
            .AsQueryable();

        if (request.ProjectId.HasValue) query = query.Where(s => s.ProjectId == request.ProjectId.Value);
        if (request.Status.HasValue) query = query.Where(s => s.Status == request.Status.Value);
        if (request.Severity.HasValue) query = query.Where(s => s.Severity == request.Severity.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s => s.Number.Contains(term)
                || s.Title.Contains(term)
                || s.Location.Contains(term)
                || (s.Assignee != null && s.Assignee.Contains(term))
                || (s.Description != null && s.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var snags = await query
            .OrderByDescending(s => s.ModifiedAt ?? s.CreatedAt)
            .ThenByDescending(s => s.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<SnagListItemDto>(
            snags.Select(SnagProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetSnagQuery(Guid Id) : IQuery<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.read";
}

internal sealed class GetSnagHandler(IApplicationDbContext db)
    : IQueryHandler<GetSnagQuery, SnagDto>
{
    public async Task<SnagDto> Handle(GetSnagQuery request, CancellationToken cancellationToken) =>
        await SnagLoader.DetailAsync(db, request.Id, cancellationToken);
}

public sealed record CreateSnagCommand(
    Guid ProjectId,
    string Title,
    string? Description,
    string Location,
    string? RaisedBy,
    string? Assignee,
    SnagSeverity Severity,
    DateOnly RaisedDate,
    DateOnly DueDate) : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.create";
}

internal sealed class CreateSnagValidator : AbstractValidator<CreateSnagCommand>
{
    public CreateSnagValidator()
    {
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(Snag.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(Snag.MaxDescriptionLength);
        RuleFor(x => x.Location).NotEmpty().MaximumLength(Snag.MaxLocationLength);
        RuleFor(x => x.RaisedBy).MaximumLength(Snag.MaxPersonLength);
        RuleFor(x => x.Assignee).MaximumLength(Snag.MaxPersonLength);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.RaisedDate).NotEqual(default(DateOnly));
        RuleFor(x => x.DueDate).NotEqual(default(DateOnly)).GreaterThanOrEqualTo(x => x.RaisedDate);
    }
}

internal sealed class CreateSnagHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(CreateSnagCommand request, CancellationToken cancellationToken)
    {
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        var number = await SnagNumbers.NextAsync(db, clock, cancellationToken);
        var snag = Snag.Create(projectId, number, request.Title, request.Description,
            request.Location, request.RaisedBy, request.Assignee, request.Severity,
            request.RaisedDate, request.DueDate);
        db.Set<Snag>().Add(snag);
        await db.SaveChangesAsync(cancellationToken);

        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}

public sealed record UpdateSnagCommand(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? Description,
    string Location,
    string? RaisedBy,
    string? Assignee,
    SnagSeverity Severity,
    DateOnly RaisedDate,
    DateOnly DueDate) : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.update";
}

internal sealed class UpdateSnagValidator : AbstractValidator<UpdateSnagCommand>
{
    public UpdateSnagValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(Snag.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(Snag.MaxDescriptionLength);
        RuleFor(x => x.Location).NotEmpty().MaximumLength(Snag.MaxLocationLength);
        RuleFor(x => x.RaisedBy).MaximumLength(Snag.MaxPersonLength);
        RuleFor(x => x.Assignee).MaximumLength(Snag.MaxPersonLength);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.RaisedDate).NotEqual(default(DateOnly));
        RuleFor(x => x.DueDate).NotEqual(default(DateOnly)).GreaterThanOrEqualTo(x => x.RaisedDate);
    }
}

internal sealed class UpdateSnagHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(UpdateSnagCommand request, CancellationToken cancellationToken)
    {
        var snag = await SnagLoader.LoadAsync(db, request.Id, cancellationToken);
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        snag.Update(projectId, request.Title, request.Description, request.Location,
            request.RaisedBy, request.Assignee, request.Severity, request.RaisedDate, request.DueDate);
        await db.SaveChangesAsync(cancellationToken);

        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}

public sealed record StartSnagCommand(Guid Id) : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.start";
}

internal sealed class StartSnagHandler(IApplicationDbContext db)
    : ICommandHandler<StartSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(StartSnagCommand request, CancellationToken cancellationToken)
    {
        var snag = await SnagLoader.LoadAsync(db, request.Id, cancellationToken);
        snag.Start();
        await db.SaveChangesAsync(cancellationToken);
        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}

public sealed record ResolveSnagCommand(Guid Id, string? ResolutionNotes)
    : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.resolve";
}

internal sealed class ResolveSnagHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ResolveSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(ResolveSnagCommand request, CancellationToken cancellationToken)
    {
        var snag = await SnagLoader.LoadAsync(db, request.Id, cancellationToken);
        snag.Resolve(clock.UtcNow, request.ResolutionNotes);
        await db.SaveChangesAsync(cancellationToken);
        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}

public sealed record CloseSnagCommand(Guid Id) : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.close";
}

internal sealed class CloseSnagHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CloseSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(CloseSnagCommand request, CancellationToken cancellationToken)
    {
        var snag = await SnagLoader.LoadAsync(db, request.Id, cancellationToken);
        snag.Close(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}

public sealed record ReopenSnagCommand(Guid Id) : ICommand<SnagDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.snags.reopen";
}

internal sealed class ReopenSnagHandler(IApplicationDbContext db)
    : ICommandHandler<ReopenSnagCommand, SnagDto>
{
    public async Task<SnagDto> Handle(ReopenSnagCommand request, CancellationToken cancellationToken)
    {
        var snag = await SnagLoader.LoadAsync(db, request.Id, cancellationToken);
        snag.Reopen();
        await db.SaveChangesAsync(cancellationToken);
        return await SnagLoader.DetailAsync(db, snag.Id, cancellationToken);
    }
}
