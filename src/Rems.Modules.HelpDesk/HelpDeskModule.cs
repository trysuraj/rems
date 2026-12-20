using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.HelpDesk.Domain;
using Rems.Modules.HelpDesk.Features.Csat;
using Rems.Modules.HelpDesk.Features.Dashboard;
using Rems.Modules.HelpDesk.Features.Knowledge;
using Rems.Modules.HelpDesk.Features.Tickets;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.HelpDesk;

public static class HelpDeskModule
{
    public const string Name = "helpdesk";

    public static IServiceCollection AddHelpDeskModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapHelpDeskEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/helpdesk")
            .WithTags("HelpDesk")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetHelpDeskDashboardQuery(), ct)))
            .WithName("GetHelpDeskDashboard");

        // ----- tickets ---------------------------------------------------------
        group.MapGet("/tickets", async (string? search, string? status, string? priority,
                string? channel, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                TicketStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<TicketStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                TicketPriority? priorityValue = null;
                if (!string.IsNullOrWhiteSpace(priority)
                    && Enum.TryParse<TicketPriority>(priority, true, out var parsedPriority))
                    priorityValue = parsedPriority;

                TicketChannel? channelValue = null;
                if (!string.IsNullOrWhiteSpace(channel)
                    && Enum.TryParse<TicketChannel>(channel, true, out var parsedChannel))
                    channelValue = parsedChannel;

                return Results.Ok(await sender.Send(new ListTicketsQuery(
                    search, statusValue, priorityValue, channelValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListTickets");

        group.MapGet("/tickets/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetTicketQuery(id), ct)))
            .WithName("GetTicket");

        group.MapPost("/tickets", async (CreateTicketCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/helpdesk/tickets/{created.Id}", created);
            })
            .WithName("CreateTicket");

        group.MapPut("/tickets/{id:guid}", async (Guid id, UpdateTicketCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateTicket");

        group.MapPost("/tickets/{id:guid}/start", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new StartTicketCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("StartTicket");

        group.MapPost("/tickets/{id:guid}/pend", async (Guid id, PendTicketBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new PendTicketCommand(id, body.Reason), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("PendTicket");

        group.MapPost("/tickets/{id:guid}/resume", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ResumeTicketCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ResumeTicket");

        group.MapPost("/tickets/{id:guid}/resolve", async (Guid id, ResolveTicketBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ResolveTicketCommand(id, body.ResolutionSummary), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ResolveTicket");

        group.MapPost("/tickets/{id:guid}/close", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new CloseTicketCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CloseTicket");

        group.MapPost("/tickets/{id:guid}/reopen", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ReopenTicketCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ReopenTicket");

        group.MapPost("/tickets/{id:guid}/cancel", async (Guid id, CancelTicketBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new CancelTicketCommand(id, body.Reason), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CancelTicket");

        // ----- knowledge base --------------------------------------------------
        group.MapGet("/knowledge", async (string? search, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                ArticleStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<ArticleStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListKnowledgeArticlesQuery(
                    search, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListKnowledgeArticles");

        group.MapGet("/knowledge/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetKnowledgeArticleQuery(id), ct)))
            .WithName("GetKnowledgeArticle");

        group.MapPost("/knowledge", async (CreateKnowledgeArticleCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/helpdesk/knowledge/{created.Id}", created);
            })
            .WithName("CreateKnowledgeArticle");

        group.MapPut("/knowledge/{id:guid}", async (Guid id, UpdateKnowledgeArticleCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateKnowledgeArticle");

        group.MapPost("/knowledge/{id:guid}/publish", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new PublishKnowledgeArticleCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("PublishKnowledgeArticle");

        group.MapPost("/knowledge/{id:guid}/archive", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ArchiveKnowledgeArticleCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ArchiveKnowledgeArticle");

        // ----- customer satisfaction -------------------------------------------
        group.MapGet("/csat", async (string? search, int? rating,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListCsatResponsesQuery(
                    search, rating, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListCsatResponses");

        group.MapGet("/csat/eligible-tickets", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListCsatEligibleTicketsQuery(), ct)))
            .WithName("ListCsatEligibleTickets");

        group.MapPost("/csat", async (RecordCsatCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/helpdesk/csat/{created.Id}", created);
            })
            .WithName("RecordCsatResponse");

        return app;
    }
}

public sealed record PendTicketBody(string? Reason);

public sealed record ResolveTicketBody(string? ResolutionSummary);

public sealed record CancelTicketBody(string? Reason);
