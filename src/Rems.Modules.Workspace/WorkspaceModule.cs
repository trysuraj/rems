using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Workspace.Domain;
using Rems.Modules.Workspace.Features.Dashboard;
using Rems.Modules.Workspace.Features.Diaries;
using Rems.Modules.Workspace.Features.Projects;
using Rems.Modules.Workspace.Features.Snags;
using Rems.Modules.Workspace.Features.Tasks;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Workspace;

public static class WorkspaceModule
{
    public const string Name = "workspace";

    public static IServiceCollection AddWorkspaceModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapWorkspaceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/workspace")
            .WithTags("Workspace")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetWorkspaceDashboardQuery(), ct)))
            .WithName("GetWorkspaceDashboard");

        // ----- projects --------------------------------------------------------
        group.MapGet("/projects", async (string? search, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                ProjectStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<ProjectStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListProjectsQuery(
                    search, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListProjects");

        group.MapGet("/projects/options", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListProjectOptionsQuery(), ct)))
            .WithName("ListProjectOptions");

        group.MapGet("/projects/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetProjectQuery(id), ct)))
            .WithName("GetProject");

        group.MapPost("/projects", async (CreateProjectCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/workspace/projects/{created.Id}", created);
            })
            .WithName("CreateProject");

        group.MapPut("/projects/{id:guid}", async (Guid id, UpdateProjectCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateProject");

        group.MapPost("/projects/{id:guid}/activate", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ActivateProjectCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ActivateProject");

        group.MapPost("/projects/{id:guid}/hold", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new HoldProjectCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("HoldProject");

        group.MapPost("/projects/{id:guid}/resume", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ResumeProjectCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ResumeProject");

        group.MapPost("/projects/{id:guid}/complete", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new CompleteProjectCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CompleteProject");

        group.MapPost("/projects/{id:guid}/cancel", async (Guid id, CancelProjectBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new CancelProjectCommand(id, body.Reason), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CancelProject");

        // ----- tasks -----------------------------------------------------------
        group.MapGet("/tasks", async (string? search, Guid? projectId, string? status, string? priority,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                WorkTaskStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<WorkTaskStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                TaskPriority? priorityValue = null;
                if (!string.IsNullOrWhiteSpace(priority)
                    && Enum.TryParse<TaskPriority>(priority, true, out var parsedPriority))
                    priorityValue = parsedPriority;

                return Results.Ok(await sender.Send(new ListTasksQuery(
                    search, projectId, statusValue, priorityValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListTasks");

        group.MapGet("/tasks/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetTaskQuery(id), ct)))
            .WithName("GetTask");

        group.MapPost("/tasks", async (CreateTaskCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/workspace/tasks/{created.Id}", created);
            })
            .WithName("CreateTask");

        group.MapPut("/tasks/{id:guid}", async (Guid id, UpdateTaskCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateTask");

        group.MapPost("/tasks/{id:guid}/start", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new StartTaskCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("StartTask");

        group.MapPost("/tasks/{id:guid}/block", async (Guid id, BlockTaskBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new BlockTaskCommand(id, body.Reason), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("BlockTask");

        group.MapPost("/tasks/{id:guid}/unblock", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new UnblockTaskCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("UnblockTask");

        group.MapPost("/tasks/{id:guid}/complete", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new CompleteTaskCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CompleteTask");

        group.MapPost("/tasks/{id:guid}/reopen", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ReopenTaskCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ReopenTask");

        // ----- snags -----------------------------------------------------------
        group.MapGet("/snags", async (string? search, Guid? projectId, string? status, string? severity,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                SnagStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SnagStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                SnagSeverity? severityValue = null;
                if (!string.IsNullOrWhiteSpace(severity)
                    && Enum.TryParse<SnagSeverity>(severity, true, out var parsedSeverity))
                    severityValue = parsedSeverity;

                return Results.Ok(await sender.Send(new ListSnagsQuery(
                    search, projectId, statusValue, severityValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListSnags");

        group.MapGet("/snags/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSnagQuery(id), ct)))
            .WithName("GetSnag");

        group.MapPost("/snags", async (CreateSnagCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/workspace/snags/{created.Id}", created);
            })
            .WithName("CreateSnag");

        group.MapPut("/snags/{id:guid}", async (Guid id, UpdateSnagCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateSnag");

        group.MapPost("/snags/{id:guid}/start", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new StartSnagCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("StartSnag");

        group.MapPost("/snags/{id:guid}/resolve", async (Guid id, ResolveSnagBody body,
                ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ResolveSnagCommand(id, body.ResolutionNotes), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ResolveSnag");

        group.MapPost("/snags/{id:guid}/close", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new CloseSnagCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("CloseSnag");

        group.MapPost("/snags/{id:guid}/reopen", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(new ReopenSnagCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ReopenSnag");

        // ----- site diaries ----------------------------------------------------
        group.MapGet("/diaries", async (string? search, Guid? projectId, string? weather,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                DiaryWeather? weatherValue = null;
                if (!string.IsNullOrWhiteSpace(weather)
                    && Enum.TryParse<DiaryWeather>(weather, true, out var parsedWeather))
                    weatherValue = parsedWeather;

                return Results.Ok(await sender.Send(new ListSiteDiariesQuery(
                    search, projectId, weatherValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListSiteDiaries");

        group.MapGet("/diaries/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSiteDiaryQuery(id), ct)))
            .WithName("GetSiteDiary");

        group.MapPost("/diaries", async (CreateSiteDiaryCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/workspace/diaries/{created.Id}", created);
            })
            .WithName("CreateSiteDiary");

        group.MapPut("/diaries/{id:guid}", async (Guid id, UpdateSiteDiaryCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateSiteDiary");

        group.MapDelete("/diaries/{id:guid}", async (Guid id, ISender sender,
                CancellationToken ct) =>
            {
                await sender.Send(new DeleteSiteDiaryCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteSiteDiary");

        return app;
    }
}

public sealed record CancelProjectBody(string? Reason);

public sealed record BlockTaskBody(string? Reason);

public sealed record ResolveSnagBody(string? ResolutionNotes);
