using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Core.Persistence;
using Rems.Modules.Properties.Features.Developments;
using Rems.Modules.Properties.Features.Inventory;
using Rems.Modules.Properties.Features.Plots;
using Rems.Modules.Properties.Features.Reservations;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Properties;

public static class PropertiesModule
{
    public const string Name = "properties";

    /// <summary>Registers cross-module services this module owns.</summary>
    public static IServiceCollection AddPropertiesModule(this IServiceCollection services)
    {
        services.AddScoped<ISalesInventoryCoordinator, SalesInventoryCoordinator>();
        return services;
    }

    public static IEndpointRouteBuilder MapPropertiesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/properties").WithTags("Properties");

        group.MapGet("/developments", async (string? search, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListDevelopmentsQuery(search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListDevelopments");

        group.MapGet("/developments/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetDevelopmentQuery(id), ct)))
            .WithName("GetDevelopment");

        group.MapPost("/developments", async (CreateDevelopmentCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/properties/developments/{created.Id}", created);
            })
            .WithName("CreateDevelopment");

        group.MapGet("/plots", async (Guid? developmentId, string? status, string? search, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                Rems.Modules.Properties.Domain.PlotStatus? plotStatus = null;
                if (!string.IsNullOrWhiteSpace(status) &&
                    Enum.TryParse<Rems.Modules.Properties.Domain.PlotStatus>(status, true, out var parsed))
                {
                    plotStatus = parsed;
                }

                return Results.Ok(await sender.Send(
                    new ListPlotsQuery(developmentId, plotStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListPlots");

        group.MapGet("/plots/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetPlotQuery(id), ct)))
            .WithName("GetPlot");

        group.MapPost("/plots", async (CreatePlotCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/properties/plots/{created.Id}", created);
            })
            .WithName("CreatePlot");

        group.MapPut("/plots/{id:guid}/price", async (Guid id, UpdatePlotPriceCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match payload id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdatePlotPrice");

        group.MapGet("/reservations", async (string? status, string? search, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                Rems.Modules.Properties.Domain.ReservationStatus? reservationStatus = null;
                if (!string.IsNullOrWhiteSpace(status) &&
                    Enum.TryParse<Rems.Modules.Properties.Domain.ReservationStatus>(status, true, out var parsed))
                {
                    reservationStatus = parsed;
                }

                return Results.Ok(await sender.Send(
                    new ListReservationsQuery(reservationStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListReservations");

        group.MapPost("/reservations", async (ReservePlotCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/properties/reservations/{created.Id}", created);
            })
            .WithName("ReservePlot");

        group.MapPost("/reservations/{id:guid}/cancel", async (Guid id, CancelReservationBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelReservationCommand(id, body.Reason), ct)))
            .WithName("CancelReservation");

        group.MapPost("/reservations/{id:guid}/extend", async (Guid id, ExtendReservationBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ExtendReservationCommand(id, body.NewExpiry, body.Reason), ct)))
            .WithName("ExtendReservation");

        return app;
    }

    public sealed record CancelReservationBody(string Reason);
    public sealed record ExtendReservationBody(DateTimeOffset NewExpiry, string Reason);
}
