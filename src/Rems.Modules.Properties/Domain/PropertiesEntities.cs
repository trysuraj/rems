using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Properties.Domain;

public enum DevelopmentStatus { Planned, Selling, SoldOut, Completed, Archived }

public enum PlotStatus { Available, Blocked, Reserved, Allocated, Sold, HandedOver, Withdrawn }

public enum PlotType { Residential, Commercial, MixedUse, Amenity, Industrial }

public enum ReservationStatus { Active, Expired, Cancelled, Converted }

public sealed class Development : AggregateRoot
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? Region { get; set; }
    public string? AddressLine { get; set; }
    public string? Description { get; set; }
    public DevelopmentStatus Status { get; set; } = DevelopmentStatus.Planned;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? BoundaryGeoJson { get; set; }

    public ICollection<Phase> Phases { get; set; } = [];
    public ICollection<Plot> Plots { get; set; } = [];

    public static Development Create(string code, string name, string city, string? region, string? description)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("development.code.required", "Development code is required.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("development.name.required", "Development name is required.");

        return new Development
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            City = city.Trim(),
            Region = region?.Trim(),
            Description = description?.Trim(),
            Status = DevelopmentStatus.Selling
        };
    }

    public void ChangeStatus(DevelopmentStatus status) => Status = status;
}

public sealed class Phase : Entity
{
    public Guid DevelopmentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public Development? Development { get; set; }
    public ICollection<Block> Blocks { get; set; } = [];
}

public sealed class Block : Entity
{
    public Guid PhaseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Phase? Phase { get; set; }
}

public sealed class Plot : AggregateRoot
{
    public Guid DevelopmentId { get; set; }
    public Guid? PhaseId { get; set; }
    public Guid? BlockId { get; set; }
    public string PlotNumber { get; set; } = string.Empty;
    public PlotType PlotType { get; set; } = PlotType.Residential;
    public decimal AreaSqm { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "USD";
    public PlotStatus Status { get; set; } = PlotStatus.Available;
    public string? Facing { get; set; }
    public string? GeometryGeoJson { get; set; }
    public decimal? CentroidLatitude { get; set; }
    public decimal? CentroidLongitude { get; set; }
    public string? Notes { get; set; }

    public Development? Development { get; set; }
    public ICollection<PlotStatusHistory> StatusHistory { get; set; } = [];

    public static Plot Create(Guid developmentId, string plotNumber, PlotType type, decimal areaSqm, decimal price, string currency)
    {
        if (string.IsNullOrWhiteSpace(plotNumber)) throw new DomainException("plot.number.required", "Plot number is required.");
        if (areaSqm <= 0) throw new DomainException("plot.area.invalid", "Plot area must be greater than zero.");
        if (price < 0) throw new DomainException("plot.price.invalid", "Plot price cannot be negative.");

        return new Plot
        {
            DevelopmentId = developmentId,
            PlotNumber = plotNumber.Trim().ToUpperInvariant(),
            PlotType = type,
            AreaSqm = areaSqm,
            Price = price,
            Currency = string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant(),
            Status = PlotStatus.Available
        };
    }

    public void Reserve(string reason, Guid? by)
    {
        if (Status is not (PlotStatus.Available or PlotStatus.Blocked))
            throw new DomainException("plot.not_reservable", $"Plot {PlotNumber} cannot be reserved while it is {Status}.");

        Transition(PlotStatus.Reserved, reason, by);
    }

    public void Release(string reason, Guid? by)
    {
        if (Status != PlotStatus.Reserved)
            throw new DomainException("plot.not_releasable", $"Plot {PlotNumber} is not reserved.");

        Transition(PlotStatus.Available, reason, by);
    }

    public void MarkSold(string reason, Guid? by)
    {
        if (Status is not (PlotStatus.Reserved or PlotStatus.Allocated))
            throw new DomainException("plot.not_sellable", $"Plot {PlotNumber} cannot be sold from {Status}.");

        Transition(PlotStatus.Sold, reason, by);
    }

    /// <summary>
    /// Returns a plot to the available pool after a contract is cancelled or fails. A plot
    /// that has already been handed over or withdrawn cannot be released this way.
    /// </summary>
    public void ReturnToMarket(string reason, Guid? by)
    {
        if (Status is PlotStatus.HandedOver or PlotStatus.Withdrawn)
            throw new DomainException("plot.not_returnable", $"Plot {PlotNumber} cannot return to market from {Status}.");
        if (Status == PlotStatus.Available) return;

        Transition(PlotStatus.Available, reason, by);
    }

    private void Transition(PlotStatus to, string reason, Guid? by)
    {
        var from = Status;
        Status = to;
        StatusHistory.Add(new PlotStatusHistory
        {
            PlotId = Id,
            FromStatus = from,
            ToStatus = to,
            ChangedAt = DateTimeOffset.UtcNow,
            ChangedBy = by,
            Reason = reason
        });
    }
}

public sealed class PlotStatusHistory : Entity
{
    public Guid PlotId { get; set; }
    public PlotStatus FromStatus { get; set; }
    public PlotStatus ToStatus { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public Guid? ChangedBy { get; set; }
    public string? Reason { get; set; }
    public Plot? Plot { get; set; }
}

public sealed class Reservation : AggregateRoot
{
    public string Reference { get; set; } = string.Empty;
    public Guid PlotId { get; set; }
    public Guid? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
    public DateTimeOffset ReservedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public decimal DepositAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Notes { get; set; }
    public string? Source { get; set; }

    public Plot? Plot { get; set; }
    public ICollection<ReservationExtension> Extensions { get; set; } = [];

    public static Reservation Create(
        Plot plot,
        string customerName,
        string customerEmail,
        string customerPhone,
        decimal deposit,
        DateTimeOffset now,
        int holdHours,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            throw new DomainException("reservation.customer.required", "Customer name is required.");
        if (holdHours < 1)
            throw new DomainException("reservation.hold.invalid", "A reservation must be held for at least one hour.");

        var expiresAt = now.AddHours(holdHours);
        if (expiresAt <= now.AddHours(1))
            throw new DomainException("reservation.expiry.invalid", "Reservation expiry must be at least one hour in the future.");

        return new Reservation
        {
            Reference = $"RES-{now:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}",
            PlotId = plot.Id,
            CustomerName = customerName.Trim(),
            CustomerEmail = customerEmail.Trim().ToLowerInvariant(),
            CustomerPhone = customerPhone.Trim(),
            DepositAmount = deposit,
            Currency = plot.Currency,
            ReservedAt = now,
            ExpiresAt = expiresAt,
            Status = ReservationStatus.Active,
            Notes = notes?.Trim()
        };
    }

    public bool IsActive(DateTimeOffset now) => Status == ReservationStatus.Active && ExpiresAt > now;

    public void Extend(DateTimeOffset newExpiry, string reason, Guid? by, DateTimeOffset now)
    {
        if (Status != ReservationStatus.Active)
            throw new DomainException("reservation.not_active", "Only an active reservation can be extended.");
        if (newExpiry <= ExpiresAt)
            throw new DomainException("reservation.extend.invalid", "The new expiry must be later than the current expiry.");

        Extensions.Add(new ReservationExtension
        {
            ReservationId = Id,
            PreviousExpiry = ExpiresAt,
            NewExpiry = newExpiry,
            Reason = reason,
            ExtendedAt = now,
            ExtendedBy = by
        });

        ExpiresAt = newExpiry;
    }

    public void Cancel(string reason, Guid? by, DateTimeOffset now)
    {
        if (Status != ReservationStatus.Active)
            throw new DomainException("reservation.not_active", "Only an active reservation can be cancelled.");

        Status = ReservationStatus.Cancelled;
        Notes = string.IsNullOrWhiteSpace(Notes) ? reason : $"{Notes}{Environment.NewLine}{reason}";
    }

    public void MarkExpired() => Status = ReservationStatus.Expired;

    public void Convert() => Status = ReservationStatus.Converted;
}

public sealed class ReservationExtension : Entity
{
    public Guid ReservationId { get; set; }
    public DateTimeOffset PreviousExpiry { get; set; }
    public DateTimeOffset NewExpiry { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ExtendedAt { get; set; }
    public Guid? ExtendedBy { get; set; }
    public Reservation? Reservation { get; set; }
}
