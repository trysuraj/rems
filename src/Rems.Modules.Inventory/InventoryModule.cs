using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Counts;
using Rems.Modules.Inventory.Features.Items;
using Rems.Modules.Inventory.Features.Movements;
using Rems.Modules.Inventory.Features.Reports;
using Rems.Modules.Inventory.Features.Stores;
using Rems.Modules.Inventory.Features.Transfers;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory;

public static class InventoryModule
{
    public const string Name = "inventory";

    public static IServiceCollection AddInventoryModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inventory").WithTags("Inventory");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetInventoryDashboardQuery(), ct)))
            .WithName("GetInventoryDashboard");

        // ----- stores ----------------------------------------------------------
        group.MapGet("/stores", async (string? search, string? status, string? kind,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                StoreStatus? storeStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<StoreStatus>(status, true, out var parsedStatus))
                    storeStatus = parsedStatus;

                StoreKind? storeKind = null;
                if (!string.IsNullOrWhiteSpace(kind) && Enum.TryParse<StoreKind>(kind, true, out var parsedKind))
                    storeKind = parsedKind;

                return Results.Ok(await sender.Send(new ListStoresQuery(
                    search, storeStatus, storeKind,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListStores");

        group.MapGet("/stores/options", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new StoreOptionsQuery(search, limit ?? 100), ct)))
            .WithName("ListStoreOptions");

        group.MapGet("/stores/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetStoreQuery(id), ct)))
            .WithName("GetStore");

        group.MapPost("/stores", async (CreateStoreCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/inventory/stores/{created.Id}", created);
            })
            .WithName("CreateStore");

        group.MapPut("/stores/{id:guid}", async (Guid id, UpdateStoreCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateStore");

        // ----- items -----------------------------------------------------------
        group.MapGet("/items", async (string? search, string? category, string? status,
                bool? lowStock, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                ItemCategory? itemCategory = null;
                if (!string.IsNullOrWhiteSpace(category) && Enum.TryParse<ItemCategory>(category, true, out var parsedCategory))
                    itemCategory = parsedCategory;

                ItemStatus? itemStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ItemStatus>(status, true, out var parsedStatus))
                    itemStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListItemsQuery(
                    search, itemCategory, itemStatus, lowStock ?? false,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListInventoryItems");

        group.MapGet("/items/options", async (string? search, Guid? storeId, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ItemOptionsQuery(search, storeId, limit ?? 200), ct)))
            .WithName("ListInventoryItemOptions");

        group.MapGet("/items/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetItemQuery(id), ct)))
            .WithName("GetInventoryItem");

        group.MapPost("/items", async (CreateItemCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/inventory/items/{created.Id}", created);
            })
            .WithName("CreateInventoryItem");

        group.MapPut("/items/{id:guid}", async (Guid id, UpdateItemCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateInventoryItem");

        // ----- movements -------------------------------------------------------
        group.MapGet("/movements", async (string? search, string? type, Guid? storeId, Guid? itemId,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                MovementType? movementType = null;
                if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<MovementType>(type, true, out var parsedType))
                    movementType = parsedType;

                return Results.Ok(await sender.Send(new ListMovementsQuery(
                    search, movementType, storeId, itemId,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListStockMovements");

        group.MapPost("/movements", async (CreateMovementCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/inventory/movements/{created.Id}", created);
            })
            .WithName("CreateStockMovement");

        // ----- transfers -------------------------------------------------------
        group.MapGet("/transfers", async (string? search, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                TransferStatus? transferStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TransferStatus>(status, true, out var parsedStatus))
                    transferStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListTransfersQuery(
                    search, transferStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListStockTransfers");

        group.MapGet("/transfers/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetTransferQuery(id), ct)))
            .WithName("GetStockTransfer");

        group.MapPost("/transfers", async (CreateTransferCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/inventory/transfers/{created.Id}", created);
            })
            .WithName("CreateStockTransfer");

        group.MapPost("/transfers/{id:guid}/complete", async (Guid id,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteTransferCommand(id), ct)))
            .WithName("CompleteStockTransfer");

        group.MapPost("/transfers/{id:guid}/cancel", async (Guid id,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelTransferCommand(id), ct)))
            .WithName("CancelStockTransfer");

        // ----- stock counts ----------------------------------------------------
        group.MapGet("/counts", async (string? search, string? status, Guid? storeId,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                CountStatus? countStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CountStatus>(status, true, out var parsedStatus))
                    countStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListCountsQuery(
                    search, countStatus, storeId, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListStockCounts");

        group.MapGet("/counts/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCountQuery(id), ct)))
            .WithName("GetStockCount");

        group.MapPost("/counts", async (CreateCountCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/inventory/counts/{created.Id}", created);
            })
            .WithName("CreateStockCount");

        group.MapPost("/counts/{id:guid}/complete", async (Guid id,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteCountCommand(id), ct)))
            .WithName("CompleteStockCount");

        group.MapPost("/counts/{id:guid}/cancel", async (Guid id,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelCountCommand(id), ct)))
            .WithName("CancelStockCount");

        return app;
    }
}
