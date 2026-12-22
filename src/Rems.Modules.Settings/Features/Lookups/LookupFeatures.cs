using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Settings.Features.Lookups;

public sealed record LookupOptionDto(
    Guid Id,
    Guid SetId,
    string Code,
    string Label,
    int SortOrder,
    bool IsActive);

public sealed record LookupSetDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Module,
    string ModuleName,
    int TotalOptions,
    int ActiveOptions,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt,
    IReadOnlyList<LookupOptionDto> Options);

internal static class LookupProjection
{
    public static LookupSetDto Detail(LookupSet set, bool includeOptions = true)
    {
        var options = includeOptions
            ? set.Options
                .OrderBy(o => o.SortOrder)
                .ThenBy(o => o.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(o => o.Code, StringComparer.Ordinal)
                .Select(o => new LookupOptionDto(o.Id, o.SetId, o.Code, o.Label, o.SortOrder, o.IsActive))
                .ToArray()
            : [];

        return new LookupSetDto(
            set.Id,
            set.Code,
            set.Name,
            set.Description,
            set.Module,
            SettingsModules.Name(set.Module),
            set.Options.Count,
            set.Options.Count(o => o.IsActive),
            set.Status.ToString(),
            set.ArchivedAt,
            set.CreatedAt,
            set.ModifiedAt,
            options);
    }
}

internal static class LookupLoader
{
    public static async Task<LookupSet> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        return await db.Set<LookupSet>()
            .Include(s => s.Options)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException("Lookup set", id);
    }
}

public sealed record ListLookupSetsQuery(
    string? Search,
    string? Module,
    SettingStatus? Status,
    PageRequest Page) : IQuery<PagedResult<LookupSetDto>>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.read";
}

internal sealed class ListLookupSetsHandler(IApplicationDbContext db)
    : IQueryHandler<ListLookupSetsQuery, PagedResult<LookupSetDto>>
{
    public async Task<PagedResult<LookupSetDto>> Handle(
        ListLookupSetsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<LookupSet>().AsNoTracking().Include(s => s.Options).AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(s => s.Status == request.Status.Value);

        var module = SettingsModules.Normalize(request.Module);
        if (module is not null)
            query = query.Where(s => s.Module == module);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s =>
                s.Code.Contains(term)
                || s.Name.Contains(term)
                || s.Module.Contains(term)
                || (s.Description != null && s.Description.Contains(term))
                || s.Options.Any(o => o.Code.Contains(term) || o.Label.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var sets = await query
            .OrderBy(s => s.Status == SettingStatus.Archived ? 1 : 0)
            .ThenBy(s => s.Code)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<LookupSetDto>(
            sets.Select(s => LookupProjection.Detail(s, includeOptions: false)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetLookupSetQuery(Guid Id) : IQuery<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.read";
}

internal sealed class GetLookupSetHandler(IApplicationDbContext db)
    : IQueryHandler<GetLookupSetQuery, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(GetLookupSetQuery request, CancellationToken cancellationToken)
    {
        var set = await db.Set<LookupSet>().AsNoTracking()
            .Include(s => s.Options)
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Lookup set", request.Id);
        return LookupProjection.Detail(set);
    }
}

public sealed record CreateLookupSetCommand(
    string? Code,
    string Name,
    string? Description,
    string? Module) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.create";
}

internal sealed class CreateLookupSetValidator : AbstractValidator<CreateLookupSetCommand>
{
    public CreateLookupSetValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(LookupSet.MaxCodeLength);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LookupSet.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(LookupSet.MaxDescriptionLength);
    }
}

internal sealed class CreateLookupSetHandler(IApplicationDbContext db)
    : ICommandHandler<CreateLookupSetCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        CreateLookupSetCommand request,
        CancellationToken cancellationToken)
    {
        var set = LookupSet.Create(request.Code, request.Name, request.Description, request.Module);
        if (await db.Set<LookupSet>().AnyAsync(s => s.Code == set.Code, cancellationToken))
            throw new DomainException("settings.lookup.code", "A lookup set with this code already exists.");

        db.Set<LookupSet>().Add(set);
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}

public sealed record UpdateLookupSetCommand(
    Guid Id,
    string Name,
    string? Description,
    string? Module) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.update";
}

internal sealed class UpdateLookupSetValidator : AbstractValidator<UpdateLookupSetCommand>
{
    public UpdateLookupSetValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LookupSet.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(LookupSet.MaxDescriptionLength);
    }
}

internal sealed class UpdateLookupSetHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateLookupSetCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        UpdateLookupSetCommand request,
        CancellationToken cancellationToken)
    {
        var set = await LookupLoader.LoadAsync(db, request.Id, cancellationToken);
        set.Update(request.Name, request.Description, request.Module);
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}

public sealed record ArchiveLookupSetCommand(Guid Id) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.archive";
}

internal sealed class ArchiveLookupSetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveLookupSetCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        ArchiveLookupSetCommand request,
        CancellationToken cancellationToken)
    {
        var set = await LookupLoader.LoadAsync(db, request.Id, cancellationToken);
        set.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}

public sealed record RestoreLookupSetCommand(Guid Id) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.restore";
}

internal sealed class RestoreLookupSetHandler(IApplicationDbContext db)
    : ICommandHandler<RestoreLookupSetCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        RestoreLookupSetCommand request,
        CancellationToken cancellationToken)
    {
        var set = await LookupLoader.LoadAsync(db, request.Id, cancellationToken);
        set.Restore();
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}

public sealed record CreateLookupOptionCommand(
    Guid LookupSetId,
    string? Code,
    string Label,
    int SortOrder,
    bool IsActive = true) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.update";
}

internal sealed class CreateLookupOptionValidator : AbstractValidator<CreateLookupOptionCommand>
{
    public CreateLookupOptionValidator()
    {
        RuleFor(x => x.LookupSetId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(LookupSet.MaxOptionCodeLength);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(LookupSet.MaxOptionLabelLength);
    }
}

internal sealed class CreateLookupOptionHandler(IApplicationDbContext db)
    : ICommandHandler<CreateLookupOptionCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        CreateLookupOptionCommand request,
        CancellationToken cancellationToken)
    {
        var set = await LookupLoader.LoadAsync(db, request.LookupSetId, cancellationToken);
        set.AddOption(request.Code, request.Label, request.SortOrder, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}

public sealed record UpdateLookupOptionCommand(
    Guid LookupSetId,
    Guid OptionId,
    string Label,
    int SortOrder,
    bool IsActive) : ICommand<LookupSetDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.lookups.update";
}

internal sealed class UpdateLookupOptionValidator : AbstractValidator<UpdateLookupOptionCommand>
{
    public UpdateLookupOptionValidator()
    {
        RuleFor(x => x.LookupSetId).NotEmpty();
        RuleFor(x => x.OptionId).NotEmpty();
        RuleFor(x => x.Label).NotEmpty().MaximumLength(LookupSet.MaxOptionLabelLength);
    }
}

internal sealed class UpdateLookupOptionHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateLookupOptionCommand, LookupSetDto>
{
    public async Task<LookupSetDto> Handle(
        UpdateLookupOptionCommand request,
        CancellationToken cancellationToken)
    {
        var set = await LookupLoader.LoadAsync(db, request.LookupSetId, cancellationToken);
        set.UpdateOption(request.OptionId, request.Label, request.SortOrder, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return LookupProjection.Detail(set);
    }
}
