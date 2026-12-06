using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Procurement.Features.Orders;
using Rems.Modules.Procurement.Features.Receipts;
using Rems.Modules.Procurement.Features.Reports;
using Rems.Modules.Procurement.Features.Vendors;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Procurement;

public static class ProcurementModule
{
    public const string Name = "procurement";

    public static IServiceCollection AddProcurementModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapProcurementEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/procurement").WithTags("Procurement");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetProcurementDashboardQuery(), ct)))
            .WithName("GetProcurementDashboard");

        // ----- vendors ---------------------------------------------------------
        group.MapGet("/vendors", async (string? search, string? status, string? category,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                VendorStatus? vendorStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<VendorStatus>(status, true, out var parsedStatus))
                    vendorStatus = parsedStatus;

                VendorCategory? vendorCategory = null;
                if (!string.IsNullOrWhiteSpace(category) && Enum.TryParse<VendorCategory>(category, true, out var parsedCategory))
                    vendorCategory = parsedCategory;

                return Results.Ok(await sender.Send(new ListVendorsQuery(
                    search, vendorStatus, vendorCategory,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListVendors");

        group.MapGet("/vendors/options", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new VendorOptionsQuery(search, limit ?? 100), ct)))
            .WithName("ListVendorOptions");

        group.MapGet("/vendors/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetVendorQuery(id), ct)))
            .WithName("GetVendor");

        group.MapPost("/vendors", async (CreateVendorCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/procurement/vendors/{created.Id}", created);
            })
            .WithName("CreateVendor");

        group.MapPut("/vendors/{id:guid}", async (Guid id, UpdateVendorCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateVendor");

        // ----- purchase orders -------------------------------------------------
        group.MapGet("/purchase-orders", async (string? status, Guid? vendorId, string? search,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListPurchaseOrdersQuery(
                    status, vendorId, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListPurchaseOrders");

        group.MapGet("/purchase-orders/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetPurchaseOrderQuery(id), ct)))
            .WithName("GetPurchaseOrder");

        group.MapPost("/purchase-orders", async (CreatePurchaseOrderCommand command,
                ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/procurement/purchase-orders/{created.Id}", created);
            })
            .WithName("CreatePurchaseOrder");

        group.MapPost("/purchase-orders/{id:guid}/issue", async (Guid id,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new IssuePurchaseOrderCommand(id), ct)))
            .WithName("IssuePurchaseOrder");

        group.MapPost("/purchase-orders/{id:guid}/cancel", async (Guid id, CancelBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelPurchaseOrderCommand(id, body.Reason), ct)))
            .WithName("CancelPurchaseOrder");

        // ----- goods receipts --------------------------------------------------
        group.MapGet("/receipts", async (string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListGoodsReceiptsQuery(search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListGoodsReceipts");

        group.MapGet("/receipts/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetGoodsReceiptQuery(id), ct)))
            .WithName("GetGoodsReceipt");

        group.MapPost("/purchase-orders/{id:guid}/receipts", async (Guid id,
                CreateGoodsReceiptCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.PurchaseOrderId)
                    return Results.BadRequest(new { error = "Route id does not match body order id." });

                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/procurement/receipts/{created.Id}", created);
            })
            .WithName("CreateGoodsReceipt");

        return app;
    }

    public sealed record CancelBody(string Reason);
}
