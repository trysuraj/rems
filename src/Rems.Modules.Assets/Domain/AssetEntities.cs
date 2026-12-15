using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Assets.Domain;

public enum AssetCategory { Land, Buildings, Plant, Vehicles, Equipment, Furniture, ItEquipment, Other }

public enum AssetStatus { InService, UnderMaintenance, Disposed }

public enum MaintenanceType { Preventive, Corrective, Inspection }

public enum MaintenanceStatus { Scheduled, InProgress, Completed, Cancelled }

/// <summary>A registered fixed asset with a straight-line depreciation profile.</summary>
public sealed class Asset : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AssetCategory Category { get; set; } = AssetCategory.Equipment;
    public string? Location { get; set; }
    public string? Custodian { get; set; }
    public string? SerialNumber { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public string Currency { get; set; } = "USD";
    public int UsefulLifeYears { get; set; } = 5;
    public decimal SalvageValue { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.InService;
    public string? Notes { get; set; }
    public DateTimeOffset? DisposedAt { get; set; }
    public decimal? DisposalProceeds { get; set; }
    public string? DisposalReason { get; set; }

    public ICollection<MaintenanceRecord> Maintenance { get; set; } = [];

    public static Asset Create(
        string number,
        string name,
        AssetCategory category,
        string? location,
        string? custodian,
        string? serialNumber,
        DateOnly purchaseDate,
        decimal purchaseCost,
        string currency,
        int usefulLifeYears,
        decimal salvageValue,
        string? notes)
    {
        Validate(number, name, purchaseDate, purchaseCost, usefulLifeYears, salvageValue);

        return new Asset
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = category,
            Location = Clean(location),
            Custodian = Clean(custodian),
            SerialNumber = Clean(serialNumber),
            PurchaseDate = purchaseDate,
            PurchaseCost = Round(purchaseCost),
            Currency = NormaliseCurrency(currency),
            UsefulLifeYears = usefulLifeYears,
            SalvageValue = Round(salvageValue),
            Status = AssetStatus.InService,
            Notes = Clean(notes)
        };
    }

    public void Update(
        string name,
        AssetCategory category,
        string? location,
        string? custodian,
        string? serialNumber,
        DateOnly purchaseDate,
        decimal purchaseCost,
        string currency,
        int usefulLifeYears,
        decimal salvageValue,
        string? notes)
    {
        if (Status == AssetStatus.Disposed)
            throw new DomainException("asset.disposed", "A disposed asset can no longer be edited.");

        Validate(Number, name, purchaseDate, purchaseCost, usefulLifeYears, salvageValue);

        Name = name.Trim();
        Category = category;
        Location = Clean(location);
        Custodian = Clean(custodian);
        SerialNumber = Clean(serialNumber);
        PurchaseDate = purchaseDate;
        PurchaseCost = Round(purchaseCost);
        Currency = NormaliseCurrency(currency);
        UsefulLifeYears = usefulLifeYears;
        SalvageValue = Round(salvageValue);
        Notes = Clean(notes);
    }

    public MaintenanceRecord ScheduleMaintenance(
        string description,
        MaintenanceType type,
        DateOnly scheduledDate,
        string? vendor,
        decimal estimatedCost,
        string? notes)
    {
        if (Status == AssetStatus.Disposed)
            throw new DomainException("asset.disposed", "A disposed asset cannot receive maintenance.");

        var record = MaintenanceRecord.Create(Id, description, type, scheduledDate, vendor, estimatedCost, notes);
        Maintenance.Add(record);
        return record;
    }

    public void StartMaintenance(Guid recordId, DateTimeOffset now)
    {
        var record = Find(recordId);
        record.Start(now);
        Status = AssetStatus.UnderMaintenance;
    }

    public void CompleteMaintenance(Guid recordId, DateOnly completedOn, decimal cost, string? vendor, string? notes)
    {
        var record = Find(recordId);
        record.Complete(completedOn, cost, vendor, notes);
        SyncStatus();
    }

    public void CancelMaintenance(Guid recordId)
    {
        var record = Find(recordId);
        record.Cancel();
        SyncStatus();
    }

    public void Dispose(decimal? proceeds, string reason, DateTimeOffset now)
    {
        if (Status == AssetStatus.Disposed)
            throw new DomainException("asset.already_disposed", "This asset has already been disposed.");
        if (Maintenance.Any(m => m.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress))
            throw new DomainException("asset.maintenance.open",
                "Close or cancel open maintenance before disposing the asset.");
        if (proceeds is < 0)
            throw new DomainException("asset.disposal.proceeds", "Disposal proceeds cannot be negative.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("asset.disposal.reason", "A disposal reason is required.");

        Status = AssetStatus.Disposed;
        DisposedAt = now;
        DisposalProceeds = proceeds is null ? null : Round(proceeds.Value);
        DisposalReason = reason.Trim();
    }

    internal static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private MaintenanceRecord Find(Guid recordId) =>
        Maintenance.FirstOrDefault(m => m.Id == recordId)
        ?? throw new DomainException("asset.maintenance.missing", "The maintenance record does not exist.");

    private void SyncStatus()
    {
        if (Status == AssetStatus.Disposed) return;
        Status = Maintenance.Any(m => m.Status == MaintenanceStatus.InProgress)
            ? AssetStatus.UnderMaintenance
            : AssetStatus.InService;
    }

    private static void Validate(
        string number,
        string name,
        DateOnly purchaseDate,
        decimal purchaseCost,
        int usefulLifeYears,
        decimal salvageValue)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("asset.number.required", "An asset number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("asset.name.required", "An asset name is required.");
        if (purchaseDate == default)
            throw new DomainException("asset.purchase_date.required", "A purchase date is required.");
        if (purchaseCost <= 0)
            throw new DomainException("asset.cost.invalid", "The purchase cost must be greater than zero.");
        if (usefulLifeYears is < 1 or > 80)
            throw new DomainException("asset.life.invalid", "The useful life must be between 1 and 80 years.");
        if (salvageValue < 0)
            throw new DomainException("asset.salvage.invalid", "The salvage value cannot be negative.");
        if (salvageValue >= purchaseCost)
            throw new DomainException("asset.salvage.invalid",
                "The salvage value must be lower than the purchase cost.");
    }

    private static string NormaliseCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "USD" : value.Trim().ToUpperInvariant();
}

/// <summary>A scheduled, in-progress or completed maintenance job for an asset.</summary>
public sealed class MaintenanceRecord : Entity
{
    public Guid AssetId { get; set; }
    public string Description { get; set; } = string.Empty;
    public MaintenanceType Type { get; set; } = MaintenanceType.Preventive;
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Scheduled;
    public DateOnly ScheduledDate { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Vendor { get; set; }
    public decimal Cost { get; set; }
    public string? Notes { get; set; }

    public Asset? Asset { get; set; }

    public static MaintenanceRecord Create(
        Guid assetId,
        string description,
        MaintenanceType type,
        DateOnly scheduledDate,
        string? vendor,
        decimal estimatedCost,
        string? notes)
    {
        Validate(description, scheduledDate, estimatedCost);

        return new MaintenanceRecord
        {
            AssetId = assetId,
            Description = description.Trim(),
            Type = type,
            Status = MaintenanceStatus.Scheduled,
            ScheduledDate = scheduledDate,
            Vendor = Asset.Clean(vendor),
            Cost = Asset.Round(estimatedCost),
            Notes = Asset.Clean(notes)
        };
    }

    public void Update(
        string description,
        MaintenanceType type,
        DateOnly scheduledDate,
        string? vendor,
        decimal estimatedCost,
        string? notes)
    {
        if (Status != MaintenanceStatus.Scheduled)
            throw new DomainException("asset.maintenance.locked",
                "Only a scheduled maintenance job can be changed.");

        Validate(description, scheduledDate, estimatedCost);

        Description = description.Trim();
        Type = type;
        ScheduledDate = scheduledDate;
        Vendor = Asset.Clean(vendor);
        Cost = Asset.Round(estimatedCost);
        Notes = Asset.Clean(notes);
    }

    public void Start(DateTimeOffset now)
    {
        if (Status != MaintenanceStatus.Scheduled)
            throw new DomainException("asset.maintenance.not_scheduled",
                "Only a scheduled maintenance job can be started.");

        Status = MaintenanceStatus.InProgress;
        StartedAt = now;
    }

    public void Complete(DateOnly completedOn, decimal cost, string? vendor, string? notes)
    {
        if (Status != MaintenanceStatus.InProgress)
            throw new DomainException("asset.maintenance.not_started",
                "Only an in-progress maintenance job can be completed.");
        if (completedOn == default)
            throw new DomainException("asset.maintenance.completed_on",
                "A completion date is required.");
        if (cost < 0)
            throw new DomainException("asset.maintenance.cost", "The maintenance cost cannot be negative.");

        Status = MaintenanceStatus.Completed;
        CompletedAt = new DateTimeOffset(completedOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        Cost = Asset.Round(cost);
        Vendor = Asset.Clean(vendor);
        Notes = Asset.Clean(notes);
    }

    public void Cancel()
    {
        if (Status is not (MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress))
            throw new DomainException("asset.maintenance.not_open",
                "Only a scheduled or in-progress maintenance job can be cancelled.");

        Status = MaintenanceStatus.Cancelled;
    }

    private static void Validate(string description, DateOnly scheduledDate, decimal estimatedCost)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("asset.maintenance.description",
                "A maintenance description is required.");
        if (scheduledDate == default)
            throw new DomainException("asset.maintenance.date", "A scheduled date is required.");
        if (estimatedCost < 0)
            throw new DomainException("asset.maintenance.cost", "The maintenance cost cannot be negative.");
    }
}
