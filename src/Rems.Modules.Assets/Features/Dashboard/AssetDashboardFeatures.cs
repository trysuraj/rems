using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Assets.Features.Assets;
using Rems.Modules.Assets.Features.Maintenance;
using Rems.Modules.Assets.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Assets.Features.Dashboard;

public sealed record AssetChartPointDto(string Label, decimal Value);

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

public sealed record GetAssetDashboardQuery : IQuery<AssetDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.dashboard.read";
}

internal sealed class GetAssetDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetAssetDashboardQuery, AssetDashboardDto>
{
    public async Task<AssetDashboardDto> Handle(
        GetAssetDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var assets = await db.Set<Asset>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var records = await db.Set<MaintenanceRecord>().AsNoTracking()
            .ToListAsync(cancellationToken);

        var byAsset = records.GroupBy(r => r.AssetId).ToDictionary(g => g.Key, g => g.ToArray());

        var totalCost = 0m;
        var accumulated = 0m;
        var netBookValue = 0m;
        var costByCategory = new Dictionary<AssetCategory, decimal>();

        foreach (var asset in assets)
        {
            var (assetAccumulated, assetNetBookValue) = AssetMath.DepreciationAt(asset, today);
            totalCost += asset.PurchaseCost;
            accumulated += assetAccumulated;
            netBookValue += assetNetBookValue;

            costByCategory.TryGetValue(asset.Category, out var existing);
            costByCategory[asset.Category] = existing + asset.PurchaseCost;
        }

        var open = records
            .Where(r => r.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress)
            .OrderBy(r => r.ScheduledDate)
            .ToArray();
        var dueSoonCutoff = today.AddDays(30);
        var dueSoon = open.Count(r => r.ScheduledDate <= dueSoonCutoff);

        var completedThisYear = records
            .Where(r => r.Status == MaintenanceStatus.Completed
                && r.CompletedAt.HasValue
                && r.CompletedAt.Value.Year == today.Year)
            .ToArray();
        var maintenanceSpend = completedThisYear.Sum(r => r.Cost);

        var monthly = completedThisYear
            .GroupBy(r => r.CompletedAt!.Value.Month)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Cost));

        var months = new List<AssetChartPointDto>(12);
        for (var month = 1; month <= 12; month++)
        {
            var label = new DateOnly(today.Year, month, 1).ToString("MMM");
            months.Add(new AssetChartPointDto(label, monthly.TryGetValue(month, out var value) ? value : 0m));
        }

        var categoryPoints = costByCategory
            .Where(p => p.Value > 0)
            .OrderByDescending(p => p.Value)
            .Select(p => new AssetChartPointDto(Label(p.Key.ToString()), p.Value))
            .ToArray();

        var assetsById = assets.ToDictionary(a => a.Id);

        var recent = assets
            .Where(a => a.Status != AssetStatus.Disposed)
            .OrderByDescending(a => a.PurchaseDate)
            .ThenBy(a => a.Number)
            .Take(5)
            .Select(a =>
            {
                byAsset.TryGetValue(a.Id, out var assetRecords);
                return AssetProjection.ListItem(a, assetRecords ?? [], today);
            })
            .ToArray();

        var upcoming = open
            .Where(r => assetsById.ContainsKey(r.AssetId))
            .Take(6)
            .Select(r =>
            {
                var asset = assetsById[r.AssetId];
                return new MaintenanceItemDto(
                    r.Id,
                    r.AssetId,
                    asset.Number,
                    asset.Name,
                    r.Description,
                    r.Type.ToString(),
                    r.Status.ToString(),
                    r.ScheduledDate,
                    r.Vendor,
                    r.Cost);
            })
            .ToArray();

        return new AssetDashboardDto(
            assets.Count,
            assets.Count(a => a.Status == AssetStatus.InService),
            assets.Count(a => a.Status == AssetStatus.UnderMaintenance),
            assets.Count(a => a.Status == AssetStatus.Disposed),
            AssetMath.Round(totalCost),
            AssetMath.Round(accumulated),
            AssetMath.Round(netBookValue),
            open.Length,
            dueSoon,
            AssetMath.Round(maintenanceSpend),
            today,
            categoryPoints,
            months,
            recent,
            upcoming);
    }

    private static string Label(string category) => category switch
    {
        "ItEquipment" => "IT",
        "Equipment" => "Equip.",
        _ => category
    };
}
