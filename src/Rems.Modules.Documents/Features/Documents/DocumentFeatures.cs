using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Documents.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Documents.Features.Documents;

public sealed record DocumentVersionDto(
    Guid Id,
    int VersionNumber,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Checksum,
    string? Notes,
    string UploadedBy,
    DateTimeOffset UploadedAt);

public sealed record DocumentListItemDto(
    Guid Id,
    string Number,
    string Title,
    string Category,
    string Owner,
    string? LinkedTo,
    string Confidentiality,
    string Status,
    DateOnly? RetentionDate,
    int VersionCount,
    DateTimeOffset? LatestVersionAt,
    DateTimeOffset? ModifiedAt);

public sealed record DocumentDto(
    Guid Id,
    string Number,
    string Title,
    string Category,
    string? Description,
    string Owner,
    string? LinkedTo,
    string Confidentiality,
    string Status,
    DateOnly? RetentionDate,
    string? Tags,
    string? Notes,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    string? DecisionNote,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt,
    IReadOnlyList<DocumentVersionDto> Versions);

public sealed record DocumentFileDto(
    string FileName,
    string ContentType,
    byte[] Content,
    string Checksum);

internal static class DocumentProjection
{
    public static DocumentVersionDto Version(DocumentVersion version) =>
        new(
            version.Id,
            version.VersionNumber,
            version.FileName,
            version.ContentType,
            version.SizeBytes,
            version.Checksum,
            version.Notes,
            version.UploadedBy,
            version.UploadedAt);

    public static DocumentDto Detail(Document document, IReadOnlyList<DocumentVersionDto> versions) =>
        new(
            document.Id,
            document.Number,
            document.Title,
            document.Category.ToString(),
            document.Description,
            document.Owner,
            document.LinkedTo,
            document.Confidentiality.ToString(),
            document.Status.ToString(),
            document.RetentionDate,
            document.Tags,
            document.Notes,
            document.SubmittedAt,
            document.DecidedAt,
            document.DecisionNote,
            document.CreatedAt,
            document.ModifiedAt,
            versions);

    public static DocumentDto Detail(Document document) =>
        Detail(document, document.Versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(Version)
            .ToArray());

    public static DocumentListItemDto ListItem(
        Document document,
        int versionCount,
        DateTimeOffset? latestVersionAt) =>
        new(
            document.Id,
            document.Number,
            document.Title,
            document.Category.ToString(),
            document.Owner,
            document.LinkedTo,
            document.Confidentiality.ToString(),
            document.Status.ToString(),
            document.RetentionDate,
            versionCount,
            latestVersionAt,
            document.ModifiedAt);
}

internal static class DocumentLoader
{
    public static async Task<Document> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Document>()
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
        ?? throw new NotFoundException("Document", id);
}

internal static class DocumentNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"DOC-{clock.Today.Year:0000}-";
        var last = await db.Set<Document>()
            .IgnoreQueryFilters()
            .Where(d => d.Number.StartsWith(prefix))
            .OrderByDescending(d => d.Number)
            .Select(d => d.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListDocumentsQuery(
    string? Search,
    DocumentCategory? Category,
    DocumentStatus? Status,
    Confidentiality? Confidentiality,
    PageRequest Page) : IQuery<PagedResult<DocumentListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.read";
}

internal sealed class ListDocumentsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDocumentsQuery, PagedResult<DocumentListItemDto>>
{
    public async Task<PagedResult<DocumentListItemDto>> Handle(
        ListDocumentsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Document>().AsNoTracking().AsQueryable();

        if (request.Category.HasValue) query = query.Where(d => d.Category == request.Category.Value);
        if (request.Status.HasValue) query = query.Where(d => d.Status == request.Status.Value);
        if (request.Confidentiality.HasValue)
            query = query.Where(d => d.Confidentiality == request.Confidentiality.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(d => d.Number.Contains(term)
                || d.Title.Contains(term)
                || d.Owner.Contains(term)
                || (d.Description != null && d.Description.Contains(term))
                || (d.LinkedTo != null && d.LinkedTo.Contains(term))
                || (d.Tags != null && d.Tags.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var documents = await query
            .OrderByDescending(d => d.ModifiedAt ?? d.CreatedAt)
            .ThenByDescending(d => d.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var ids = documents.Select(d => d.Id).ToArray();
        var versionRows = ids.Length == 0
            ? []
            : await db.Set<DocumentVersion>().AsNoTracking()
                .Where(v => ids.Contains(v.DocumentId))
                .Select(v => new { v.DocumentId, v.UploadedAt })
                .ToListAsync(cancellationToken);

        var stats = versionRows
            .GroupBy(v => v.DocumentId)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), Latest: g.Max(x => x.UploadedAt)));

        return new PagedResult<DocumentListItemDto>(
            documents.Select(d =>
            {
                stats.TryGetValue(d.Id, out var info);
                return DocumentProjection.ListItem(d, info.Count, info.Count == 0 ? null : info.Latest);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetDocumentQuery(Guid Id) : IQuery<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.read";
}

internal sealed class GetDocumentHandler(IApplicationDbContext db)
    : IQueryHandler<GetDocumentQuery, DocumentDto>
{
    public async Task<DocumentDto> Handle(GetDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await db.Set<Document>().AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Document", request.Id);

        var versions = await db.Set<DocumentVersion>().AsNoTracking()
            .Where(v => v.DocumentId == request.Id)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new DocumentVersionDto(
                v.Id,
                v.VersionNumber,
                v.FileName,
                v.ContentType,
                v.SizeBytes,
                v.Checksum,
                v.Notes,
                v.UploadedBy,
                v.UploadedAt))
            .ToListAsync(cancellationToken);

        return DocumentProjection.Detail(document, versions);
    }
}

public sealed record CreateDocumentCommand(
    string Title,
    DocumentCategory Category,
    string? Description,
    string Owner,
    string? LinkedTo,
    Confidentiality Confidentiality,
    DateOnly? RetentionDate,
    string? Tags,
    string? Notes) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.create";
}

internal sealed class CreateDocumentValidator : AbstractValidator<CreateDocumentCommand>
{
    public CreateDocumentValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(Document.MaxTitleLength);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(Document.MaxDescriptionLength);
        RuleFor(x => x.Owner).NotEmpty().MaximumLength(Document.MaxOwnerLength);
        RuleFor(x => x.LinkedTo).MaximumLength(Document.MaxLinkedToLength);
        RuleFor(x => x.Confidentiality).IsInEnum();
        RuleFor(x => x.Tags).MaximumLength(Document.MaxTagsLength);
        RuleFor(x => x.Notes).MaximumLength(Document.MaxNotesLength);
    }
}

internal sealed class CreateDocumentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        CreateDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var number = await DocumentNumbers.NextAsync(db, clock, cancellationToken);
        var document = Document.Create(number, request.Title, request.Category, request.Description,
            request.Owner, request.LinkedTo, request.Confidentiality, request.RetentionDate,
            request.Tags, request.Notes);

        db.Set<Document>().Add(document);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document, []);
    }
}

public sealed record UpdateDocumentCommand(
    Guid Id,
    string Title,
    DocumentCategory Category,
    string? Description,
    string Owner,
    string? LinkedTo,
    Confidentiality Confidentiality,
    DateOnly? RetentionDate,
    string? Tags,
    string? Notes) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.update";
}

internal sealed class UpdateDocumentValidator : AbstractValidator<UpdateDocumentCommand>
{
    public UpdateDocumentValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(Document.MaxTitleLength);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(Document.MaxDescriptionLength);
        RuleFor(x => x.Owner).NotEmpty().MaximumLength(Document.MaxOwnerLength);
        RuleFor(x => x.LinkedTo).MaximumLength(Document.MaxLinkedToLength);
        RuleFor(x => x.Confidentiality).IsInEnum();
        RuleFor(x => x.Tags).MaximumLength(Document.MaxTagsLength);
        RuleFor(x => x.Notes).MaximumLength(Document.MaxNotesLength);
    }
}

internal sealed class UpdateDocumentHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        UpdateDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.Id, cancellationToken);
        document.Update(request.Title, request.Category, request.Description, request.Owner,
            request.LinkedTo, request.Confidentiality, request.RetentionDate, request.Tags, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record SubmitDocumentCommand(Guid Id) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.submit";
}

internal sealed class SubmitDocumentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<SubmitDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        SubmitDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.Id, cancellationToken);
        document.SubmitForReview(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record ApproveDocumentCommand(Guid Id, string? Note) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.approve";
}

internal sealed class ApproveDocumentValidator : AbstractValidator<ApproveDocumentCommand>
{
    public ApproveDocumentValidator()
    {
        RuleFor(x => x.Note).MaximumLength(Document.MaxDecisionNoteLength)
            .When(x => !string.IsNullOrWhiteSpace(x.Note));
    }
}

internal sealed class ApproveDocumentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ApproveDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        ApproveDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.Id, cancellationToken);
        document.Approve(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record RejectDocumentCommand(Guid Id, string Note) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.reject";
}

internal sealed class RejectDocumentValidator : AbstractValidator<RejectDocumentCommand>
{
    public RejectDocumentValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MaximumLength(Document.MaxDecisionNoteLength);
    }
}

internal sealed class RejectDocumentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RejectDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        RejectDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.Id, cancellationToken);
        document.Reject(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record ArchiveDocumentCommand(Guid Id) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.archive";
}

internal sealed class ArchiveDocumentHandler(IApplicationDbContext db)
    : ICommandHandler<ArchiveDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        ArchiveDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.Id, cancellationToken);
        document.Archive();
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record ListDocumentVersionsQuery(Guid DocumentId)
    : IQuery<IReadOnlyList<DocumentVersionDto>>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.versions.read";
}

internal sealed class ListDocumentVersionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDocumentVersionsQuery, IReadOnlyList<DocumentVersionDto>>
{
    public async Task<IReadOnlyList<DocumentVersionDto>> Handle(
        ListDocumentVersionsQuery request,
        CancellationToken cancellationToken)
    {
        var exists = await db.Set<Document>().AsNoTracking()
            .AnyAsync(d => d.Id == request.DocumentId, cancellationToken);
        if (!exists) throw new NotFoundException("Document", request.DocumentId);

        return await db.Set<DocumentVersion>().AsNoTracking()
            .Where(v => v.DocumentId == request.DocumentId)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new DocumentVersionDto(
                v.Id,
                v.VersionNumber,
                v.FileName,
                v.ContentType,
                v.SizeBytes,
                v.Checksum,
                v.Notes,
                v.UploadedBy,
                v.UploadedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record UploadDocumentVersionCommand(
    Guid DocumentId,
    string FileName,
    string ContentType,
    byte[] Content,
    string? Notes,
    string UploadedBy) : ICommand<DocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.versions.create";
}

internal sealed class UploadDocumentVersionValidator : AbstractValidator<UploadDocumentVersionCommand>
{
    public UploadDocumentVersionValidator()
    {
        RuleFor(x => x.DocumentId).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(DocumentVersion.MaxFileNameLength);
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(DocumentVersion.MaxContentTypeLength);
        RuleFor(x => x.Content).NotNull()
            .Must(content => content is { Length: > 0 })
            .WithMessage("Select a file to upload.");
        RuleFor(x => x.Content)
            .Must(content => content is null || content.Length <= DocumentVersion.MaxSizeBytes)
            .WithMessage("Files must be 2 MB or smaller.");
        RuleFor(x => x.Notes).MaximumLength(DocumentVersion.MaxNotesLength);
        RuleFor(x => x.UploadedBy).NotEmpty().MaximumLength(120);
    }
}

internal sealed class UploadDocumentVersionHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UploadDocumentVersionCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(
        UploadDocumentVersionCommand request,
        CancellationToken cancellationToken)
    {
        var document = await DocumentLoader.LoadAsync(db, request.DocumentId, cancellationToken);
        document.AddVersion(request.FileName, request.ContentType, request.Content, request.Notes,
            request.UploadedBy, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return DocumentProjection.Detail(document);
    }
}

public sealed record DownloadDocumentVersionQuery(Guid DocumentId, Guid VersionId)
    : IQuery<DocumentFileDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.documents.download";
}

internal sealed class DownloadDocumentVersionHandler(IApplicationDbContext db)
    : IQueryHandler<DownloadDocumentVersionQuery, DocumentFileDto>
{
    public async Task<DocumentFileDto> Handle(
        DownloadDocumentVersionQuery request,
        CancellationToken cancellationToken) =>
        await db.Set<DocumentVersion>().AsNoTracking()
            .Where(v => v.Id == request.VersionId && v.DocumentId == request.DocumentId)
            .Select(v => new DocumentFileDto(v.FileName, v.ContentType, v.Content, v.Checksum))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Document version", request.VersionId);
}
