using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Messaging.Domain;
using Rems.Modules.Messaging.Features.Dashboard;
using Rems.Modules.Messaging.Features.Messages;
using Rems.Modules.Messaging.Features.Templates;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Messaging;

public static class MessagingModule
{
    public const string Name = "messaging";

    public static IServiceCollection AddMessagingModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapMessagingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/messaging")
            .WithTags("Messaging")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetMessageDashboardQuery(), ct)))
            .WithName("GetMessageDashboard");

        // ----- templates -------------------------------------------------------
        group.MapGet("/templates", async (string? search, string? channel, bool? active,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                MessageChannel? channelValue = null;
                if (!string.IsNullOrWhiteSpace(channel)
                    && Enum.TryParse<MessageChannel>(channel, true, out var parsedChannel))
                    channelValue = parsedChannel;

                return Results.Ok(await sender.Send(new ListMessageTemplatesQuery(
                    search, channelValue, active,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListMessageTemplates");

        group.MapGet("/templates/options", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListMessageTemplateOptionsQuery(), ct)))
            .WithName("ListMessageTemplateOptions");

        group.MapGet("/templates/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetMessageTemplateQuery(id), ct)))
            .WithName("GetMessageTemplate");

        group.MapPost("/templates", async (CreateMessageTemplateCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/messaging/templates/{created.Id}", created);
            })
            .WithName("CreateMessageTemplate");

        group.MapPut("/templates/{id:guid}", async (Guid id, UpdateMessageTemplateCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateMessageTemplate");

        group.MapPost("/templates/{id:guid}/status", async (Guid id, SetTemplateStatusBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SetMessageTemplateStatusCommand(id, body.IsActive), ct)))
            .WithName("SetMessageTemplateStatus");

        // ----- outbox ----------------------------------------------------------
        group.MapGet("/messages", async (string? search, string? channel, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                MessageChannel? channelValue = null;
                if (!string.IsNullOrWhiteSpace(channel)
                    && Enum.TryParse<MessageChannel>(channel, true, out var parsedChannel))
                    channelValue = parsedChannel;

                MessageStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<MessageStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListMessagesQuery(
                    search, channelValue, statusValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListMessages");

        group.MapGet("/messages/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetMessageQuery(id), ct)))
            .WithName("GetMessage");

        group.MapPost("/messages", async (CreateMessageCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/messaging/messages/{created.Id}", created);
            })
            .WithName("CreateMessage");

        group.MapPut("/messages/{id:guid}", async (Guid id, UpdateMessageCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateMessage");

        // ----- workflow --------------------------------------------------------
        group.MapPost("/messages/{id:guid}/send", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new SendMessageCommand(id), ct)))
            .WithName("SendMessage");

        group.MapPost("/messages/{id:guid}/fail", async (Guid id, FailMessageBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new FailMessageCommand(id, body.Reason ?? string.Empty), ct)))
            .WithName("FailMessage");

        group.MapPost("/messages/{id:guid}/retry", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new RetryMessageCommand(id), ct)))
            .WithName("RetryMessage");

        group.MapPost("/messages/{id:guid}/cancel", async (Guid id, CancelMessageBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelMessageCommand(id, body.Reason), ct)))
            .WithName("CancelMessage");

        return app;
    }
}

public sealed record SetTemplateStatusBody(bool IsActive);

public sealed record FailMessageBody(string? Reason);

public sealed record CancelMessageBody(string? Reason);
