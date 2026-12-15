namespace Rems.Web.Models;

public sealed record AssetChartPointDto(string Label, decimal Value);

public sealed record MaintenanceRecordDto(
    Guid Id,
    string Description,
    string Type,
    string Status,
    DateOnly ScheduledDate,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? Vendor,
    decimal Cost,
    string? Notes);

public sealed record AssetDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Location,
    string? Custodian,
    string? SerialNumber,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    string Currency,
    int UsefulLifeYears,
    decimal SalvageValue,
    string Status,
    string? Notes,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? DisposedAt,
    decimal? DisposalProceeds,
    string? DisposalReason,
    decimal AccumulatedDepreciation,
    decimal NetBookValue,
    decimal MonthlyDepreciation,
    DateOnly? NextMaintenanceDate,
    IReadOnlyList<MaintenanceRecordDto> Maintenance);

public sealed record AssetListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Location,
    string Status,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    decimal AccumulatedDepreciation,
    decimal NetBookValue,
    int OpenMaintenance,
    DateOnly? NextMaintenanceDate);

public sealed record MaintenanceItemDto(
    Guid Id,
    Guid AssetId,
    string AssetNumber,
    string AssetName,
    string Description,
    string Type,
    string Status,
    DateOnly ScheduledDate,
    string? Vendor,
    decimal Cost);

public sealed record AssetDashboardDto(
    int TotalAssets,
    int InService,
    int UnderMaintenance,
    int Disposed,
    decimal TotalCost,
    decimal AccumulatedDepreciation,
    decimal NetBookValue,
    int OpenMaintenance,
    int DueSoon,
    decimal MaintenanceSpend,
    DateOnly AsOf,
    IReadOnlyList<AssetChartPointDto> CostByCategory,
    IReadOnlyList<AssetChartPointDto> MaintenanceByMonth,
    IReadOnlyList<AssetListItemDto> RecentAssets,
    IReadOnlyList<MaintenanceItemDto> UpcomingMaintenance);
