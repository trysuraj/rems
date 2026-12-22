using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Settings.Domain;
using Rems.Modules.Settings.Features.Catalog;
using Rems.Modules.Settings.Features.Dashboard;
using Rems.Modules.Settings.Features.Fields;
using Rems.Modules.Settings.Features.Locales;
using Rems.Modules.Settings.Features.Lookups;
using Rems.Modules.Settings.Features.Sequences;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Settings;

public static class SettingsModule
{
    public const string Name = "settings";

    public static IServiceCollection AddSettingsModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/settings")
            .WithTags("Settings")
            .RequireAuthorization();

        // ----- dashboard & catalogues -----------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSettingsDashboardQuery(), ct)))
            .WithName("GetSettingsDashboard");

        group.MapGet("/catalog", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetSettingsCatalogQuery(), ct)))
            .WithName("GetSettingsCatalog");

        // ----- lookups ---------------------------------------------------------
        group.MapGet("/lookups", async (string? search, string? module, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                SettingStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SettingStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListLookupSetsQuery(
                    search, module, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListLookupSets");

        group.MapGet("/lookups/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetLookupSetQuery(id), ct)))
            .WithName("GetLookupSet");

        group.MapPost("/lookups", async (CreateLookupSetCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/settings/lookups/{created.Id}", created);
            })
            .WithName("CreateLookupSet");

        group.MapPut("/lookups/{id:guid}", async (Guid id, UpdateLookupSetCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateLookupSet");

        group.MapPost("/lookups/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ArchiveLookupSetCommand(id), ct)))
            .WithName("ArchiveLookupSet");

        group.MapPost("/lookups/{id:guid}/restore", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RestoreLookupSetCommand(id), ct)))
            .WithName("RestoreLookupSet");

        group.MapPost("/lookups/{id:guid}/options", async (Guid id, CreateLookupOptionCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.LookupSetId)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("CreateLookupOption");

        group.MapPut("/lookups/{id:guid}/options/{optionId:guid}", async (Guid id, Guid optionId,
                UpdateLookupOptionCommand command, ISender sender, CancellationToken ct) =>
            {
                if (id != command.LookupSetId || optionId != command.OptionId)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateLookupOption");

        // ----- number sequences ------------------------------------------------
        group.MapGet("/sequences", async (string? search, string? module, string? resetPolicy,
                string? status, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                NumberResetPolicy? resetValue = null;
                if (!string.IsNullOrWhiteSpace(resetPolicy)
                    && Enum.TryParse<NumberResetPolicy>(resetPolicy, true, out var parsedReset))
                    resetValue = parsedReset;

                SettingStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SettingStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListNumberSequencesQuery(
                    search, module, resetValue, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListNumberSequences");

        group.MapGet("/sequences/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetNumberSequenceQuery(id), ct)))
            .WithName("GetNumberSequence");

        group.MapPost("/sequences", async (CreateNumberSequenceCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/settings/sequences/{created.Id}", created);
            })
            .WithName("CreateNumberSequence");

        group.MapPut("/sequences/{id:guid}", async (Guid id, UpdateNumberSequenceCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateNumberSequence");

        group.MapPost("/sequences/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ArchiveNumberSequenceCommand(id), ct)))
            .WithName("ArchiveNumberSequence");

        group.MapPost("/sequences/{id:guid}/restore", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RestoreNumberSequenceCommand(id), ct)))
            .WithName("RestoreNumberSequence");

        // ----- custom fields ---------------------------------------------------
        group.MapGet("/fields", async (string? search, string? entityType, string? dataType,
                string? status, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                CustomFieldDataType? dataTypeValue = null;
                if (!string.IsNullOrWhiteSpace(dataType)
                    && Enum.TryParse<CustomFieldDataType>(dataType, true, out var parsedType))
                    dataTypeValue = parsedType;

                SettingStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SettingStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListCustomFieldsQuery(
                    search, entityType, dataTypeValue, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListCustomFields");

        group.MapGet("/fields/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCustomFieldQuery(id), ct)))
            .WithName("GetCustomField");

        group.MapPost("/fields", async (CreateCustomFieldCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/settings/fields/{created.Id}", created);
            })
            .WithName("CreateCustomField");

        group.MapPut("/fields/{id:guid}", async (Guid id, UpdateCustomFieldCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateCustomField");

        group.MapPost("/fields/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ArchiveCustomFieldCommand(id), ct)))
            .WithName("ArchiveCustomField");

        group.MapPost("/fields/{id:guid}/restore", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RestoreCustomFieldCommand(id), ct)))
            .WithName("RestoreCustomField");

        // ----- localisation ----------------------------------------------------
        group.MapGet("/locales", async (string? search, string? direction, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                TextDirection? directionValue = null;
                if (!string.IsNullOrWhiteSpace(direction)
                    && Enum.TryParse<TextDirection>(direction, true, out var parsedDirection))
                    directionValue = parsedDirection;

                SettingStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<SettingStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                return Results.Ok(await sender.Send(new ListLocalesQuery(
                    search, directionValue, statusValue, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListLocales");

        group.MapGet("/locales/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetLocaleQuery(id), ct)))
            .WithName("GetLocale");

        group.MapPost("/locales", async (CreateLocaleCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/settings/locales/{created.Id}", created);
            })
            .WithName("CreateLocale");

        group.MapPut("/locales/{id:guid}", async (Guid id, UpdateLocaleCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateLocale");

        group.MapPost("/locales/{id:guid}/archive", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ArchiveLocaleCommand(id), ct)))
            .WithName("ArchiveLocale");

        group.MapPost("/locales/{id:guid}/restore", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RestoreLocaleCommand(id), ct)))
            .WithName("RestoreLocale");

        group.MapPost("/locales/{id:guid}/default", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new MakeLocaleDefaultCommand(id), ct)))
            .WithName("MakeLocaleDefault");

        return app;
    }
}
