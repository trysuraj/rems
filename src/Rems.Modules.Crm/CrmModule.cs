using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Rems.Modules.Crm.Domain;
using Rems.Modules.Crm.Features.Activities;
using Rems.Modules.Crm.Features.Leads;
using Rems.Modules.Crm.Features.Opportunities;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Crm;

public static class CrmModule
{
    public const string Name = "crm";

    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/crm").WithTags("CRM");

        group.MapGet("/leads", async (string? status, string? search, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                LeadStatus? leadStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<LeadStatus>(status, true, out var parsed))
                    leadStatus = parsed;

                return Results.Ok(await sender.Send(
                    new ListLeadsQuery(leadStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListLeads");

        group.MapGet("/leads/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetLeadQuery(id), ct)))
            .WithName("GetLead");

        group.MapPost("/leads", async (CreateLeadCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/crm/leads/{created.Id}", created);
            })
            .WithName("CreateLead");

        group.MapPost("/leads/{id:guid}/status", async (Guid id, ChangeLeadStatusBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ChangeLeadStatusCommand(id, body.Status, body.Reason), ct)))
            .WithName("ChangeLeadStatus");

        group.MapPost("/leads/{id:guid}/convert", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ConvertLeadCommand(id), ct)))
            .WithName("ConvertLead");

        group.MapGet("/leads/{id:guid}/activities", async (Guid id, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListActivitiesQuery(id, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListLeadActivities");

        group.MapPost("/leads/{id:guid}/activities", async (Guid id, CreateActivityBody body, ISender sender, CancellationToken ct) =>
            {
                var command = new CreateActivityCommand(id, body.Type, body.Subject, body.Notes, body.DueAt);
                return Results.Created($"/api/v1/crm/leads/{id}/activities", await sender.Send(command, ct));
            })
            .WithName("CreateLeadActivity");

        group.MapPost("/activities/{id:guid}/complete", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CompleteActivityCommand(id), ct)))
            .WithName("CompleteActivity");

        group.MapGet("/opportunities", async (int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListOpportunitiesQuery(new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListOpportunities");

        group.MapPost("/opportunities", async (CreateOpportunityCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/crm/opportunities/{created.Id}", created);
            })
            .WithName("CreateOpportunity");

        return app;
    }

    public sealed record ChangeLeadStatusBody(LeadStatus Status, string? Reason);
    public sealed record CreateActivityBody(ActivityType Type, string Subject, string? Notes, DateTimeOffset? DueAt);
}
