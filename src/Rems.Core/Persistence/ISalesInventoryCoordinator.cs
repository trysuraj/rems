namespace Rems.Core.Persistence;

/// <summary>
/// Cross-module contract the sales module uses to change inventory state. The properties
/// module owns the implementation so sales never references its assembly or its aggregates.
/// Implementations mutate the tracked plot only; the caller saves the unit of work so the
/// contract and the plot transition commit together.
/// </summary>
public interface ISalesInventoryCoordinator
{
    /// <summary>Marks the plot sold (reserving it first when it is still available).</summary>
    Task MarkSoldAsync(Guid plotId, string reason, CancellationToken cancellationToken = default);

    /// <summary>Returns a plot to the market after a cancellation or failed contract.</summary>
    Task ReturnToMarketAsync(Guid plotId, string reason, CancellationToken cancellationToken = default);
}
