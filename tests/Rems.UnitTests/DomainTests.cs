using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class PlotLifecycleTests
{
    private static Plot NewPlot() =>
        Plot.Create(Guid.NewGuid(), "A-01", PlotType.Residential, 450m, 120_000m, "usd");

    [Fact]
    public void Create_normalises_plot_number_and_currency()
    {
        var plot = NewPlot();

        Assert.Equal("A-01", plot.PlotNumber);
        Assert.Equal("USD", plot.Currency);
        Assert.Equal(PlotStatus.Available, plot.Status);
        Assert.NotEqual(Guid.Empty, plot.Id);
    }

    [Theory]
    [InlineData("", 100, 10)]
    [InlineData("A-01", 0, 10)]
    [InlineData("A-01", 100, -1)]
    public void Create_rejects_invalid_input(string number, decimal area, decimal price)
    {
        Assert.Throws<DomainException>(() =>
            Plot.Create(Guid.NewGuid(), number, PlotType.Residential, area, price, "USD"));
    }

    [Fact]
    public void Reserve_then_sell_records_status_history()
    {
        var plot = NewPlot();
        var user = Guid.NewGuid();

        plot.Reserve("Deposit received", user);
        plot.MarkSold("Contract signed", user);

        Assert.Equal(PlotStatus.Sold, plot.Status);
        Assert.Collection(plot.StatusHistory,
            first =>
            {
                Assert.Equal(PlotStatus.Available, first.FromStatus);
                Assert.Equal(PlotStatus.Reserved, first.ToStatus);
            },
            second =>
            {
                Assert.Equal(PlotStatus.Reserved, second.FromStatus);
                Assert.Equal(PlotStatus.Sold, second.ToStatus);
            });
    }

    [Fact]
    public void Cannot_sell_an_available_plot()
    {
        var plot = NewPlot();

        var error = Assert.Throws<DomainException>(() => plot.MarkSold("Too soon", null));
        Assert.Equal("plot.not_sellable", error.Code);
    }

    [Fact]
    public void Cannot_reserve_a_sold_plot()
    {
        var plot = NewPlot();
        plot.Reserve("Deposit", null);
        plot.MarkSold("Contract", null);

        var error = Assert.Throws<DomainException>(() => plot.Reserve("Again", null));
        Assert.Equal("plot.not_reservable", error.Code);
    }

    [Fact]
    public void Release_returns_plot_to_available()
    {
        var plot = NewPlot();
        plot.Reserve("Hold", null);

        plot.Release("Hold lapsed", null);

        Assert.Equal(PlotStatus.Available, plot.Status);
        Assert.Equal(2, plot.StatusHistory.Count);
    }
}

public class ReservationTests
{
    private static Plot NewPlot() =>
        Plot.Create(Guid.NewGuid(), "B-07", PlotType.Commercial, 900m, 400_000m, "EUR");

    private static Reservation NewReservation(DateTimeOffset now) =>
        Reservation.Create(NewPlot(), "Ada Lovelace", "ADA@Example.com ", " 555-0100 ", 5_000m, now, 48, "intro");

    [Fact]
    public void Create_sets_hold_window_and_normalises_customer()
    {
        var now = new DateTimeOffset(2026, 1, 10, 9, 0, 0, TimeSpan.Zero);
        var reservation = NewReservation(now);

        Assert.Equal(now, reservation.ReservedAt);
        Assert.Equal(now.AddHours(48), reservation.ExpiresAt);
        Assert.Equal("ada@example.com", reservation.CustomerEmail);
        Assert.Equal("555-0100", reservation.CustomerPhone);
        Assert.Equal("EUR", reservation.Currency);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.StartsWith("RES-20260110-", reservation.Reference);
        Assert.True(reservation.IsActive(now.AddHours(1)));
    }

    [Fact]
    public void Create_rejects_a_zero_hour_hold()
    {
        var now = DateTimeOffset.UtcNow;

        var error = Assert.Throws<DomainException>(() =>
            Reservation.Create(NewPlot(), "Ada", "a@b.c", "1", 0m, now, 0, null));

        Assert.Equal("reservation.hold.invalid", error.Code);
    }

    [Fact]
    public void Extend_only_moves_expiry_forward()
    {
        var now = DateTimeOffset.UtcNow;
        var reservation = NewReservation(now);
        var newExpiry = reservation.ExpiresAt.AddDays(7);

        reservation.Extend(newExpiry, "Customer requested more time", Guid.NewGuid(), now);

        Assert.Equal(newExpiry, reservation.ExpiresAt);
        var extension = Assert.Single(reservation.Extensions);
        Assert.Equal("Customer requested more time", extension.Reason);

        Assert.Throws<DomainException>(() =>
            reservation.Extend(newExpiry.AddDays(-1), "Backwards", null, now));
    }

    [Fact]
    public void Cancel_records_reason_and_blocks_extension()
    {
        var now = DateTimeOffset.UtcNow;
        var reservation = NewReservation(now);

        reservation.Cancel("Customer withdrew", null, now);

        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.Contains("Customer withdrew", reservation.Notes);
        Assert.False(reservation.IsActive(now));
        Assert.Throws<DomainException>(() =>
            reservation.Extend(reservation.ExpiresAt.AddDays(1), "Late", null, now));
    }

    [Fact]
    public void Expired_reservation_is_not_active()
    {
        var now = DateTimeOffset.UtcNow;
        var reservation = NewReservation(now);

        Assert.False(reservation.IsActive(now.AddHours(49)));
    }
}

public class DevelopmentTests
{
    [Fact]
    public void Create_normalises_code_and_defaults_to_selling()
    {
        var development = Development.Create(" pg-01 ", "Palm Grove", "Nairobi", "Westlands", null);

        Assert.Equal("PG-01", development.Code);
        Assert.Equal("Palm Grove", development.Name);
        Assert.Equal(DevelopmentStatus.Selling, development.Status);
    }

    [Theory]
    [InlineData("", "Name")]
    [InlineData("CODE", " ")]
    public void Create_requires_code_and_name(string code, string name)
    {
        Assert.Throws<DomainException>(() =>
            Development.Create(code, name, "Nairobi", null, null));
    }
}
