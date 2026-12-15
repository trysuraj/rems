using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Assets.Features.Assets;
using Rems.Modules.Assets.Features.Dashboard;
using Rems.Modules.Assets.Features.Maintenance;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Assets;

public static class AssetsModule
{
    public const string Name = "assets";

    public static IServiceCollection AddAssetsModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapAssetsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/assets").WithTags("Assets");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetAssetDashboardQuery(), ct)))
            .WithName("GetAssetDashboard");

        // ----- assets ----------------------------------------------------------
        group.MapGet("/assets", async (string? search, string? category, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                AssetCategory? assetCategory = null;
                if (!string.IsNullOrWhiteSpace(category)
                    && Enum.TryParse<AssetCategory>(category, true, out var parsedCategory))
                    assetCategory = parsedCategory;

                AssetStatus? assetStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<AssetStatus>(status, true, out var parsedStatus))
                    assetStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListAssetsQuery(
                    search, assetCategory, assetStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListAssets");

        group.MapGet("/assets/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetAssetQuery(id), ct)))
            .WithName("GetAsset");

        group.MapPost("/assets", async (CreateAssetCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/assets/assets/{created.Id}", created);
            })
            .WithName("CreateAsset");

        group.MapPut("/assets/{id:guid}", async (Guid id, UpdateAssetCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateAsset");

        group.MapPost("/assets/{id:guid}/dispose", async (Guid id, DisposeAssetBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new DisposeAssetCommand(id, body.Proceeds, body.Reason), ct)))
            .WithName("DisposeAsset");

        // ----- maintenance -----------------------------------------------------
        group.MapGet("/maintenance", async (string? search, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                MaintenanceStatus? maintenanceStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<MaintenanceStatus>(status, true, out var parsedStatus))
                    maintenanceStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListMaintenanceQuery(
                    search, maintenanceStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListMaintenance");

        group.MapPost("/assets/{id:guid}/maintenance", async (Guid id, ScheduleMaintenanceCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.AssetId) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("ScheduleMaintenance");

        group.MapPut("/assets/{id:guid}/maintenance/{recordId:guid}",
            async (Guid id, Guid recordId, UpdateMaintenanceCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.AssetId || recordId != command.RecordId)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateMaintenance");

        group.MapPost("/assets/{id:guid}/maintenance/{recordId:guid}/start",
            async (Guid id, Guid recordId, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new StartMaintenanceCommand(id, recordId), ct)))
            .WithName("StartMaintenance");

        group.MapPost("/assets/{id:guid}/maintenance/{recordId:guid}/complete",
            async (Guid id, Guid recordId, CompleteMaintenanceBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteMaintenanceCommand(
                    id, recordId, body.CompletedOn, body.Cost, body.Vendor, body.Notes), ct)))
            .WithName("CompleteMaintenance");

        group.MapPost("/assets/{id:guid}/maintenance/{recordId:guid}/cancel",
            async (Guid id, Guid recordId, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelMaintenanceCommand(id, recordId), ct)))
            .WithName("CancelMaintenance");

        return app;
    }
}

public sealed record DisposeAssetBody(decimal? Proceeds, string Reason);

public sealed record CompleteMaintenanceBody(
    DateOnly CompletedOn,
    decimal Cost,
    string? Vendor,
    string? Notes);
