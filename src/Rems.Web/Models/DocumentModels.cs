namespace Rems.Web.Models;

public sealed record DocumentChartPointDto(string Label, decimal Value);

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

public sealed record DocumentDashboardDto(
    int TotalDocuments,
    int Draft,
    int InReview,
    int Approved,
    int Archived,
    int TotalVersions,
    int RetentionDue,
    DateOnly AsOf,
    IReadOnlyList<DocumentChartPointDto> DocumentsByCategory,
    IReadOnlyList<DocumentChartPointDto> VersionsByMonth,
    IReadOnlyList<DocumentListItemDto> RecentDocuments,
    IReadOnlyList<DocumentListItemDto> RetentionWatch);
