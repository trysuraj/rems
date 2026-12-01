using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Sales.Domain;
using Rems.Modules.Sales.Features.Shared;
using Rems.Modules.Sales.Features.Contracts;
using Rems.Modules.Sales.Features.Dashboard;
using Rems.Modules.Sales.Features.Discounts;
using Rems.Modules.Sales.Features.Lookups;
using Rems.Modules.Sales.Features.PaymentPlans;
using Rems.Modules.Sales.Features.Quotes;
using Rems.Modules.Sales.Features.Targets;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales;

public static class SalesModule
{
    public const string Name = "sales";

    /// <summary>Registers module services that are not discovered as handlers.</summary>
    public static IServiceCollection AddSalesModule(this IServiceCollection services)
    {
        services.AddScoped<SalesDirectory>();
        return services;
    }

    public static IEndpointRouteBuilder MapSalesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/sales").WithTags("Sales");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SalesDashboardQuery(), ct)))
            .WithName("GetSalesDashboard");

        // ----- quotes ----------------------------------------------------------
        group.MapGet("/quotes", async (string? status, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                QuoteStatus? quoteStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QuoteStatus>(status, true, out var parsed))
                    quoteStatus = parsed;

                return Results.Ok(await sender.Send(
                    new ListQuotesQuery(quoteStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListQuotes");

        group.MapGet("/quotes/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetQuoteQuery(id), ct)))
            .WithName("GetQuote");

        group.MapPost("/quotes", async (CreateQuoteCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/sales/quotes/{created.Id}", created);
            })
            .WithName("CreateQuote");

        group.MapPut("/quotes/{id:guid}", async (Guid id, UpdateQuoteCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateQuote");

        group.MapPost("/quotes/{id:guid}/send", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SendQuoteCommand(id), ct)))
            .WithName("SendQuote");

        group.MapPost("/quotes/{id:guid}/accept", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new AcceptQuoteCommand(id), ct)))
            .WithName("AcceptQuote");

        group.MapPost("/quotes/{id:guid}/reject", async (Guid id, ReasonBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectQuoteCommand(id, body.Reason), ct)))
            .WithName("RejectQuote");

        group.MapPost("/quotes/{id:guid}/convert", async (Guid id, ConvertQuoteBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ConvertQuoteCommand(id, body.DepositAmount, body.Type), ct)))
            .WithName("ConvertQuote");

        // ----- contracts -------------------------------------------------------
        group.MapGet("/contracts", async (string? status, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                ContractStatus? contractStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ContractStatus>(status, true, out var parsed))
                    contractStatus = parsed;

                return Results.Ok(await sender.Send(
                    new ListContractsQuery(contractStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListContracts");

        group.MapGet("/contracts/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetContractQuery(id), ct)))
            .WithName("GetContract");

        group.MapPost("/contracts", async (CreateContractCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/sales/contracts/{created.Id}", created);
            })
            .WithName("CreateContract");

        group.MapPut("/contracts/{id:guid}", async (Guid id, UpdateContractCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateContract");

        group.MapPost("/contracts/{id:guid}/submit", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SubmitContractCommand(id), ct)))
            .WithName("SubmitContract");

        group.MapPost("/contracts/{id:guid}/activate", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ActivateContractCommand(id), ct)))
            .WithName("ActivateContract");

        group.MapPost("/contracts/{id:guid}/suspend", async (Guid id, ReasonBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SuspendContractCommand(id, body.Reason), ct)))
            .WithName("SuspendContract");

        group.MapPost("/contracts/{id:guid}/resume", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ResumeContractCommand(id), ct)))
            .WithName("ResumeContract");

        group.MapPost("/contracts/{id:guid}/cancel", async (Guid id, ReasonBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelContractCommand(id, body.Reason), ct)))
            .WithName("CancelContract");

        group.MapPost("/contracts/{id:guid}/complete", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteContractCommand(id), ct)))
            .WithName("CompleteContract");

        // ----- payment plans ---------------------------------------------------
        group.MapGet("/contracts/{id:guid}/payment-plan", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetPaymentPlanQuery(id), ct)))
            .WithName("GetContractPaymentPlan");

        group.MapPost("/contracts/{id:guid}/payment-plan/preview", async (Guid id, PaymentPlanBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new PreviewPaymentPlanQuery(
                    id, body.DepositAmount, body.InstalmentCount, body.Frequency, body.StartDate,
                    body.EscalationPercent, body.GracePeriodDays), ct)))
            .WithName("PreviewContractPaymentPlan");

        group.MapPost("/contracts/{id:guid}/payment-plan", async (Guid id, PaymentPlanBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CreatePaymentPlanCommand(
                    id, body.DepositAmount, body.InstalmentCount, body.Frequency, body.StartDate,
                    body.EscalationPercent, body.GracePeriodDays), ct)))
            .WithName("CreateContractPaymentPlan");

        group.MapPost("/contracts/{id:guid}/payments", async (Guid id, RecordPaymentBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RecordPaymentCommand(
                    id, body.InstalmentId, body.Amount, body.Reference, body.Method), ct)))
            .WithName("RecordContractPayment");

        group.MapPost("/contracts/{id:guid}/deposit", async (Guid id, DepositBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RecordDepositCommand(id, body.Amount), ct)))
            .WithName("RecordContractDeposit");

        // ----- targets ---------------------------------------------------------
        group.MapGet("/targets", async (int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListSalesTargetsQuery(new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListSalesTargets");

        group.MapPost("/targets", async (CreateSalesTargetCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/sales/targets/{created.Id}", created);
            })
            .WithName("CreateSalesTarget");

        group.MapPut("/targets/{id:guid}", async (Guid id, UpdateSalesTargetCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateSalesTarget");

        group.MapDelete("/targets/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteSalesTargetCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteSalesTarget");

        // ----- lookups ---------------------------------------------------------
        group.MapGet("/lookups/customers", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SearchSalesCustomersQuery(search, limit ?? 25), ct)))
            .WithName("SearchSalesCustomers");

        group.MapGet("/lookups/developments", async (int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListSalesDevelopmentsQuery(limit ?? 100), ct)))
            .WithName("ListSalesDevelopments");

        group.MapGet("/lookups/plots", async (Guid? developmentId, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListSalesPlotsQuery(developmentId, limit ?? 200), ct)))
            .WithName("ListSalesPlots");

        group.MapGet("/lookups/users", async (int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListSalesUsersQuery(limit ?? 100), ct)))
            .WithName("ListSalesUsers");

        // ----- discounts -------------------------------------------------------
        group.MapGet("/discounts", async (string? status, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                DiscountRequestStatus? discountStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DiscountRequestStatus>(status, true, out var parsed))
                    discountStatus = parsed;

                return Results.Ok(await sender.Send(
                    new ListDiscountRequestsQuery(discountStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListDiscountRequests");

        group.MapPost("/discounts", async (CreateDiscountRequestCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/sales/discounts/{created.Id}", created);
            })
            .WithName("CreateDiscountRequest");

        group.MapPost("/discounts/{id:guid}/approve", async (Guid id, DecisionBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveDiscountRequestCommand(id, body.Notes), ct)))
            .WithName("ApproveDiscountRequest");

        group.MapPost("/discounts/{id:guid}/reject", async (Guid id, DecisionBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectDiscountRequestCommand(id, body.Notes), ct)))
            .WithName("RejectDiscountRequest");

        return app;
    }

    public sealed record ReasonBody(string Reason);

    public sealed record ConvertQuoteBody(decimal? DepositAmount, ContractType Type);

    public sealed record PaymentPlanBody(
        decimal DepositAmount,
        int InstalmentCount,
        PaymentPlanFrequency Frequency,
        DateOnly StartDate,
        decimal? EscalationPercent,
        int GracePeriodDays);

    public sealed record RecordPaymentBody(
        Guid InstalmentId,
        decimal Amount,
        string? Reference,
        string? Method);

    public sealed record DepositBody(decimal Amount);

    public sealed record DecisionBody(string? Notes);
}
