using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Marketing.Domain;
using Rems.Modules.Marketing.Features.Audiences;
using Rems.Modules.Marketing.Features.Campaigns;
using Rems.Modules.Marketing.Features.Dashboard;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Marketing;

public static class MarketingModule
{
    public const string Name = "marketing";

    public static IServiceCollection AddMarketingModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapMarketingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/marketing")
            .WithTags("Marketing")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetMarketingDashboardQuery(), ct)))
            .WithName("GetMarketingDashboard");

        // ----- audiences -------------------------------------------------------
        group.MapGet("/audiences", async (string? search, string? segment, bool? active,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                AudienceSegment? segmentValue = null;
                if (!string.IsNullOrWhiteSpace(segment)
                    && Enum.TryParse<AudienceSegment>(segment, true, out var parsedSegment))
                    segmentValue = parsedSegment;

                return Results.Ok(await sender.Send(new ListAudiencesQuery(
                    search, segmentValue, active,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListAudiences");

        group.MapGet("/audiences/options", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListAudienceOptionsQuery(), ct)))
            .WithName("ListAudienceOptions");

        group.MapGet("/audiences/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetAudienceQuery(id), ct)))
            .WithName("GetAudience");

        group.MapPost("/audiences", async (CreateAudienceCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/marketing/audiences/{created.Id}", created);
            })
            .WithName("CreateAudience");

        group.MapPut("/audiences/{id:guid}", async (Guid id, UpdateAudienceCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateAudience");

        group.MapPost("/audiences/{id:guid}/status", async (Guid id, SetAudienceStatusBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SetAudienceActiveCommand(id, body.IsActive), ct)))
            .WithName("SetAudienceStatus");

        // ----- campaigns -------------------------------------------------------
        group.MapGet("/campaigns", async (string? search, string? channel, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                CampaignChannel? channelValue = null;
                if (!string.IsNullOrWhiteSpace(channel)
                    && Enum.TryParse<CampaignChannel>(channel, true, out var parsedChannel))
                    channelValue = parsedChannel;

                CampaignStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<CampaignStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListCampaignsQuery(
                    search, channelValue, statusValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListCampaigns");

        group.MapGet("/campaigns/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCampaignQuery(id), ct)))
            .WithName("GetCampaign");

        group.MapPost("/campaigns", async (CreateCampaignCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/marketing/campaigns/{created.Id}", created);
            })
            .WithName("CreateCampaign");

        group.MapPut("/campaigns/{id:guid}", async (Guid id, UpdateCampaignCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateCampaign");

        // ----- lifecycle -------------------------------------------------------
        group.MapPost("/campaigns/{id:guid}/schedule", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new ScheduleCampaignCommand(id), ct)))
            .WithName("ScheduleCampaign");

        group.MapPost("/campaigns/{id:guid}/start", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new StartCampaignCommand(id), ct)))
            .WithName("StartCampaign");

        group.MapPost("/campaigns/{id:guid}/complete", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteCampaignCommand(id), ct)))
            .WithName("CompleteCampaign");

        group.MapPost("/campaigns/{id:guid}/cancel", async (Guid id, CancelCampaignBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelCampaignCommand(id, body.Reason), ct)))
            .WithName("CancelCampaign");

        group.MapPost("/campaigns/{id:guid}/results", async (Guid id, RecordCampaignResultsBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RecordCampaignResultsCommand(id,
                    body.LeadsGenerated, body.Conversions, body.AttributedRevenue, body.ActualSpend), ct)))
            .WithName("RecordCampaignResults");

        return app;
    }
}

public sealed record SetAudienceStatusBody(bool IsActive);

public sealed record CancelCampaignBody(string? Reason);

public sealed record RecordCampaignResultsBody(
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    decimal ActualSpend);
