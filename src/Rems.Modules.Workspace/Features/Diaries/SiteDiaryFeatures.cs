using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.Workspace.Features.Projects;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Workspace.Features.Diaries;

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

internal static class SiteDiaryProjection
{
    public static SiteDiaryDto Detail(SiteDiary diary) =>
        new(
            diary.Id,
            diary.ProjectId,
            diary.Project?.Number ?? string.Empty,
            diary.Project?.Name ?? string.Empty,
            diary.Number,
            diary.EntryDate,
            diary.Weather.ToString(),
            diary.WorkforceCount,
            diary.WorkDone,
            diary.Issues,
            diary.Author,
            diary.CreatedAt,
            diary.ModifiedAt);

    public static SiteDiaryListItemDto ListItem(SiteDiary diary) =>
        new(
            diary.Id,
            diary.ProjectId,
            diary.Project?.Number ?? string.Empty,
            diary.Project?.Name ?? string.Empty,
            diary.Number,
            diary.EntryDate,
            diary.Weather.ToString(),
            diary.WorkforceCount,
            diary.WorkDone,
            diary.Author,
            diary.ModifiedAt);
}

internal static class SiteDiaryLoader
{
    public static async Task<SiteDiary> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<SiteDiary>()
            .Include(d => d.Project)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
        ?? throw new NotFoundException("Site diary entry", id);

    public static async Task<SiteDiaryDto> DetailAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        var diary = await db.Set<SiteDiary>().AsNoTracking()
            .Include(d => d.Project)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException("Site diary entry", id);

        return SiteDiaryProjection.Detail(diary);
    }
}

internal static class SiteDiaryNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"SD-{clock.Today.Year:0000}-";
        var last = await db.Set<SiteDiary>()
            .IgnoreQueryFilters()
            .Where(d => d.Number.StartsWith(prefix))
            .OrderByDescending(d => d.Number)
            .Select(d => d.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListSiteDiariesQuery(
    string? Search,
    Guid? ProjectId,
    DiaryWeather? Weather,
    PageRequest Page) : IQuery<PagedResult<SiteDiaryListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.diaries.read";
}

internal sealed class ListSiteDiariesHandler(IApplicationDbContext db)
    : IQueryHandler<ListSiteDiariesQuery, PagedResult<SiteDiaryListItemDto>>
{
    public async Task<PagedResult<SiteDiaryListItemDto>> Handle(
        ListSiteDiariesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<SiteDiary>().AsNoTracking()
            .Include(d => d.Project)
            .AsQueryable();

        if (request.ProjectId.HasValue) query = query.Where(d => d.ProjectId == request.ProjectId.Value);
        if (request.Weather.HasValue) query = query.Where(d => d.Weather == request.Weather.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(d => d.Number.Contains(term)
                || d.WorkDone.Contains(term)
                || (d.Issues != null && d.Issues.Contains(term))
                || (d.Author != null && d.Author.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var diaries = await query
            .OrderByDescending(d => d.EntryDate)
            .ThenByDescending(d => d.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<SiteDiaryListItemDto>(
            diaries.Select(SiteDiaryProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetSiteDiaryQuery(Guid Id) : IQuery<SiteDiaryDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.diaries.read";
}

internal sealed class GetSiteDiaryHandler(IApplicationDbContext db)
    : IQueryHandler<GetSiteDiaryQuery, SiteDiaryDto>
{
    public async Task<SiteDiaryDto> Handle(GetSiteDiaryQuery request, CancellationToken cancellationToken) =>
        await SiteDiaryLoader.DetailAsync(db, request.Id, cancellationToken);
}

public sealed record CreateSiteDiaryCommand(
    Guid ProjectId,
    DateOnly EntryDate,
    DiaryWeather Weather,
    int WorkforceCount,
    string WorkDone,
    string? Issues,
    string? Author) : ICommand<SiteDiaryDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.diaries.create";
}

internal sealed class CreateSiteDiaryValidator : AbstractValidator<CreateSiteDiaryCommand>
{
    public CreateSiteDiaryValidator()
    {
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.EntryDate).NotEqual(default(DateOnly));
        RuleFor(x => x.Weather).IsInEnum();
        RuleFor(x => x.WorkforceCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.WorkDone).NotEmpty().MaximumLength(SiteDiary.MaxWorkDoneLength);
        RuleFor(x => x.Issues).MaximumLength(SiteDiary.MaxIssuesLength);
        RuleFor(x => x.Author).MaximumLength(SiteDiary.MaxAuthorLength);
    }
}

internal sealed class CreateSiteDiaryHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateSiteDiaryCommand, SiteDiaryDto>
{
    public async Task<SiteDiaryDto> Handle(CreateSiteDiaryCommand request, CancellationToken cancellationToken)
    {
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        var number = await SiteDiaryNumbers.NextAsync(db, clock, cancellationToken);
        var diary = SiteDiary.Create(projectId, number, request.EntryDate, request.Weather,
            request.WorkforceCount, request.WorkDone, request.Issues, request.Author);
        db.Set<SiteDiary>().Add(diary);
        await db.SaveChangesAsync(cancellationToken);

        return await SiteDiaryLoader.DetailAsync(db, diary.Id, cancellationToken);
    }
}

public sealed record UpdateSiteDiaryCommand(
    Guid Id,
    Guid ProjectId,
    DateOnly EntryDate,
    DiaryWeather Weather,
    int WorkforceCount,
    string WorkDone,
    string? Issues,
    string? Author) : ICommand<SiteDiaryDto>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.diaries.update";
}

internal sealed class UpdateSiteDiaryValidator : AbstractValidator<UpdateSiteDiaryCommand>
{
    public UpdateSiteDiaryValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.EntryDate).NotEqual(default(DateOnly));
        RuleFor(x => x.Weather).IsInEnum();
        RuleFor(x => x.WorkforceCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.WorkDone).NotEmpty().MaximumLength(SiteDiary.MaxWorkDoneLength);
        RuleFor(x => x.Issues).MaximumLength(SiteDiary.MaxIssuesLength);
        RuleFor(x => x.Author).MaximumLength(SiteDiary.MaxAuthorLength);
    }
}

internal sealed class UpdateSiteDiaryHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateSiteDiaryCommand, SiteDiaryDto>
{
    public async Task<SiteDiaryDto> Handle(UpdateSiteDiaryCommand request, CancellationToken cancellationToken)
    {
        var diary = await SiteDiaryLoader.LoadAsync(db, request.Id, cancellationToken);
        var projectId = await ProjectReference.ResolveAsync(db, request.ProjectId, cancellationToken);
        diary.Update(projectId, request.EntryDate, request.Weather, request.WorkforceCount,
            request.WorkDone, request.Issues, request.Author);
        await db.SaveChangesAsync(cancellationToken);

        return await SiteDiaryLoader.DetailAsync(db, diary.Id, cancellationToken);
    }
}

public sealed record DeleteSiteDiaryCommand(Guid Id) : ICommand<bool>, ISecuredRequest
{
    public string? RequiredModule => "workspace";
    public string? RequiredPermission => "workspace.diaries.delete";
}

internal sealed class DeleteSiteDiaryHandler(IApplicationDbContext db)
    : ICommandHandler<DeleteSiteDiaryCommand, bool>
{
    public async Task<bool> Handle(DeleteSiteDiaryCommand request, CancellationToken cancellationToken)
    {
        var diary = await db.Set<SiteDiary>()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Site diary entry", request.Id);

        db.Set<SiteDiary>().Remove(diary);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
