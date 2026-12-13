using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;

namespace Rems.Modules.Inventory.Features.Shared;

internal static class InventoryNumbers
{
    public static async Task<string> NextStoreAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        const string prefix = "STR-";
        var last = await db.Set<Store>()
            .IgnoreQueryFilters()
            .Where(s => s.Number.StartsWith(prefix))
            .OrderByDescending(s => s.Number)
            .Select(s => s.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextItemAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        const string prefix = "ITM-";
        var last = await db.Set<InventoryItem>()
            .IgnoreQueryFilters()
            .Where(i => i.Code.StartsWith(prefix))
            .OrderByDescending(i => i.Code)
            .Select(i => i.Code)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextTransferAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"TRF-{date.Year}-";
        var last = await db.Set<StockTransfer>()
            .IgnoreQueryFilters()
            .Where(t => t.Number.StartsWith(prefix))
            .OrderByDescending(t => t.Number)
            .Select(t => t.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextCountAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"CNT-{date.Year}-";
        var last = await db.Set<StockCount>()
            .IgnoreQueryFilters()
            .Where(c => c.Number.StartsWith(prefix))
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    /// <summary>Reserves a contiguous block of movement numbers for one transaction.</summary>
    public static async Task<string[]> NextMovementBatchAsync(
        IApplicationDbContext db,
        DateOnly date,
        int count,
        CancellationToken cancellationToken)
    {
        if (count <= 0) return [];

        var prefix = $"MOV-{date.Year}-";
        var last = await db.Set<StockMovement>()
            .IgnoreQueryFilters()
            .Where(m => m.Number.StartsWith(prefix))
            .OrderByDescending(m => m.Number)
            .Select(m => m.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;

        return Enumerable.Range(next, count).Select(n => $"{prefix}{n:0000}").ToArray();
    }
}

internal static class StockBalances
{
    /// <summary>Total on-hand quantity per item across all stores.</summary>
    public static async Task<Dictionary<Guid, decimal>> ForItemsAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0) return [];

        return await db.Set<StockMovement>().AsNoTracking()
            .Where(m => itemIds.Contains(m.ItemId))
            .GroupBy(m => m.ItemId)
            .Select(g => new { ItemId = g.Key, OnHand = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.ItemId, x => InventoryItem.Round(x.OnHand), cancellationToken);
    }

    /// <summary>On-hand quantity for one item across all stores.</summary>
    public static async Task<decimal> ForItemAsync(
        IApplicationDbContext db,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var total = await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.ItemId == itemId)
            .SumAsync(m => (decimal?)m.Quantity, cancellationToken);

        return InventoryItem.Round(total ?? 0m);
    }

    /// <summary>On-hand quantity for one item in one store.</summary>
    public static async Task<decimal> ForItemInStoreAsync(
        IApplicationDbContext db,
        Guid itemId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        var total = await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.ItemId == itemId && m.StoreId == storeId)
            .SumAsync(m => (decimal?)m.Quantity, cancellationToken);

        return InventoryItem.Round(total ?? 0m);
    }

    /// <summary>On-hand quantity per item in one store.</summary>
    public static async Task<Dictionary<Guid, decimal>> ForStoreAsync(
        IApplicationDbContext db,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        return await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.StoreId == storeId)
            .GroupBy(m => m.ItemId)
            .Select(g => new { ItemId = g.Key, OnHand = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.ItemId, x => InventoryItem.Round(x.OnHand), cancellationToken);
    }
}

internal static class MovementDirection
{
    public static string Label(MovementType type, decimal quantity) => type switch
    {
        MovementType.Receipt => "In",
        MovementType.TransferIn => "In",
        MovementType.Issue => "Out",
        MovementType.TransferOut => "Out",
        _ => quantity >= 0 ? "In" : "Out"
    };
}
