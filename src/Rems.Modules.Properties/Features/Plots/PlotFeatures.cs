using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Properties.Features.Plots;

public sealed record PlotDto(
    Guid Id,
    Guid DevelopmentId,
    string DevelopmentName,
    string PlotNumber,
    string PlotType,
    decimal AreaSqm,
    decimal Price,
    string Currency,
    string Status,
    string? Facing,
    decimal? CentroidLatitude,
    decimal? CentroidLongitude,
    string? GeometryGeoJson,
    string? Notes,
    Guid? ActiveReservationId,
    DateTimeOffset? ReservationExpiresAt);

public sealed record CreatePlotCommand(
    Guid DevelopmentId,
    string PlotNumber,
    PlotType PlotType,
    decimal AreaSqm,
    decimal Price,
    string Currency,
    string? Facing,
    decimal? CentroidLatitude,
    decimal? CentroidLongitude,
    string? GeometryGeoJson,
    string? Notes) : ICommand<PlotDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.plots.create";
}

internal sealed class CreatePlotValidator : FluentValidation.AbstractValidator<CreatePlotCommand>
{
    public CreatePlotValidator()
    {
        RuleFor(x => x.DevelopmentId).NotEmpty();
        RuleFor(x => x.PlotNumber).NotEmpty().MaximumLength(32);
        RuleFor(x => x.AreaSqm).GreaterThan(0);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.GeometryGeoJson).MaximumLength(8000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

internal sealed class CreatePlotHandler(IApplicationDbContext db)
    : ICommandHandler<CreatePlotCommand, PlotDto>
{
    public async Task<PlotDto> Handle(CreatePlotCommand request, CancellationToken cancellationToken)
    {
        var development = await db.Set<Development>().FirstOrDefaultAsync(d => d.Id == request.DevelopmentId, cancellationToken)
            ?? throw new NotFoundException("Development", request.DevelopmentId);

        var plotNumber = request.PlotNumber.Trim().ToUpperInvariant();
        var duplicate = await db.Set<Plot>().AnyAsync(
            p => p.DevelopmentId == request.DevelopmentId && p.PlotNumber == plotNumber, cancellationToken);
        if (duplicate) throw new ConflictException($"Plot '{plotNumber}' already exists in this development.");

        var plot = Plot.Create(request.DevelopmentId, plotNumber, request.PlotType, request.AreaSqm, request.Price, request.Currency);
        plot.Facing = request.Facing;
        plot.CentroidLatitude = request.CentroidLatitude;
        plot.CentroidLongitude = request.CentroidLongitude;
        plot.GeometryGeoJson = request.GeometryGeoJson;
        plot.Notes = request.Notes;

        db.Set<Plot>().Add(plot);
        await db.SaveChangesAsync(cancellationToken);

        return new PlotDto(plot.Id, plot.DevelopmentId, development.Name, plot.PlotNumber, plot.PlotType.ToString(),
            plot.AreaSqm, plot.Price, plot.Currency, plot.Status.ToString(), plot.Facing,
            plot.CentroidLatitude, plot.CentroidLongitude, plot.GeometryGeoJson, plot.Notes, null, null);
    }
}

public sealed record ListPlotsQuery(Guid? DevelopmentId, PlotStatus? Status, string? Search, PageRequest Page)
    : IQuery<PagedResult<PlotDto>>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.plots.read";
}

internal sealed class ListPlotsHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<ListPlotsQuery, PagedResult<PlotDto>>
{
    public async Task<PagedResult<PlotDto>> Handle(ListPlotsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var now = clock.UtcNow;
        var query = db.Set<Plot>().AsNoTracking();

        if (request.DevelopmentId.HasValue)
            query = query.Where(p => p.DevelopmentId == request.DevelopmentId.Value);

        if (request.Status.HasValue)
            query = query.Where(p => p.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p => p.PlotNumber.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(p => p.PlotNumber)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(p => new PlotDto(
                p.Id, p.DevelopmentId, p.Development!.Name, p.PlotNumber, p.PlotType.ToString(),
                p.AreaSqm, p.Price, p.Currency, p.Status.ToString(), p.Facing,
                p.CentroidLatitude, p.CentroidLongitude, p.GeometryGeoJson, p.Notes,
                db.Set<Reservation>().Where(r => r.PlotId == p.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now)
                    .Select(r => (Guid?)r.Id).FirstOrDefault(),
                db.Set<Reservation>().Where(r => r.PlotId == p.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now)
                    .Select(r => (DateTimeOffset?)r.ExpiresAt).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new PagedResult<PlotDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetPlotQuery(Guid Id) : IQuery<PlotDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.plots.read";
}

internal sealed class GetPlotHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetPlotQuery, PlotDto>
{
    public async Task<PlotDto> Handle(GetPlotQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var dto = await db.Set<Plot>().AsNoTracking()
            .Where(p => p.Id == request.Id)
            .Select(p => new PlotDto(
                p.Id, p.DevelopmentId, p.Development!.Name, p.PlotNumber, p.PlotType.ToString(),
                p.AreaSqm, p.Price, p.Currency, p.Status.ToString(), p.Facing,
                p.CentroidLatitude, p.CentroidLongitude, p.GeometryGeoJson, p.Notes,
                db.Set<Reservation>().Where(r => r.PlotId == p.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now)
                    .Select(r => (Guid?)r.Id).FirstOrDefault(),
                db.Set<Reservation>().Where(r => r.PlotId == p.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now)
                    .Select(r => (DateTimeOffset?)r.ExpiresAt).FirstOrDefault()))
            .FirstOrDefaultAsync(cancellationToken);

        return dto ?? throw new NotFoundException("Plot", request.Id);
    }
}

public sealed record UpdatePlotPriceCommand(Guid Id, decimal Price, string Currency)
    : ICommand<PlotDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.plots.update";
}

internal sealed class UpdatePlotPriceValidator : FluentValidation.AbstractValidator<UpdatePlotPriceCommand>
{
    public UpdatePlotPriceValidator()
    {
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

internal sealed class UpdatePlotPriceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdatePlotPriceCommand, PlotDto>
{
    public async Task<PlotDto> Handle(UpdatePlotPriceCommand request, CancellationToken cancellationToken)
    {
        var plot = await db.Set<Plot>().FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Plot", request.Id);

        if (plot.Status is PlotStatus.Sold or PlotStatus.HandedOver)
            throw new DomainException("plot.price.locked", "A sold plot's price cannot be changed.");

        plot.Price = request.Price;
        plot.Currency = request.Currency.Trim().ToUpperInvariant();
        await db.SaveChangesAsync(cancellationToken);

        var developmentName = await db.Set<Development>()
            .Where(d => d.Id == plot.DevelopmentId).Select(d => d.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var now = clock.UtcNow;
        var reservation = await db.Set<Reservation>().AsNoTracking()
            .Where(r => r.PlotId == plot.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now)
            .OrderBy(r => r.ExpiresAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new PlotDto(plot.Id, plot.DevelopmentId, developmentName, plot.PlotNumber, plot.PlotType.ToString(),
            plot.AreaSqm, plot.Price, plot.Currency, plot.Status.ToString(), plot.Facing,
            plot.CentroidLatitude, plot.CentroidLongitude, plot.GeometryGeoJson, plot.Notes,
            reservation?.Id, reservation?.ExpiresAt);
    }
}
