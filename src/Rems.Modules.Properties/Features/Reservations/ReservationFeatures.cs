using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Properties.Features.Reservations;

public sealed record ReservationDto(
    Guid Id,
    string Reference,
    Guid PlotId,
    string PlotNumber,
    string DevelopmentName,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    string Status,
    DateTimeOffset ReservedAt,
    DateTimeOffset ExpiresAt,
    decimal DepositAmount,
    string Currency,
    string? Notes,
    string? Source);

public sealed record ReservePlotCommand(
    Guid PlotId,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    decimal DepositAmount,
    int HoldHours,
    string? Notes,
    string? Source) : ICommand<ReservationDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.reservations.create";
}

internal sealed class ReservePlotValidator : FluentValidation.AbstractValidator<ReservePlotCommand>
{
    public ReservePlotValidator()
    {
        RuleFor(x => x.PlotId).NotEmpty();
        RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CustomerEmail).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.CustomerPhone).NotEmpty().MaximumLength(40);
        RuleFor(x => x.DepositAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.HoldHours).InclusiveBetween(1, 24 * 30);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class ReservePlotHandler(IApplicationDbContext db, IClock clock, ICurrentUser currentUser)
    : ICommandHandler<ReservePlotCommand, ReservationDto>
{
    public async Task<ReservationDto> Handle(ReservePlotCommand request, CancellationToken cancellationToken)
    {
        var plot = await db.Set<Plot>()
            .Include(p => p.Development)
            .Include(p => p.StatusHistory)
            .FirstOrDefaultAsync(p => p.Id == request.PlotId, cancellationToken)
            ?? throw new NotFoundException("Plot", request.PlotId);

        var now = clock.UtcNow;
        var hasActive = await db.Set<Reservation>().AnyAsync(
            r => r.PlotId == plot.Id && r.Status == ReservationStatus.Active && r.ExpiresAt > now, cancellationToken);

        if (hasActive)
            throw new ConflictException($"Plot {plot.PlotNumber} already has an active reservation.");

        var reservation = Reservation.Create(plot, request.CustomerName, request.CustomerEmail, request.CustomerPhone,
            request.DepositAmount, now, request.HoldHours, request.Notes);
        reservation.Source = request.Source;

        plot.Reserve($"Reserved by {request.CustomerName}", currentUser.UserId);

        db.Set<Reservation>().Add(reservation);
        await db.SaveChangesAsync(cancellationToken);

        return new ReservationDto(reservation.Id, reservation.Reference, plot.Id, plot.PlotNumber,
            plot.Development?.Name ?? string.Empty, reservation.CustomerName, reservation.CustomerEmail,
            reservation.CustomerPhone, reservation.Status.ToString(), reservation.ReservedAt, reservation.ExpiresAt,
            reservation.DepositAmount, reservation.Currency, reservation.Notes, reservation.Source);
    }
}

public sealed record CancelReservationCommand(Guid ReservationId, string Reason)
    : ICommand<ReservationDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.reservations.cancel";
}

internal sealed class CancelReservationValidator : FluentValidation.AbstractValidator<CancelReservationCommand>
{
    public CancelReservationValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class CancelReservationHandler(IApplicationDbContext db, IClock clock, ICurrentUser currentUser)
    : ICommandHandler<CancelReservationCommand, ReservationDto>
{
    public async Task<ReservationDto> Handle(CancelReservationCommand request, CancellationToken cancellationToken)
    {
        var reservation = await db.Set<Reservation>()
            .Include(r => r.Plot)
            .FirstOrDefaultAsync(r => r.Id == request.ReservationId, cancellationToken)
            ?? throw new NotFoundException("Reservation", request.ReservationId);

        var plot = reservation.Plot ?? throw new NotFoundException("Plot", reservation.PlotId);
        var now = clock.UtcNow;

        reservation.Cancel(request.Reason, currentUser.UserId, now);
        plot.Release($"Reservation {reservation.Reference} cancelled", currentUser.UserId);
        await db.SaveChangesAsync(cancellationToken);

        var developmentName = await db.Set<Development>()
            .Where(d => d.Id == plot.DevelopmentId).Select(d => d.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new ReservationDto(reservation.Id, reservation.Reference, plot.Id, plot.PlotNumber,
            developmentName, reservation.CustomerName, reservation.CustomerEmail, reservation.CustomerPhone,
            reservation.Status.ToString(), reservation.ReservedAt, reservation.ExpiresAt, reservation.DepositAmount,
            reservation.Currency, reservation.Notes, reservation.Source);
    }
}

public sealed record ExtendReservationCommand(Guid ReservationId, DateTimeOffset NewExpiry, string Reason)
    : ICommand<ReservationDto>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.reservations.extend";
}

internal sealed class ExtendReservationValidator : FluentValidation.AbstractValidator<ExtendReservationCommand>
{
    public ExtendReservationValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.NewExpiry).GreaterThan(DateTimeOffset.UtcNow);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class ExtendReservationHandler(IApplicationDbContext db, IClock clock, ICurrentUser currentUser)
    : ICommandHandler<ExtendReservationCommand, ReservationDto>
{
    public async Task<ReservationDto> Handle(ExtendReservationCommand request, CancellationToken cancellationToken)
    {
        var reservation = await db.Set<Reservation>()
            .Include(r => r.Plot)
            .Include(r => r.Extensions)
            .FirstOrDefaultAsync(r => r.Id == request.ReservationId, cancellationToken)
            ?? throw new NotFoundException("Reservation", request.ReservationId);

        var plot = reservation.Plot ?? throw new NotFoundException("Plot", reservation.PlotId);
        reservation.Extend(request.NewExpiry, request.Reason, currentUser.UserId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var developmentName = await db.Set<Development>()
            .Where(d => d.Id == plot.DevelopmentId).Select(d => d.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new ReservationDto(reservation.Id, reservation.Reference, plot.Id, plot.PlotNumber,
            developmentName, reservation.CustomerName, reservation.CustomerEmail, reservation.CustomerPhone,
            reservation.Status.ToString(), reservation.ReservedAt, reservation.ExpiresAt, reservation.DepositAmount,
            reservation.Currency, reservation.Notes, reservation.Source);
    }
}

public sealed record ListReservationsQuery(ReservationStatus? Status, string? Search, PageRequest Page)
    : IQuery<PagedResult<ReservationDto>>, ISecuredRequest
{
    public string? RequiredModule => "properties";
    public string? RequiredPermission => "properties.reservations.read";
}

internal sealed class ListReservationsHandler(IApplicationDbContext db)
    : IQueryHandler<ListReservationsQuery, PagedResult<ReservationDto>>
{
    public async Task<PagedResult<ReservationDto>> Handle(ListReservationsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Reservation>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(r => r.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(r => r.Reference.Contains(term) || r.CustomerName.Contains(term) || r.CustomerEmail.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(r => r.ReservedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(r => new ReservationDto(
                r.Id, r.Reference, r.PlotId, r.Plot!.PlotNumber, r.Plot.Development!.Name,
                r.CustomerName, r.CustomerEmail, r.CustomerPhone, r.Status.ToString(),
                r.ReservedAt, r.ExpiresAt, r.DepositAmount, r.Currency, r.Notes, r.Source))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReservationDto>(items, page.SafePage, page.SafePageSize, total);
    }
}
