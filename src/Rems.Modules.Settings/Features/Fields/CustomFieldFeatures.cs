using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Settings.Features.Fields;

public sealed record CustomFieldDto(
    Guid Id,
    string EntityType,
    string FieldCode,
    string Label,
    string DataType,
    string? Description,
    bool IsRequired,
    int? MaxLength,
    IReadOnlyList<string> Options,
    string? DefaultValue,
    int SortOrder,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

internal static class CustomFieldProjection
{
    public static CustomFieldDto Detail(CustomField field) =>
        new(
            field.Id,
            field.EntityType,
            field.FieldCode,
            field.Label,
            field.DataType.ToString(),
            field.Description,
            field.IsRequired,
            field.MaxLength,
            field.OptionList(),
            field.DefaultValue,
            field.SortOrder,
            field.Status.ToString(),
            field.ArchivedAt,
            field.CreatedAt,
            field.ModifiedAt);
}

public sealed record ListCustomFieldsQuery(
    string? Search,
    string? EntityType,
    CustomFieldDataType? DataType,
    SettingStatus? Status,
    PageRequest Page) : IQuery<PagedResult<CustomFieldDto>>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.read";
}

internal sealed class ListCustomFieldsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCustomFieldsQuery, PagedResult<CustomFieldDto>>
{
    public async Task<PagedResult<CustomFieldDto>> Handle(
        ListCustomFieldsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<CustomField>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(f => f.Status == request.Status.Value);
        if (request.DataType.HasValue)
            query = query.Where(f => f.DataType == request.DataType.Value);

        var entity = CustomFieldEntities.Normalize(request.EntityType);
        if (entity is not null)
            query = query.Where(f => f.EntityType == entity);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(f =>
                f.FieldCode.Contains(term)
                || f.Label.Contains(term)
                || f.EntityType.Contains(term)
                || (f.Description != null && f.Description.Contains(term))
                || (f.OptionsText != null && f.OptionsText.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var fields = await query
            .OrderBy(f => f.Status == SettingStatus.Archived ? 1 : 0)
            .ThenBy(f => f.EntityType)
            .ThenBy(f => f.SortOrder)
            .ThenBy(f => f.Label)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomFieldDto>(
            fields.Select(CustomFieldProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetCustomFieldQuery(Guid Id) : IQuery<CustomFieldDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.read";
}

internal sealed class GetCustomFieldHandler(IApplicationDbContext db)
    : IQueryHandler<GetCustomFieldQuery, CustomFieldDto>
{
    public async Task<CustomFieldDto> Handle(
        GetCustomFieldQuery request,
        CancellationToken cancellationToken)
    {
        var field = await db.Set<CustomField>().AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Custom field", request.Id);
        return CustomFieldProjection.Detail(field);
    }
}

public sealed record CreateCustomFieldCommand(
    string? EntityType,
    string? FieldCode,
    string? Label,
    CustomFieldDataType DataType,
    string? Description,
    bool IsRequired,
    int? MaxLength,
    IReadOnlyList<string>? Options,
    string? DefaultValue,
    int SortOrder) : ICommand<CustomFieldDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.create";
}

internal sealed class CreateCustomFieldValidator : AbstractValidator<CreateCustomFieldCommand>
{
    public CreateCustomFieldValidator()
    {
        RuleFor(x => x.FieldCode).NotEmpty().MaximumLength(CustomField.MaxFieldCodeLength);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(CustomField.MaxLabelLength);
        RuleFor(x => x.Description).MaximumLength(CustomField.MaxDescriptionLength);
    }
}

internal sealed class CreateCustomFieldHandler(IApplicationDbContext db)
    : ICommandHandler<CreateCustomFieldCommand, CustomFieldDto>
{
    public async Task<CustomFieldDto> Handle(
        CreateCustomFieldCommand request,
        CancellationToken cancellationToken)
    {
        var field = CustomField.Create(
            request.EntityType, request.FieldCode, request.Label, request.DataType, request.Description,
            request.IsRequired, request.MaxLength, request.Options, request.DefaultValue, request.SortOrder);

        if (await db.Set<CustomField>().AnyAsync(
                f => f.EntityType == field.EntityType && f.FieldCode == field.FieldCode,
                cancellationToken))
            throw new DomainException("settings.field.code",
                "A custom field with this code already exists for the selected entity.");

        db.Set<CustomField>().Add(field);
        await db.SaveChangesAsync(cancellationToken);
        return CustomFieldProjection.Detail(field);
    }
}

public sealed record UpdateCustomFieldCommand(
    Guid Id,
    string? Label,
    string? Description,
    bool IsRequired,
    int? MaxLength,
    IReadOnlyList<string>? Options,
    string? DefaultValue,
    int SortOrder) : ICommand<CustomFieldDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.update";
}

internal sealed class UpdateCustomFieldValidator : AbstractValidator<UpdateCustomFieldCommand>
{
    public UpdateCustomFieldValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Label).NotEmpty().MaximumLength(CustomField.MaxLabelLength);
        RuleFor(x => x.Description).MaximumLength(CustomField.MaxDescriptionLength);
    }
}

internal sealed class UpdateCustomFieldHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateCustomFieldCommand, CustomFieldDto>
{
    public async Task<CustomFieldDto> Handle(
        UpdateCustomFieldCommand request,
        CancellationToken cancellationToken)
    {
        var field = await db.Set<CustomField>()
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Custom field", request.Id);

        field.Update(request.Label, request.Description, request.IsRequired, request.MaxLength,
            request.Options, request.DefaultValue, request.SortOrder);
        await db.SaveChangesAsync(cancellationToken);
        return CustomFieldProjection.Detail(field);
    }
}

public sealed record ArchiveCustomFieldCommand(Guid Id) : ICommand<CustomFieldDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.archive";
}

internal sealed class ArchiveCustomFieldHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveCustomFieldCommand, CustomFieldDto>
{
    public async Task<CustomFieldDto> Handle(
        ArchiveCustomFieldCommand request,
        CancellationToken cancellationToken)
    {
        var field = await db.Set<CustomField>()
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Custom field", request.Id);

        field.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return CustomFieldProjection.Detail(field);
    }
}

public sealed record RestoreCustomFieldCommand(Guid Id) : ICommand<CustomFieldDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.fields.restore";
}

internal sealed class RestoreCustomFieldHandler(IApplicationDbContext db)
    : ICommandHandler<RestoreCustomFieldCommand, CustomFieldDto>
{
    public async Task<CustomFieldDto> Handle(
        RestoreCustomFieldCommand request,
        CancellationToken cancellationToken)
    {
        var field = await db.Set<CustomField>()
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Custom field", request.Id);

        field.Restore();
        await db.SaveChangesAsync(cancellationToken);
        return CustomFieldProjection.Detail(field);
    }
}
