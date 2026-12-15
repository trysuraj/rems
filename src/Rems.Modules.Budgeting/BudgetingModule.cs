using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Budgeting.Domain;
using Rems.Modules.Budgeting.Features.Budgets;
using Rems.Modules.Budgeting.Features.Reports;
using Rems.Modules.Budgeting.Features.Shared;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Budgeting;

public static class BudgetingModule
{
    public const string Name = "budgeting";

    public static IServiceCollection AddBudgetingModule(this IServiceCollection services)
    {
        services.AddScoped<BudgetDirectory>();
        return services;
    }

    public static IEndpointRouteBuilder MapBudgetingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/budgeting").WithTags("Budgeting");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (int? fiscalYear, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetBudgetDashboardQuery(fiscalYear), ct)))
            .WithName("GetBudgetDashboard");

        // ----- lookups ---------------------------------------------------------
        group.MapGet("/accounts/options", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new BudgetAccountOptionsQuery(search, limit ?? 200), ct)))
            .WithName("ListBudgetAccountOptions");

        // ----- budgets ---------------------------------------------------------
        group.MapGet("/budgets", async (string? search, int? fiscalYear, string? status, string? scope,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                BudgetStatus? budgetStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<BudgetStatus>(status, true, out var parsedStatus))
                    budgetStatus = parsedStatus;

                BudgetScope? budgetScope = null;
                if (!string.IsNullOrWhiteSpace(scope)
                    && Enum.TryParse<BudgetScope>(scope, true, out var parsedScope))
                    budgetScope = parsedScope;

                return Results.Ok(await sender.Send(new ListBudgetsQuery(
                    search, fiscalYear, budgetStatus, budgetScope,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListBudgets");

        group.MapGet("/budgets/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetBudgetQuery(id), ct)))
            .WithName("GetBudget");

        group.MapPost("/budgets", async (CreateBudgetCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/budgeting/budgets/{created.Id}", created);
            })
            .WithName("CreateBudget");

        group.MapPut("/budgets/{id:guid}", async (Guid id, UpdateBudgetCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateBudget");

        group.MapPost("/budgets/{id:guid}/lines", async (Guid id, AddBudgetLineCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.BudgetId) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("AddBudgetLine");

        group.MapPut("/budgets/{id:guid}/lines/{lineId:guid}", async (Guid id, Guid lineId,
                UpdateBudgetLineCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.BudgetId || lineId != command.LineId)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateBudgetLine");

        group.MapDelete("/budgets/{id:guid}/lines/{lineId:guid}", async (Guid id, Guid lineId,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RemoveBudgetLineCommand(id, lineId), ct)))
            .WithName("RemoveBudgetLine");

        group.MapPost("/budgets/{id:guid}/approve", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveBudgetCommand(id), ct)))
            .WithName("ApproveBudget");

        group.MapPost("/budgets/{id:guid}/activate", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ActivateBudgetCommand(id), ct)))
            .WithName("ActivateBudget");

        group.MapPost("/budgets/{id:guid}/close", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CloseBudgetCommand(id), ct)))
            .WithName("CloseBudget");

        group.MapPost("/budgets/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelBudgetCommand(id), ct)))
            .WithName("CancelBudget");

        return app;
    }
}
