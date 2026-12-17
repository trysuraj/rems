using System.Security.Cryptography;
using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Documents.Domain;

public enum DocumentCategory { Contract, Policy, Drawing, Permit, Report, Correspondence, Template, Other }

public enum DocumentStatus { Draft, InReview, Approved, Archived }

public enum Confidentiality { Internal, Restricted, Confidential }

/// <summary>
/// A controlled document in the library. Documents move from Draft to InReview, then
/// Approved or back to Draft on rejection, and finally Archived. Every new file revision
/// is captured as a <see cref="DocumentVersion"/> and returns the document to Draft.
/// </summary>
public sealed class Document : AggregateRoot
{
    public const int MaxTitleLength = 160;
    public const int MaxOwnerLength = 120;
    public const int MaxDescriptionLength = 800;
    public const int MaxLinkedToLength = 160;
    public const int MaxTagsLength = 300;
    public const int MaxNotesLength = 800;
    public const int MaxDecisionNoteLength = 300;

    public string Number { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DocumentCategory Category { get; set; } = DocumentCategory.Other;
    public string? Description { get; set; }
    public string Owner { get; set; } = string.Empty;
    public string? LinkedTo { get; set; }
    public Confidentiality Confidentiality { get; set; } = Confidentiality.Internal;
    public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
    public DateOnly? RetentionDate { get; set; }
    public string? Tags { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }

    public ICollection<DocumentVersion> Versions { get; set; } = [];

    public static Document Create(
        string number,
        string title,
        DocumentCategory category,
        string? description,
        string owner,
        string? linkedTo,
        Confidentiality confidentiality,
        DateOnly? retentionDate,
        string? tags,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("documents.document.number", "A document number is required.");

        Validate(title, category, description, owner, linkedTo, confidentiality, retentionDate, tags, notes);

        return new Document
        {
            Number = number.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Category = category,
            Description = Clean(description),
            Owner = owner.Trim(),
            LinkedTo = Clean(linkedTo),
            Confidentiality = confidentiality,
            Status = DocumentStatus.Draft,
            RetentionDate = retentionDate,
            Tags = Clean(tags),
            Notes = Clean(notes)
        };
    }

    public void Update(
        string title,
        DocumentCategory category,
        string? description,
        string owner,
        string? linkedTo,
        Confidentiality confidentiality,
        DateOnly? retentionDate,
        string? tags,
        string? notes)
    {
        if (Status != DocumentStatus.Draft)
            throw new DomainException("documents.document.locked",
                "Only a draft document can be edited.");

        Validate(title, category, description, owner, linkedTo, confidentiality, retentionDate, tags, notes);

        Title = title.Trim();
        Category = category;
        Description = Clean(description);
        Owner = owner.Trim();
        LinkedTo = Clean(linkedTo);
        Confidentiality = confidentiality;
        RetentionDate = retentionDate;
        Tags = Clean(tags);
        Notes = Clean(notes);
    }

    public void SubmitForReview(DateTimeOffset now)
    {
        if (Status != DocumentStatus.Draft)
            throw new DomainException("documents.document.not_draft",
                "Only a draft document can be submitted for review.");
        if (Versions.Count == 0)
            throw new DomainException("documents.document.no_versions",
                "Upload at least one version before submitting for review.");

        Status = DocumentStatus.InReview;
        SubmittedAt = now;
        DecidedAt = null;
        DecisionNote = null;
    }

    public void Approve(DateTimeOffset now, string? note)
    {
        if (Status != DocumentStatus.InReview)
            throw new DomainException("documents.document.not_in_review",
                "Only a document in review can be approved.");

        Status = DocumentStatus.Approved;
        DecidedAt = now;
        DecisionNote = Clean(note);
    }

    public void Reject(DateTimeOffset now, string note)
    {
        if (Status != DocumentStatus.InReview)
            throw new DomainException("documents.document.not_in_review",
                "Only a document in review can be rejected.");
        if (string.IsNullOrWhiteSpace(note))
            throw new DomainException("documents.document.decision_note",
                "A rejection note is required.");

        Status = DocumentStatus.Draft;
        SubmittedAt = null;
        DecidedAt = now;
        DecisionNote = note.Trim();
    }

    public void Archive()
    {
        if (Status == DocumentStatus.Archived)
            throw new DomainException("documents.document.archived",
                "This document is already archived.");
        if (Status != DocumentStatus.Approved)
            throw new DomainException("documents.document.not_approved",
                "Only an approved document can be archived.");

        Status = DocumentStatus.Archived;
    }

    public DocumentVersion AddVersion(
        string fileName,
        string contentType,
        byte[] content,
        string? notes,
        string uploadedBy,
        DateTimeOffset now)
    {
        if (Status == DocumentStatus.Archived)
            throw new DomainException("documents.document.archived",
                "Archived documents cannot receive new versions.");

        var versionNumber = Versions.Count == 0 ? 1 : Versions.Max(v => v.VersionNumber) + 1;
        var version = DocumentVersion.Create(Id, versionNumber, fileName, contentType, content,
            notes, uploadedBy, now);

        if (Status != DocumentStatus.Draft)
        {
            Status = DocumentStatus.Draft;
            SubmittedAt = null;
            DecidedAt = null;
            DecisionNote = null;
        }

        Versions.Add(version);
        return version;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string title,
        DocumentCategory category,
        string? description,
        string owner,
        string? linkedTo,
        Confidentiality confidentiality,
        DateOnly? retentionDate,
        string? tags,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("documents.document.title", "A document title is required.");
        if (title.Trim().Length > MaxTitleLength)
            throw new DomainException("documents.document.title",
                $"The document title must be {MaxTitleLength} characters or fewer.");
        if (!Enum.IsDefined(category))
            throw new DomainException("documents.document.category", "Select a valid document category.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("documents.document.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(owner))
            throw new DomainException("documents.document.owner", "A document owner is required.");
        if (owner.Trim().Length > MaxOwnerLength)
            throw new DomainException("documents.document.owner",
                $"The owner must be {MaxOwnerLength} characters or fewer.");
        if (linkedTo is not null && linkedTo.Trim().Length > MaxLinkedToLength)
            throw new DomainException("documents.document.linked_to",
                $"The linked reference must be {MaxLinkedToLength} characters or fewer.");
        if (!Enum.IsDefined(confidentiality))
            throw new DomainException("documents.document.confidentiality",
                "Select a valid confidentiality level.");
        if (retentionDate.HasValue && retentionDate.Value == default)
            throw new DomainException("documents.document.retention_date",
                "The retention date is not valid.");
        if (tags is not null && tags.Trim().Length > MaxTagsLength)
            throw new DomainException("documents.document.tags",
                $"Tags must be {MaxTagsLength} characters or fewer.");
        if (notes is not null && notes.Trim().Length > MaxNotesLength)
            throw new DomainException("documents.document.notes",
                $"Notes must be {MaxNotesLength} characters or fewer.");
    }
}

/// <summary>A single uploaded file revision belonging to a document.</summary>
public sealed class DocumentVersion : Entity
{
    public const int MaxSizeBytes = 2 * 1024 * 1024;
    public const int MaxFileNameLength = 260;
    public const int MaxContentTypeLength = 120;
    public const int MaxNotesLength = 300;

    public Guid DocumentId { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public byte[] Content { get; set; } = [];
    public string Checksum { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }

    public Document? Document { get; set; }

    internal static DocumentVersion Create(
        Guid documentId,
        int versionNumber,
        string fileName,
        string contentType,
        byte[] content,
        string? notes,
        string uploadedBy,
        DateTimeOffset now)
    {
        if (versionNumber < 1)
            throw new DomainException("documents.version.number", "A version number is required.");
        if (string.IsNullOrWhiteSpace(fileName))
            throw new DomainException("documents.version.file_name", "A file name is required.");
        var cleanFileName = Path.GetFileName(fileName.Trim());
        if (cleanFileName.Length == 0)
            throw new DomainException("documents.version.file_name", "A file name is required.");
        if (cleanFileName.Length > MaxFileNameLength)
            throw new DomainException("documents.version.file_name",
                $"The file name must be {MaxFileNameLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(contentType))
            throw new DomainException("documents.version.content_type", "A file content type is required.");
        var cleanContentType = contentType.Trim().ToLowerInvariant();
        if (cleanContentType.Length > MaxContentTypeLength)
            throw new DomainException("documents.version.content_type",
                $"The file content type must be {MaxContentTypeLength} characters or fewer.");
        if (content is null || content.Length == 0)
            throw new DomainException("documents.version.content", "The selected file is empty.");
        if (content.Length > MaxSizeBytes)
            throw new DomainException("documents.version.too_large", "Files must be 2 MB or smaller.");

        var cleanNotes = Document.Clean(notes);
        if (cleanNotes is { Length: > MaxNotesLength })
            throw new DomainException("documents.version.notes",
                $"Version notes must be {MaxNotesLength} characters or fewer.");

        var cleanUploadedBy = string.IsNullOrWhiteSpace(uploadedBy) ? "System" : uploadedBy.Trim();
        if (cleanUploadedBy.Length > 120) cleanUploadedBy = cleanUploadedBy[..120];

        return new DocumentVersion
        {
            DocumentId = documentId,
            VersionNumber = versionNumber,
            FileName = cleanFileName,
            ContentType = cleanContentType,
            SizeBytes = content.LongLength,
            Content = [.. content],
            Checksum = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
            Notes = cleanNotes,
            UploadedBy = cleanUploadedBy,
            UploadedAt = now
        };
    }
}
