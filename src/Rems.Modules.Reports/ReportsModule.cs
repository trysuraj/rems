using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Dashboard;
using Rems.Modules.Reports.Features.Evaluation;
using Rems.Modules.Reports.Features.Kpis;
using Rems.Modules.Reports.Features.Runs;
using Rems.Modules.Reports.Features.Schedules;
using Rems.Modules.Reports.Features.Views;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Reports;

public static class ReportsModule
{
    public const string Name = "reports";

    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddScoped<ReportQueryRunner>();
        return services;
    }

    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports")
            .WithTags("Reports")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetReportsDashboardQuery(), ct)))
            .WithName("GetReportsDashboard");

        // ----- catalogues ------------------------------------------------------
        group.MapGet("/datasets", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListReportDatasetsQuery(), ct)))
            .WithName("ListReportDatasets");

        // ----- KPIs ------------------------------------------------------------
        group.MapGet("/kpis/catalog", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetKpiCatalogQuery(), ct)))
            .WithName("GetKpiCatalog");

        group.MapGet("/kpis", async (string? search, string? category, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                KpiStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<KpiStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListKpisQuery(
                    search, category, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListKpis");

        group.MapGet("/kpis/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetKpiQuery(id), ct)))
            .WithName("GetKpi");

        group.MapPost("/kpis", async (CreateKpiCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/reports/kpis/{created.Id}", created);
            })
            .WithName("CreateKpi");

        group.MapPut("/kpis/{id:guid}", async (Guid id, UpdateKpiCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateKpi");

        group.MapPost("/kpis/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ArchiveKpiCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ArchiveKpi");

        group.MapPost("/kpis/{id:guid}/reactivate", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ReactivateKpiCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ReactivateKpi");

        // ----- saved views -----------------------------------------------------
        group.MapGet("/views", async (string? search, string? dataset, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                SavedViewStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SavedViewStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListSavedViewsQuery(
                    search, dataset, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListSavedViews");

        group.MapGet("/views/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSavedViewQuery(id), ct)))
            .WithName("GetSavedView");

        group.MapPost("/views", async (CreateSavedViewCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/reports/views/{created.Id}", created);
            })
            .WithName("CreateSavedView");

        group.MapPut("/views/{id:guid}", async (Guid id, UpdateSavedViewCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateSavedView");

        group.MapPost("/views/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ArchiveSavedViewCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ArchiveSavedView");

        group.MapPost("/views/{id:guid}/restore", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new RestoreSavedViewCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("RestoreSavedView");

        group.MapGet("/views/{id:guid}/result", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSavedViewResultQuery(id), ct)))
            .WithName("GetSavedViewResult");

        group.MapGet("/views/{id:guid}/export", async (Guid id, string? format,
                ISender sender, CancellationToken ct) =>
            {
                var file = await sender.Send(new ExportSavedViewQuery(id, format), ct);
                return Results.File(file.Content, file.ContentType, file.FileName);
            })
            .WithName("ExportSavedView");

        // ----- schedules -------------------------------------------------------
        group.MapGet("/schedules", async (string? search, string? frequency, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                ScheduleFrequency? frequencyValue = null;
                if (!string.IsNullOrWhiteSpace(frequency)
                    && Enum.TryParse<ScheduleFrequency>(frequency, true, out var parsedFrequency))
                    frequencyValue = parsedFrequency;

                ScheduleStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<ScheduleStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListReportSchedulesQuery(
                    search, frequencyValue, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListReportSchedules");

        group.MapGet("/schedules/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetReportScheduleQuery(id), ct)))
            .WithName("GetReportSchedule");

        group.MapPost("/schedules", async (CreateReportScheduleCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/reports/schedules/{created.Id}", created);
            })
            .WithName("CreateReportSchedule");

        group.MapPut("/schedules/{id:guid}", async (Guid id, UpdateReportScheduleCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateReportSchedule");

        group.MapPost("/schedules/{id:guid}/pause", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new PauseReportScheduleCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("PauseReportSchedule");

        group.MapPost("/schedules/{id:guid}/resume", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new ResumeReportScheduleCommand(id), ct);
                if (id != result.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(result);
            })
            .WithName("ResumeReportSchedule");

        group.MapPost("/schedules/{id:guid}/run", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RunReportScheduleCommand(id), ct)))
            .WithName("RunReportSchedule");

        // ----- run history -----------------------------------------------------
        group.MapGet("/runs", async (string? search, Guid? scheduleId,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListReportRunsQuery(
                    search, scheduleId, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListReportRuns");

        group.MapGet("/runs/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetReportRunQuery(id), ct)))
            .WithName("GetReportRun");

        return app;
    }
}
