using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Investment.Features.Shared;

internal static class InvestmentNumbers
{
    public static async Task<string> NextInvestorAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        const string prefix = "IVR-";
        var last = await db.Set<Investor>()
            .IgnoreQueryFilters()
            .Where(i => i.Number.StartsWith(prefix))
            .OrderByDescending(i => i.Number)
            .Select(i => i.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextInvestmentAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"IVS-{date.Year}-";
        var last = await db.Set<InvestmentVehicle>()
            .IgnoreQueryFilters()
            .Where(v => v.Number.StartsWith(prefix))
            .OrderByDescending(v => v.Number)
            .Select(v => v.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextCommitmentAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"CMT-{date.Year}-";
        var last = await db.Set<Commitment>()
            .IgnoreQueryFilters()
            .Where(c => c.Number.StartsWith(prefix))
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextCallAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"CAL-{date.Year}-";
        var last = await db.Set<CapitalCall>()
            .IgnoreQueryFilters()
            .Where(c => c.Number.StartsWith(prefix))
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextDistributionAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"DST-{date.Year}-";
        var last = await db.Set<Distribution>()
            .IgnoreQueryFilters()
            .Where(d => d.Number.StartsWith(prefix))
            .OrderByDescending(d => d.Number)
            .Select(d => d.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal sealed record Allocation(Guid CommitmentId, decimal Amount);

/// <summary>Splits an amount across commitments in proportion to their committed capital.</summary>
internal static class ProRataAllocator
{
    public static IReadOnlyList<Allocation> Allocate(
        decimal total,
        IReadOnlyList<(Guid CommitmentId, decimal Weight)> weights)
    {
        var active = weights.Where(w => w.Weight > 0).ToArray();
        if (active.Length == 0) return [];

        var sum = active.Sum(w => w.Weight);
        if (sum <= 0) return [];

        var rounded = InvestmentMath.Round(total);
        var allocations = new List<Allocation>(active.Length);
        var allocated = 0m;

        for (var index = 0; index < active.Length; index++)
        {
            var amount = index == active.Length - 1
                ? InvestmentMath.Round(rounded - allocated)
                : InvestmentMath.Round(rounded * active[index].Weight / sum);

            if (amount <= 0) continue;

            allocations.Add(new Allocation(active[index].CommitmentId, amount));
            allocated = InvestmentMath.Round(allocated + amount);
        }

        if (allocations.Count == 0)
            throw new DomainException("allocation.empty", "The amount is too small to allocate.");

        return allocations;
    }
}
