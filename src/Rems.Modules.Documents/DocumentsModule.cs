using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Documents.Domain;
using Rems.Modules.Documents.Features.Dashboard;
using Rems.Modules.Documents.Features.Documents;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Documents;

public static class DocumentsModule
{
    public const string Name = "documents";

    public static IServiceCollection AddDocumentsModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapDocumentsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/documents")
            .WithTags("Documents")
            .RequireAuthorization();

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetDocumentDashboardQuery(), ct)))
            .WithName("GetDocumentDashboard");

        // ----- library ---------------------------------------------------------
        group.MapGet("/", async (string? search, string? category, string? status,
                string? confidentiality, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                DocumentCategory? categoryValue = null;
                if (!string.IsNullOrWhiteSpace(category)
                    && Enum.TryParse<DocumentCategory>(category, true, out var parsedCategory))
                    categoryValue = parsedCategory;

                DocumentStatus? statusValue = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<DocumentStatus>(status, true, out var parsedStatus))
                    statusValue = parsedStatus;

                Confidentiality? confidentialityValue = null;
                if (!string.IsNullOrWhiteSpace(confidentiality)
                    && Enum.TryParse<Confidentiality>(confidentiality, true, out var parsedConfidentiality))
                    confidentialityValue = parsedConfidentiality;

                return Results.Ok(await sender.Send(new ListDocumentsQuery(
                    search, categoryValue, statusValue, confidentialityValue,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListDocuments");

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetDocumentQuery(id), ct)))
            .WithName("GetDocument");

        group.MapPost("/", async (CreateDocumentCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/documents/{created.Id}", created);
            })
            .WithName("CreateDocument");

        group.MapPut("/{id:guid}", async (Guid id, UpdateDocumentCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id)
                    return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateDocument");

        // ----- workflow --------------------------------------------------------
        group.MapPost("/{id:guid}/submit", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new SubmitDocumentCommand(id), ct)))
            .WithName("SubmitDocument");

        group.MapPost("/{id:guid}/approve", async (Guid id, ApproveDocumentBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveDocumentCommand(id, body.Note), ct)))
            .WithName("ApproveDocument");

        group.MapPost("/{id:guid}/reject", async (Guid id, RejectDocumentBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectDocumentCommand(id, body.Note), ct)))
            .WithName("RejectDocument");

        group.MapPost("/{id:guid}/archive", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new ArchiveDocumentCommand(id), ct)))
            .WithName("ArchiveDocument");

        // ----- versions and files ---------------------------------------------
        group.MapGet("/{id:guid}/versions", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListDocumentVersionsQuery(id), ct)))
            .WithName("ListDocumentVersions");

        group.MapPost("/{id:guid}/versions", async (Guid id,
                [FromForm] IFormFile? file, [FromForm] string? notes,
                ISender sender, ICurrentUser currentUser, CancellationToken ct) =>
            {
                if (file is null || file.Length == 0)
                    throw new DomainException("documents.version.content", "Select a file to upload.");
                if (file.Length > DocumentVersion.MaxSizeBytes)
                    throw new DomainException("documents.version.too_large", "Files must be 2 MB or smaller.");

                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer, ct);

                var uploadedBy = currentUser.DisplayName ?? currentUser.Email ?? "System";
                var contentType = string.IsNullOrWhiteSpace(file.ContentType)
                    ? "application/octet-stream"
                    : file.ContentType;

                return Results.Ok(await sender.Send(new UploadDocumentVersionCommand(
                    id, file.FileName, contentType, buffer.ToArray(), notes, uploadedBy), ct));
            })
            .DisableAntiforgery()
            .WithName("UploadDocumentVersion");

        group.MapGet("/{id:guid}/versions/{versionId:guid}/download",
                async (Guid id, Guid versionId, ISender sender, CancellationToken ct) =>
            {
                var file = await sender.Send(new DownloadDocumentVersionQuery(id, versionId), ct);
                return Results.File(file.Content, file.ContentType, file.FileName);
            })
            .WithName("DownloadDocumentVersion");

        return app;
    }
}

public sealed record ApproveDocumentBody(string? Note);

public sealed record RejectDocumentBody(string Note);
