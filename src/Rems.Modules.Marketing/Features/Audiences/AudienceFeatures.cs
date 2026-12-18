using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Marketing.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Marketing.Features.Audiences;

public sealed record AudienceDto(
    Guid Id,
    string Code,
    string Name,
    string Segment,
    string? Description,
    int EstimatedSize,
    bool IsActive,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record AudienceOptionDto(
    Guid Id,
    string Code,
    string Name,
    string Segment,
    bool IsActive);

internal static class AudienceProjection
{
    public static AudienceDto Detail(MarketingAudience audience) =>
        new(
            audience.Id,
            audience.Code,
            audience.Name,
            audience.Segment.ToString(),
            audience.Description,
            audience.EstimatedSize,
            audience.IsActive,
            audience.CreatedAt,
            audience.ModifiedAt);

    public static AudienceOptionDto Option(MarketingAudience audience) =>
        new(
            audience.Id,
            audience.Code,
            audience.Name,
            audience.Segment.ToString(),
            audience.IsActive);
}

internal static class AudienceLoader
{
    public static async Task<MarketingAudience> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<MarketingAudience>()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Marketing audience", id);
}

internal static class AudienceNumbers
{
    public const string Prefix = "AUD-";

    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        var last = await db.Set<MarketingAudience>()
            .IgnoreQueryFilters()
            .Where(a => a.Code.StartsWith(Prefix))
            .OrderByDescending(a => a.Code)
            .Select(a => a.Code)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[Prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{Prefix}{next:0000}";
    }
}

public sealed record ListAudiencesQuery(
    string? Search,
    AudienceSegment? Segment,
    bool? Active,
    PageRequest Page) : IQuery<PagedResult<AudienceDto>>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.read";
}

internal sealed class ListAudiencesHandler(IApplicationDbContext db)
    : IQueryHandler<ListAudiencesQuery, PagedResult<AudienceDto>>
{
    public async Task<PagedResult<AudienceDto>> Handle(
        ListAudiencesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<MarketingAudience>().AsNoTracking().AsQueryable();

        if (request.Segment.HasValue) query = query.Where(a => a.Segment == request.Segment.Value);
        if (request.Active.HasValue) query = query.Where(a => a.IsActive == request.Active.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => a.Code.Contains(term)
                || a.Name.Contains(term)
                || (a.Description != null && a.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var audiences = await query
            .OrderByDescending(a => a.ModifiedAt ?? a.CreatedAt)
            .ThenByDescending(a => a.Code)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AudienceDto>(
            audiences.Select(AudienceProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record ListAudienceOptionsQuery
    : IQuery<IReadOnlyList<AudienceOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.read";
}

internal sealed class ListAudienceOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListAudienceOptionsQuery, IReadOnlyList<AudienceOptionDto>>
{
    public async Task<IReadOnlyList<AudienceOptionDto>> Handle(
        ListAudienceOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var audiences = await db.Set<MarketingAudience>().AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.Name)
            .ToListAsync(cancellationToken);

        return audiences.Select(AudienceProjection.Option).ToArray();
    }
}

public sealed record GetAudienceQuery(Guid Id) : IQuery<AudienceDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.read";
}

internal sealed class GetAudienceHandler(IApplicationDbContext db)
    : IQueryHandler<GetAudienceQuery, AudienceDto>
{
    public async Task<AudienceDto> Handle(GetAudienceQuery request, CancellationToken cancellationToken)
    {
        var audience = await db.Set<MarketingAudience>().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Marketing audience", request.Id);

        return AudienceProjection.Detail(audience);
    }
}

public sealed record CreateAudienceCommand(
    string Name,
    AudienceSegment Segment,
    string? Description,
    int EstimatedSize) : ICommand<AudienceDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.create";
}

internal sealed class CreateAudienceValidator : AbstractValidator<CreateAudienceCommand>
{
    public CreateAudienceValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(MarketingAudience.MaxNameLength);
        RuleFor(x => x.Segment).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(MarketingAudience.MaxDescriptionLength);
        RuleFor(x => x.EstimatedSize).GreaterThanOrEqualTo(0);
    }
}

internal sealed class CreateAudienceHandler(IApplicationDbContext db)
    : ICommandHandler<CreateAudienceCommand, AudienceDto>
{
    public async Task<AudienceDto> Handle(
        CreateAudienceCommand request,
        CancellationToken cancellationToken)
    {
        var code = await AudienceNumbers.NextAsync(db, cancellationToken);
        var audience = MarketingAudience.Create(code, request.Name, request.Segment,
            request.Description, request.EstimatedSize);
        db.Set<MarketingAudience>().Add(audience);
        await db.SaveChangesAsync(cancellationToken);

        return AudienceProjection.Detail(audience);
    }
}

public sealed record UpdateAudienceCommand(
    Guid Id,
    string Name,
    AudienceSegment Segment,
    string? Description,
    int EstimatedSize) : ICommand<AudienceDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.update";
}

internal sealed class UpdateAudienceValidator : AbstractValidator<UpdateAudienceCommand>
{
    public UpdateAudienceValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(MarketingAudience.MaxNameLength);
        RuleFor(x => x.Segment).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(MarketingAudience.MaxDescriptionLength);
        RuleFor(x => x.EstimatedSize).GreaterThanOrEqualTo(0);
    }
}

internal sealed class UpdateAudienceHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateAudienceCommand, AudienceDto>
{
    public async Task<AudienceDto> Handle(
        UpdateAudienceCommand request,
        CancellationToken cancellationToken)
    {
        var audience = await AudienceLoader.LoadAsync(db, request.Id, cancellationToken);
        audience.Update(request.Name, request.Segment, request.Description, request.EstimatedSize);
        await db.SaveChangesAsync(cancellationToken);

        return AudienceProjection.Detail(audience);
    }
}

public sealed record SetAudienceActiveCommand(Guid Id, bool IsActive)
    : ICommand<AudienceDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.audiences.activate";
}

internal sealed class SetAudienceActiveHandler(IApplicationDbContext db)
    : ICommandHandler<SetAudienceActiveCommand, AudienceDto>
{
    public async Task<AudienceDto> Handle(
        SetAudienceActiveCommand request,
        CancellationToken cancellationToken)
    {
        var audience = await AudienceLoader.LoadAsync(db, request.Id, cancellationToken);
        audience.SetActive(request.IsActive);
        await db.SaveChangesAsync(cancellationToken);

        return AudienceProjection.Detail(audience);
    }
}
