using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Properties.Features.Developments;

public sealed record DevelopmentDto(
    Guid Id,
    string Code,
    string Name,
    string City,
    string? Region,
    string? AddressLine,
    string? Description,
    string Status,
    decimal? Latitude,
    decimal? Longitude,
    string? BoundaryGeoJson,
    int PlotCount,
    int AvailablePlots);

public sealed record CreateDevelopmentCommand(
    string Code,
    string Name,
    string City,
    string? Region,
    string? AddressLine,
    string? Description,
    decimal? Latitude,
    decimal? Longitude) : ICommand<DevelopmentDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.developments.create";
}

internal sealed class CreateDevelopmentValidator : FluentValidation.AbstractValidator<CreateDevelopmentCommand>
{
    public CreateDevelopmentValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.City).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Region).MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
    }
}

internal sealed class CreateDevelopmentHandler(IApplicationDbContext db)
    : ICommandHandler<CreateDevelopmentCommand, DevelopmentDto>
{
    public async Task<DevelopmentDto> Handle(CreateDevelopmentCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await db.Set<Development>().AnyAsync(d => d.Code == code, cancellationToken);
        if (exists) throw new ConflictException($"A development with code '{code}' already exists.");

        var development = Development.Create(request.Code, request.Name, request.City, request.Region, request.Description);
        development.AddressLine = request.AddressLine;
        development.Latitude = request.Latitude;
        development.Longitude = request.Longitude;

        db.Set<Development>().Add(development);
        await db.SaveChangesAsync(cancellationToken);

        return new DevelopmentDto(development.Id, development.Code, development.Name, development.City,
            development.Region, development.AddressLine, development.Description, development.Status.ToString(),
            development.Latitude, development.Longitude, development.BoundaryGeoJson, 0, 0);
    }
}

public sealed record ListDevelopmentsQuery(string? Search, PageRequest Page)
    : IQuery<PagedResult<DevelopmentDto>>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.developments.read";
}

internal sealed class ListDevelopmentsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDevelopmentsQuery, PagedResult<DevelopmentDto>>
{
    public async Task<PagedResult<DevelopmentDto>> Handle(ListDevelopmentsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Development>().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(d => d.Name.Contains(term) || d.Code.Contains(term) || d.City.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(d => d.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(d => new DevelopmentDto(
                d.Id, d.Code, d.Name, d.City, d.Region, d.AddressLine, d.Description, d.Status.ToString(),
                d.Latitude, d.Longitude, d.BoundaryGeoJson,
                d.Plots.Count,
                d.Plots.Count(p => p.Status == PlotStatus.Available)))
            .ToListAsync(cancellationToken);

        return new PagedResult<DevelopmentDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetDevelopmentQuery(Guid Id) : IQuery<DevelopmentDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.developments.read";
}

internal sealed class GetDevelopmentHandler(IApplicationDbContext db)
    : IQueryHandler<GetDevelopmentQuery, DevelopmentDto>
{
    public async Task<DevelopmentDto> Handle(GetDevelopmentQuery request, CancellationToken cancellationToken)
    {
        var dto = await db.Set<Development>().AsNoTracking()
            .Where(d => d.Id == request.Id)
            .Select(d => new DevelopmentDto(
                d.Id, d.Code, d.Name, d.City, d.Region, d.AddressLine, d.Description, d.Status.ToString(),
                d.Latitude, d.Longitude, d.BoundaryGeoJson,
                d.Plots.Count,
                d.Plots.Count(p => p.Status == PlotStatus.Available)))
            .FirstOrDefaultAsync(cancellationToken);

        return dto ?? throw new NotFoundException("Development", request.Id);
    }
}
