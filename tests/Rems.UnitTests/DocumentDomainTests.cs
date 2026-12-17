using System.Security.Cryptography;
using System.Text;
using Rems.Modules.Documents.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class DocumentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static Document NewDocument(
        string number = "DOC-2026-0001",
        string title = "Master Service Agreement",
        DocumentCategory category = DocumentCategory.Contract,
        string? description = "Facilities agreement for the estate.",
        string owner = "Sarah Mwakalinga",
        string? linkedTo = "Palm Grove Estate",
        Confidentiality confidentiality = Confidentiality.Restricted,
        DateOnly? retentionDate = null,
        string? tags = "contract, legal",
        string? notes = "Review annually.") =>
        Document.Create(number, title, category, description, owner, linkedTo, confidentiality,
            retentionDate ?? new DateOnly(2027, 1, 31), tags, notes);

    private static DocumentVersion AddVersion(
        Document document,
        string content = "hello",
        string fileName = "plan.md",
        string contentType = "text/markdown",
        string? notes = null,
        string uploadedBy = "Sarah Mwakalinga",
        DateTimeOffset? now = null) =>
        document.AddVersion(fileName, contentType, Encoding.UTF8.GetBytes(content), notes,
            uploadedBy, now ?? Now);

    // ----- document ------------------------------------------------------

    [Fact]
    public void Document_create_normalises_fields_and_starts_draft()
    {
        var document = Document.Create(" doc-2026-0001 ", " Master Service Agreement ",
            DocumentCategory.Contract, " Facilities agreement ", " Sarah Mwakalinga ",
            " Palm Grove Estate ", Confidentiality.Restricted, new DateOnly(2027, 1, 31),
            " contract, legal ", " Review annually ");

        Assert.Equal("DOC-2026-0001", document.Number);
        Assert.Equal("Master Service Agreement", document.Title);
        Assert.Equal(DocumentCategory.Contract, document.Category);
        Assert.Equal("Facilities agreement", document.Description);
        Assert.Equal("Sarah Mwakalinga", document.Owner);
        Assert.Equal("Palm Grove Estate", document.LinkedTo);
        Assert.Equal(Confidentiality.Restricted, document.Confidentiality);
        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Equal(new DateOnly(2027, 1, 31), document.RetentionDate);
        Assert.Equal("contract, legal", document.Tags);
        Assert.Equal("Review annually", document.Notes);
        Assert.Empty(document.Versions);
    }

    [Fact]
    public void Document_create_requires_number_title_and_owner()
    {
        Assert.Equal("documents.document.number", Assert.Throws<DomainException>(() =>
            Document.Create(" ", "Title", DocumentCategory.Policy, null, "Owner", null,
                Confidentiality.Internal, null, null, null)).Code);
        Assert.Equal("documents.document.title", Assert.Throws<DomainException>(() =>
            Document.Create("DOC-1", " ", DocumentCategory.Policy, null, "Owner", null,
                Confidentiality.Internal, null, null, null)).Code);
        Assert.Equal("documents.document.owner", Assert.Throws<DomainException>(() =>
            Document.Create("DOC-1", "Title", DocumentCategory.Policy, null, " ", null,
                Confidentiality.Internal, null, null, null)).Code);
    }

    [Fact]
    public void Document_create_validates_lengths_kind_and_classification()
    {
        Assert.Equal("documents.document.title", Assert.Throws<DomainException>(() =>
            NewDocument(title: new string('a', Document.MaxTitleLength + 1))).Code);
        Assert.Equal("documents.document.category", Assert.Throws<DomainException>(() =>
            NewDocument(category: (DocumentCategory)99)).Code);
        Assert.Equal("documents.document.description", Assert.Throws<DomainException>(() =>
            NewDocument(description: new string('a', Document.MaxDescriptionLength + 1))).Code);
        Assert.Equal("documents.document.owner", Assert.Throws<DomainException>(() =>
            NewDocument(owner: new string('a', Document.MaxOwnerLength + 1))).Code);
        Assert.Equal("documents.document.linked_to", Assert.Throws<DomainException>(() =>
            NewDocument(linkedTo: new string('a', Document.MaxLinkedToLength + 1))).Code);
        Assert.Equal("documents.document.confidentiality", Assert.Throws<DomainException>(() =>
            NewDocument(confidentiality: (Confidentiality)99)).Code);
        Assert.Equal("documents.document.retention_date", Assert.Throws<DomainException>(() =>
            NewDocument(retentionDate: default(DateOnly))).Code);
        Assert.Equal("documents.document.tags", Assert.Throws<DomainException>(() =>
            NewDocument(tags: new string('a', Document.MaxTagsLength + 1))).Code);
        Assert.Equal("documents.document.notes", Assert.Throws<DomainException>(() =>
            NewDocument(notes: new string('a', Document.MaxNotesLength + 1))).Code);
    }

    [Fact]
    public void Document_update_changes_fields_and_clears_optional_values()
    {
        var document = NewDocument();
        var retention = new DateOnly(2028, 6, 30);

        document.Update(" Data Protection Policy ", DocumentCategory.Policy, " ",
            " Henry Mwaikambo ", " ", Confidentiality.Internal, retention, " ", " ");

        Assert.Equal("Data Protection Policy", document.Title);
        Assert.Equal(DocumentCategory.Policy, document.Category);
        Assert.Null(document.Description);
        Assert.Equal("Henry Mwaikambo", document.Owner);
        Assert.Null(document.LinkedTo);
        Assert.Equal(Confidentiality.Internal, document.Confidentiality);
        Assert.Equal(retention, document.RetentionDate);
        Assert.Null(document.Tags);
        Assert.Null(document.Notes);
        Assert.Equal(DocumentStatus.Draft, document.Status);
    }

    [Fact]
    public void Document_update_is_only_allowed_while_draft()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);

        Assert.Equal("documents.document.locked", Assert.Throws<DomainException>(() =>
            document.Update("Changed", DocumentCategory.Policy, null, "Owner", null,
                Confidentiality.Internal, null, null, null)).Code);
    }

    [Fact]
    public void Document_submit_for_review_requires_a_version()
    {
        var document = NewDocument();

        Assert.Equal("documents.document.no_versions", Assert.Throws<DomainException>(() =>
            document.SubmitForReview(Now)).Code);

        AddVersion(document);
        document.SubmitForReview(Now);

        Assert.Equal(DocumentStatus.InReview, document.Status);
        Assert.Equal(Now, document.SubmittedAt);
        Assert.Null(document.DecidedAt);
    }

    [Fact]
    public void Document_submit_for_review_only_accepts_drafts()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);

        Assert.Equal("documents.document.not_draft", Assert.Throws<DomainException>(() =>
            document.SubmitForReview(Now.AddHours(1))).Code);
    }

    [Fact]
    public void Document_approve_requires_review_and_records_the_note()
    {
        var document = NewDocument();
        Assert.Equal("documents.document.not_in_review", Assert.Throws<DomainException>(() =>
            document.Approve(Now, null)).Code);

        AddVersion(document);
        document.SubmitForReview(Now);
        document.Approve(Now.AddHours(2), " Approved by legal. ");

        Assert.Equal(DocumentStatus.Approved, document.Status);
        Assert.Equal(Now.AddHours(2), document.DecidedAt);
        Assert.Equal("Approved by legal.", document.DecisionNote);
        Assert.Equal("documents.document.not_in_review", Assert.Throws<DomainException>(() =>
            document.Approve(Now.AddHours(3), null)).Code);
    }

    [Fact]
    public void Document_reject_requires_review_and_a_note_then_returns_to_draft()
    {
        var document = NewDocument();
        Assert.Equal("documents.document.not_in_review", Assert.Throws<DomainException>(() =>
            document.Reject(Now, "Fix")).Code);

        AddVersion(document);
        document.SubmitForReview(Now);
        Assert.Equal("documents.document.decision_note", Assert.Throws<DomainException>(() =>
            document.Reject(Now.AddHours(1), " ")).Code);

        document.Reject(Now.AddHours(2), " Fix the schedule of rates. ");

        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Null(document.SubmittedAt);
        Assert.Equal(Now.AddHours(2), document.DecidedAt);
        Assert.Equal("Fix the schedule of rates.", document.DecisionNote);
    }

    [Fact]
    public void Rejected_document_can_be_corrected_and_resubmitted()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);
        document.Reject(Now.AddHours(1), "Fix the schedule of rates.");

        document.Update("Master Service Agreement Rev B", DocumentCategory.Contract,
            document.Description, document.Owner, document.LinkedTo, document.Confidentiality,
            document.RetentionDate, document.Tags, document.Notes);
        document.SubmitForReview(Now.AddHours(2));

        Assert.Equal(DocumentStatus.InReview, document.Status);
        Assert.Equal(Now.AddHours(2), document.SubmittedAt);
        Assert.Null(document.DecidedAt);
        Assert.Null(document.DecisionNote);
    }

    [Fact]
    public void Document_archive_only_accepts_approved_documents()
    {
        var document = NewDocument();
        Assert.Equal("documents.document.not_approved", Assert.Throws<DomainException>(() =>
            document.Archive()).Code);

        AddVersion(document);
        document.SubmitForReview(Now);
        Assert.Equal("documents.document.not_approved", Assert.Throws<DomainException>(() =>
            document.Archive()).Code);

        document.Approve(Now.AddHours(1), null);
        document.Archive();

        Assert.Equal(DocumentStatus.Archived, document.Status);
        Assert.Equal("documents.document.archived", Assert.Throws<DomainException>(() =>
            document.Archive()).Code);
    }

    // ----- versions ------------------------------------------------------

    [Fact]
    public void Document_add_version_numbers_revisions_and_normalises_metadata()
    {
        var document = NewDocument();
        var first = document.AddVersion(" folder/plan.md ", "TEXT/Markdown",
            Encoding.UTF8.GetBytes("hello"), " First revision. ", " Sarah Mwakalinga ",
            Now);
        var second = AddVersion(document, content: "hello again", fileName: "plan-v2.md",
            uploadedBy: " ", now: Now.AddDays(1));

        Assert.Equal(1, first.VersionNumber);
        Assert.Equal("plan.md", first.FileName);
        Assert.Equal("text/markdown", first.ContentType);
        Assert.Equal(5, first.SizeBytes);
        Assert.Equal("First revision.", first.Notes);
        Assert.Equal("Sarah Mwakalinga", first.UploadedBy);
        Assert.Equal(Now, first.UploadedAt);
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("hello"))).ToLowerInvariant(),
            first.Checksum);
        Assert.Equal(2, second.VersionNumber);
        Assert.Equal("System", second.UploadedBy);
        Assert.Equal(2, document.Versions.Count);
    }

    [Fact]
    public void Document_add_version_rejects_invalid_files()
    {
        var document = NewDocument();
        var valid = Encoding.UTF8.GetBytes("hello");

        Assert.Equal("documents.version.file_name", Assert.Throws<DomainException>(() =>
            document.AddVersion(" ", "text/markdown", valid, null, "Owner", Now)).Code);
        Assert.Equal("documents.version.file_name", Assert.Throws<DomainException>(() =>
            document.AddVersion(new string('a', DocumentVersion.MaxFileNameLength + 1) + ".md",
                "text/markdown", valid, null, "Owner", Now)).Code);
        Assert.Equal("documents.version.content_type", Assert.Throws<DomainException>(() =>
            document.AddVersion("plan.md", " ", valid, null, "Owner", Now)).Code);
        Assert.Equal("documents.version.content", Assert.Throws<DomainException>(() =>
            document.AddVersion("plan.md", "text/markdown", [], null, "Owner", Now)).Code);
        Assert.Equal("documents.version.too_large", Assert.Throws<DomainException>(() =>
            document.AddVersion("plan.md", "text/markdown",
                new byte[DocumentVersion.MaxSizeBytes + 1], null, "Owner", Now)).Code);
        Assert.Equal("documents.version.notes", Assert.Throws<DomainException>(() =>
            document.AddVersion("plan.md", "text/markdown", valid,
                new string('a', DocumentVersion.MaxNotesLength + 1), "Owner", Now)).Code);
    }

    [Fact]
    public void Document_add_version_returns_approved_documents_to_draft()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);
        document.Approve(Now.AddHours(1), "Approved by legal.");

        AddVersion(document, content: "revision two", fileName: "plan-v2.md",
            notes: "Rates refreshed.", now: Now.AddDays(2));

        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Null(document.SubmittedAt);
        Assert.Null(document.DecidedAt);
        Assert.Null(document.DecisionNote);
        Assert.Equal(2, document.Versions.Count);
    }

    [Fact]
    public void Document_add_version_returns_in_review_documents_to_draft()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);

        AddVersion(document, content: "revision two", fileName: "plan-v2.md", now: Now.AddHours(3));

        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Null(document.SubmittedAt);
        Assert.Equal(2, document.Versions.Count);
    }

    [Fact]
    public void Archived_documents_cannot_receive_new_versions()
    {
        var document = NewDocument();
        AddVersion(document);
        document.SubmitForReview(Now);
        document.Approve(Now.AddHours(1), null);
        document.Archive();

        Assert.Equal("documents.document.archived", Assert.Throws<DomainException>(() =>
            AddVersion(document, content: "late revision", fileName: "plan-v2.md")).Code);
        Assert.Single(document.Versions);
    }
}
