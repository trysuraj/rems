using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Properties.Features.Inventory;

/// <summary>
/// Owns inventory transitions requested by sales. The caller saves the shared unit of work,
/// so a contract activation and its plot sale commit atomically.
/// </summary>
internal sealed class SalesInventoryCoordinator(
    IApplicationDbContext db,
    ICurrentUser currentUser) : ISalesInventoryCoordinator
{
    public async Task MarkSoldAsync(Guid plotId, string reason, CancellationToken cancellationToken = default)
    {
        var plot = await db.Set<Plot>().FirstOrDefaultAsync(p => p.Id == plotId, cancellationToken)
            ?? throw new NotFoundException("Plot", plotId);

        if (plot.Status == PlotStatus.Sold)
            throw new ConflictException($"Plot {plot.PlotNumber} is already sold.");
        if (plot.Status is PlotStatus.HandedOver or PlotStatus.Withdrawn)
            throw new ConflictException($"Plot {plot.PlotNumber} cannot be sold while it is {plot.Status}.");

        if (plot.Status is PlotStatus.Available or PlotStatus.Blocked)
        {
            plot.Reserve(reason, currentUser.UserId);
        }

        plot.MarkSold(reason, currentUser.UserId);
    }

    public async Task ReturnToMarketAsync(Guid plotId, string reason, CancellationToken cancellationToken = default)
    {
        var plot = await db.Set<Plot>().FirstOrDefaultAsync(p => p.Id == plotId, cancellationToken)
            ?? throw new NotFoundException("Plot", plotId);

        plot.ReturnToMarket(reason, currentUser.UserId);
    }
}
