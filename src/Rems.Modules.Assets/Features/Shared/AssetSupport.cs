using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Assets.Domain;

namespace Rems.Modules.Assets.Features.Shared;

internal static class AssetNumbers
{
    public static async Task<string> NextAssetAsync(
        IApplicationDbContext db,
        int year,
        CancellationToken cancellationToken)
    {
        var prefix = $"AST-{year}-";
        var last = await db.Set<Asset>()
            .IgnoreQueryFilters()
            .Where(a => a.Number.StartsWith(prefix))
            .OrderByDescending(a => a.Number)
            .Select(a => a.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

/// <summary>
/// Straight-line depreciation. Disposal writes off the remaining book value, so a disposed
/// asset reports zero net book value while still contributing its historic cost.
/// </summary>
public static class AssetMath
{
    public static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static int MonthsElapsed(DateOnly from, DateOnly to)
    {
        var months = ((to.Year - from.Year) * 12) + to.Month - from.Month;
        if (to.Day < from.Day) months--;
        return Math.Max(0, months);
    }

    public static decimal MonthlyDepreciation(Asset asset)
    {
        var lifeMonths = asset.UsefulLifeYears * 12;
        if (lifeMonths <= 0) return 0m;

        var depreciable = asset.PurchaseCost - asset.SalvageValue;
        return Round(depreciable <= 0 ? 0m : depreciable / lifeMonths);
    }

    public static (decimal Accumulated, decimal NetBookValue) DepreciationAt(Asset asset, DateOnly asOf)
    {
        var depreciable = asset.PurchaseCost - asset.SalvageValue;
        if (depreciable <= 0) return (0m, Round(asset.PurchaseCost));

        if (asset.Status == AssetStatus.Disposed)
            return (Round(depreciable), 0m);

        var lifeMonths = asset.UsefulLifeYears * 12;
        var months = Math.Min(MonthsElapsed(asset.PurchaseDate, asOf), lifeMonths);
        var accumulated = Round(depreciable * months / lifeMonths);
        if (accumulated < 0) accumulated = 0m;
        if (accumulated > depreciable) accumulated = depreciable;

        return (accumulated, Round(asset.PurchaseCost - accumulated));
    }
}
