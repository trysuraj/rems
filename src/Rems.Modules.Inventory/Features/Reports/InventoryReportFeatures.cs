using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Inventory.Features.Reports;

public sealed record InventoryChartPointDto(string Label, decimal Value);

public sealed record LowStockItemDto(
    Guid Id,
    string Code,
    string Name,
    string Unit,
    decimal OnHand,
    decimal ReorderLevel);

public sealed record RecentMovementDto(
    Guid Id,
    string Number,
    string ItemName,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    DateOnly Date);

public sealed record InventoryDashboardDto(
    decimal TotalStockValue,
    int TotalItems,
    int LowStockCount,
    int MovementsThisMonth,
    int ActiveStores,
    IReadOnlyList<InventoryChartPointDto> StockValueByCategory,
    IReadOnlyList<InventoryChartPointDto> MovementsByMonth,
    IReadOnlyList<LowStockItemDto> LowStockItems,
    IReadOnlyList<RecentMovementDto> RecentMovements);

public sealed record GetInventoryDashboardQuery
    : IQuery<InventoryDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.dashboard.read";
}

internal sealed class GetInventoryDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetInventoryDashboardQuery, InventoryDashboardDto>
{
    public async Task<InventoryDashboardDto> Handle(
        GetInventoryDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var sixMonthStart = monthStart.AddMonths(-5);

        var items = await db.Set<InventoryItem>().AsNoTracking().ToListAsync(cancellationToken);
        var balances = await StockBalances.ForItemsAsync(db, items.Select(i => i.Id).ToArray(), cancellationToken);

        decimal OnHand(InventoryItem item) =>
            balances.TryGetValue(item.Id, out var qty) ? qty : 0m;

        var totalValue = InventoryItem.Round(items.Sum(i => OnHand(i) * i.UnitCost));
        var lowStock = items
            .Where(i => i.Status == ItemStatus.Active
                && i.ReorderLevel > 0
                && OnHand(i) <= i.ReorderLevel)
            .OrderBy(i => OnHand(i) - i.ReorderLevel)
            .ToArray();

        var movementsThisMonth = await db.Set<StockMovement>().AsNoTracking()
            .CountAsync(m => m.Date >= monthStart && m.Date <= today, cancellationToken);

        var activeStores = await db.Set<Store>().AsNoTracking()
            .CountAsync(s => s.Status == StoreStatus.Active, cancellationToken);

        var byCategory = items
            .GroupBy(i => i.Category)
            .Select(g => new InventoryChartPointDto(
                g.Key.ToString(),
                InventoryItem.Round(g.Sum(i => OnHand(i) * i.UnitCost))))
            .Where(p => p.Value != 0)
            .OrderByDescending(p => p.Value)
            .ToArray();

        var months = new List<InventoryChartPointDto>();
        for (var offset = 0; offset < 6; offset++)
        {
            var month = sixMonthStart.AddMonths(offset);
            var count = await db.Set<StockMovement>().AsNoTracking()
                .CountAsync(m => m.Date.Year == month.Year && m.Date.Month == month.Month,
                    cancellationToken);
            months.Add(new InventoryChartPointDto(month.ToString("MMM"), count));
        }

        var stores = await db.Set<Store>().AsNoTracking()
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var recentMovements = await db.Set<StockMovement>().AsNoTracking()
            .OrderByDescending(m => m.Date)
            .ThenByDescending(m => m.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        var recentItemIds = recentMovements.Select(m => m.ItemId).Distinct().ToArray();
        var recentItems = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => recentItemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);

        return new InventoryDashboardDto(
            totalValue,
            items.Count,
            lowStock.Length,
            movementsThisMonth,
            activeStores,
            byCategory,
            months,
            lowStock.Take(6).Select(i => new LowStockItemDto(
                i.Id,
                i.Code,
                i.Name,
                i.Unit.ToString(),
                OnHand(i),
                i.ReorderLevel)).ToArray(),
            recentMovements.Select(m => new RecentMovementDto(
                m.Id,
                m.Number,
                recentItems.TryGetValue(m.ItemId, out var name) ? name : "—",
                stores.TryGetValue(m.StoreId, out var store) ? store : "—",
                m.Type.ToString(),
                MovementDirection.Label(m.Type, m.Quantity),
                m.Quantity,
                m.Date)).ToArray());
    }
}
