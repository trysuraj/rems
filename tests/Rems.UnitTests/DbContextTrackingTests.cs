using Microsoft.EntityFrameworkCore;
using Rems.Infrastructure.Persistence;
using Rems.Infrastructure.Security;
using Rems.Modules.Messaging.Domain;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;

namespace Rems.UnitTests;

/// <summary>
/// Regression coverage for aggregate children that are discovered through navigation.
/// Every key is a client-generated GUID, so EF can treat a new child as an existing row
/// (Modified) and issue an UPDATE that affects zero rows. The context must promote such
/// children back to Added before saving.
/// </summary>
public class DbContextTrackingTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }

    private sealed class TestUser(Guid userId) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email => "test@rems.local";
        public string? DisplayName => "Test User";
        public bool IsAuthenticated => true;
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "unit-test";
        public string? CorrelationId => "test-correlation";
    }

    private static RemsDbContext NewContext(Guid userId) =>
        new(
            new DbContextOptionsBuilder<RemsDbContext>()
                .UseInMemoryDatabase($"rems-tracking-{Guid.NewGuid()}")
                .Options,
            new FixedClock(DateTimeOffset.UtcNow),
            new TestUser(userId),
            new AesGcmSecretProtector("unit-test-field-encryption-key"));

    [Fact]
    public async Task New_status_history_child_is_inserted_not_updated()
    {
        var userId = Guid.NewGuid();

        await using var db = NewContext(userId);

        var plot = Plot.Create(Guid.NewGuid(), "T-01", PlotType.Residential, 400m, 90_000m, "USD");
        db.Plots.Add(plot);
        await db.SaveChangesAsync();

        plot.Reserve("Reserved in test", userId);
        await db.SaveChangesAsync();

        var stored = await db.Plots.Include(p => p.StatusHistory).SingleAsync(p => p.Id == plot.Id);

        Assert.Equal(PlotStatus.Reserved, stored.Status);
        var history = Assert.Single(stored.StatusHistory);
        Assert.Equal(PlotStatus.Available, history.FromStatus);
        Assert.Equal(PlotStatus.Reserved, history.ToStatus);
        Assert.NotEqual(default, history.CreatedAt);
        Assert.Equal(userId, history.CreatedBy);
    }

    [Fact]
    public async Task New_reservation_extension_child_is_inserted_not_updated()
    {
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var db = NewContext(userId);

        var plot = Plot.Create(Guid.NewGuid(), "T-02", PlotType.Residential, 400m, 90_000m, "USD");
        db.Plots.Add(plot);
        await db.SaveChangesAsync();

        var reservation = Reservation.Create(
            plot,
            "Test Customer",
            "customer@rems.local",
            "555-0100",
            1_000m,
            now,
            24,
            null);
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        reservation.Extend(now.AddHours(48), "Extra time", userId, now.AddHours(1));
        await db.SaveChangesAsync();

        var stored = await db.Reservations.Include(r => r.Extensions).SingleAsync(r => r.Id == reservation.Id);

        var extension = Assert.Single(stored.Extensions);
        Assert.Equal(now.AddHours(48), extension.NewExpiry);
        Assert.NotEqual(default, extension.CreatedAt);
        Assert.Equal(userId, extension.CreatedBy);
    }

    [Fact]
    public async Task New_message_delivery_event_child_is_inserted_not_updated()
    {
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var db = NewContext(userId);

        var message = Message.Create("MSG-2026-9001", MessageChannel.Email, "Test Recipient",
            "recipient@rems.local", "Subject", "Body", null, null, null, now);
        db.Messages.Add(message);
        await db.SaveChangesAsync();

        message.MarkSent(now.AddMinutes(5));
        await db.SaveChangesAsync();

        var stored = await db.Messages.Include(m => m.Events).SingleAsync(m => m.Id == message.Id);

        Assert.Equal(MessageStatus.Sent, stored.Status);
        Assert.Equal(2, stored.Events.Count);
        var sent = stored.Events.Single(e => e.Status == MessageStatus.Sent);
        Assert.NotEqual(default, sent.CreatedAt);
        Assert.Equal(userId, sent.CreatedBy);
    }
}
