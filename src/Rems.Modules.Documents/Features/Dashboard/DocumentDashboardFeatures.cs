using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Documents.Domain;
using Rems.Modules.Documents.Features.Documents;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Documents.Features.Dashboard;

public sealed record DocumentChartPointDto(string Label, decimal Value);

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

public sealed record GetDocumentDashboardQuery : IQuery<DocumentDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "documents";
    public string? RequiredPermission => "documents.dashboard.read";
}

internal sealed class GetDocumentDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetDocumentDashboardQuery, DocumentDashboardDto>
{
    public async Task<DocumentDashboardDto> Handle(
        GetDocumentDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var documents = await db.Set<Document>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var versions = await db.Set<DocumentVersion>().AsNoTracking()
            .Select(v => new { v.DocumentId, v.UploadedAt })
            .ToListAsync(cancellationToken);

        var stats = versions
            .GroupBy(v => v.DocumentId)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), Latest: g.Max(x => x.UploadedAt)));

        DocumentListItemDto Item(Document document)
        {
            stats.TryGetValue(document.Id, out var info);
            return DocumentProjection.ListItem(document, info.Count, info.Count == 0 ? null : info.Latest);
        }

        var byCategory = documents
            .GroupBy(d => d.Category.ToString())
            .Select(g => new DocumentChartPointDto(g.Key, g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToArray();

        var year = today.Year;
        var monthCounts = versions
            .Where(v => v.UploadedAt.Year == year)
            .GroupBy(v => v.UploadedAt.Month)
            .ToDictionary(g => g.Key, g => g.Count());
        var months = Enumerable.Range(1, 12)
            .Select(month => new DocumentChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                monthCounts.GetValueOrDefault(month)))
            .ToArray();

        var threshold = today.AddDays(90);
        var retentionDue = documents
            .Where(d => d.Status != DocumentStatus.Archived
                && d.RetentionDate is { } date && date <= threshold)
            .OrderBy(d => d.RetentionDate)
            .ToArray();

        var recent = documents
            .OrderByDescending(d => d.ModifiedAt ?? d.CreatedAt)
            .ThenByDescending(d => d.Number)
            .Take(5)
            .ToArray();

        return new DocumentDashboardDto(
            documents.Count,
            documents.Count(d => d.Status == DocumentStatus.Draft),
            documents.Count(d => d.Status == DocumentStatus.InReview),
            documents.Count(d => d.Status == DocumentStatus.Approved),
            documents.Count(d => d.Status == DocumentStatus.Archived),
            versions.Count,
            retentionDue.Length,
            today,
            byCategory,
            months,
            recent.Select(Item).ToArray(),
            retentionDue.Take(5).Select(Item).ToArray());
    }
}
