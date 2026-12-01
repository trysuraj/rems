using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Customers.Features.Customer360;
using Rems.Modules.Customers.Features.Customers;
using Rems.Modules.Customers.Features.Interactions;
using Rems.Modules.Customers.Features.Kyc;
using Rems.Modules.Customers.Features.Provisioning;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Customers;

public static class CustomersModule
{
    public const string Name = "customers";

    /// <summary>Registers cross-module services this module owns.</summary>
    public static IServiceCollection AddCustomersModule(this IServiceCollection services)
    {
        services.AddScoped<ICustomerProvisioner, CustomerProvisioner>();
        return services;
    }

    public static IEndpointRouteBuilder MapCustomersEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/customers").WithTags("Customers");

        group.MapGet("/", async (string? status, string? kycStatus, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                CustomerStatus? customerStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CustomerStatus>(status, true, out var parsedStatus))
                    customerStatus = parsedStatus;

                KycStatus? kyc = null;
                if (!string.IsNullOrWhiteSpace(kycStatus) && Enum.TryParse<KycStatus>(kycStatus, true, out var parsedKyc))
                    kyc = parsedKyc;

                return Results.Ok(await sender.Send(
                    new ListCustomersQuery(customerStatus, kyc, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListCustomers");

        group.MapGet("/summary", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CustomerSummaryQuery(), ct)))
            .WithName("GetCustomerSummary");

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCustomerQuery(id), ct)))
            .WithName("GetCustomer");

        group.MapGet("/{id:guid}/360", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCustomer360Query(id), ct)))
            .WithName("GetCustomer360");

        group.MapPost("/", async (CreateCustomerCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/customers/{created.Id}", created);
            })
            .WithName("CreateCustomer");

        group.MapPut("/{id:guid}", async (Guid id, UpdateCustomerCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateCustomer");

        group.MapPost("/{id:guid}/status", async (Guid id, ChangeCustomerStatusBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ChangeCustomerStatusCommand(id, body.Status, body.Reason), ct)))
            .WithName("ChangeCustomerStatus");

        group.MapGet("/{id:guid}/kyc", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var customer = await sender.Send(new GetCustomer360Query(id), ct);
                return Results.Ok(customer.KycDocuments);
            })
            .WithName("ListCustomerKyc");

        group.MapPost("/{id:guid}/kyc", async (Guid id, AddKycDocumentBody body, ISender sender, CancellationToken ct) =>
            {
                var command = new AddKycDocumentCommand(
                    id, body.DocumentType, body.Reference, body.FileName, body.IssuedAt, body.ExpiresAt, body.Notes);
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/customers/{id}/kyc/{created.Id}", created);
            })
            .WithName("AddCustomerKycDocument");

        group.MapPost("/{id:guid}/kyc/{documentId:guid}/verify", async (Guid id, Guid documentId, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new VerifyKycDocumentCommand(id, documentId), ct)))
            .WithName("VerifyCustomerKycDocument");

        group.MapPost("/{id:guid}/kyc/{documentId:guid}/reject", async (Guid id, Guid documentId, RejectKycBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectKycDocumentCommand(id, documentId, body.Reason), ct)))
            .WithName("RejectCustomerKycDocument");

        group.MapGet("/{id:guid}/interactions", async (Guid id, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListInteractionsQuery(id, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListCustomerInteractions");

        group.MapPost("/{id:guid}/interactions", async (Guid id, LogInteractionBody body, ISender sender, CancellationToken ct) =>
            {
                var command = new LogInteractionCommand(
                    id, body.Channel, body.Direction, body.Subject, body.Notes, body.Outcome,
                    body.DurationMinutes, body.OccurredAt ?? DateTimeOffset.UtcNow, body.FollowUpAt);
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/customers/{id}/interactions/{created.Id}", created);
            })
            .WithName("LogCustomerInteraction");

        return app;
    }

    public sealed record ChangeCustomerStatusBody(CustomerStatus Status, string? Reason);

    public sealed record AddKycDocumentBody(
        KycDocumentType DocumentType,
        string? Reference,
        string? FileName,
        DateOnly? IssuedAt,
        DateOnly? ExpiresAt,
        string? Notes);

    public sealed record RejectKycBody(string Reason);

    public sealed record LogInteractionBody(
        InteractionChannel Channel,
        InteractionDirection Direction,
        string Subject,
        string? Notes,
        string? Outcome,
        int? DurationMinutes,
        DateTimeOffset? OccurredAt,
        DateTimeOffset? FollowUpAt);
}
