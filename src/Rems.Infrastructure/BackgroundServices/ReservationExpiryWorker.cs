using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rems.Infrastructure.Persistence;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure.BackgroundServices;

/// <summary>
/// Releases plots whose reservation hold has lapsed. Runs in-process; the outbox remains
/// the durable path for anything that must reach another system.
/// </summary>
public sealed class ReservationExpiryWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<ReservationExpiryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpireAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Reservation expiry sweep failed");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
        }
    }

    private async Task ExpireAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RemsDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var now = clock.UtcNow;

        var due = await db.Reservations
            .Include(r => r.Plot)
            .Where(r => r.Status == ReservationStatus.Active && r.ExpiresAt <= now)
            .Take(200)
            .ToListAsync(cancellationToken);

        if (due.Count == 0) return;

        foreach (var reservation in due)
        {
            reservation.MarkExpired();
            if (reservation.Plot is { Status: PlotStatus.Reserved } plot)
            {
                plot.Release($"Reservation {reservation.Reference} expired", null);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Expired {Count} reservations", due.Count);
    }
}
