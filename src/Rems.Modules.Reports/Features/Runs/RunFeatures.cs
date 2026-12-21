using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Reports.Features.Runs;

public sealed record ReportRunDto(
    Guid Id,
    Guid ScheduleId,
    string ScheduleNumber,
    string ScheduleName,
    string Dataset,
    string DatasetName,
    string Format,
    string Frequency,
    string Recipients,
    int RowCount,
    DateTimeOffset RunAt,
    string? TriggeredBy,
    DateTimeOffset? CreatedAt);

internal static class RunProjection
{
    public static ReportRunDto Detail(ReportRun run) =>
        new(
            run.Id,
            run.ScheduleId,
            run.ScheduleNumber,
            run.ScheduleName,
            run.Dataset,
            DatasetCatalog.Find(run.Dataset)?.Name ?? run.Dataset,
            run.Format.ToString(),
            run.Frequency.ToString(),
            run.Recipients,
            run.RowCount,
            run.RunAt,
            run.TriggeredBy,
            run.CreatedAt);
}

public sealed record ListReportRunsQuery(
    string? Search,
    Guid? ScheduleId,
    PageRequest Page) : IQuery<PagedResult<ReportRunDto>>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.runs.read";
}

internal sealed class ListReportRunsHandler(IApplicationDbContext db)
    : IQueryHandler<ListReportRunsQuery, PagedResult<ReportRunDto>>
{
    public async Task<PagedResult<ReportRunDto>> Handle(
        ListReportRunsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<ReportRun>().AsNoTracking().AsQueryable();

        if (request.ScheduleId.HasValue) query = query.Where(r => r.ScheduleId == request.ScheduleId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(r => r.ScheduleNumber.Contains(term)
                || r.ScheduleName.Contains(term)
                || r.Dataset.Contains(term)
                || r.Recipients.Contains(term)
                || (r.TriggeredBy != null && r.TriggeredBy.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var runs = await query
            .OrderByDescending(r => r.RunAt)
            .ThenByDescending(r => r.ScheduleNumber)
            .ThenByDescending(r => r.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ReportRunDto>(
            runs.Select(RunProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetReportRunQuery(Guid Id) : IQuery<ReportRunDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.runs.read";
}

internal sealed class GetReportRunHandler(IApplicationDbContext db)
    : IQueryHandler<GetReportRunQuery, ReportRunDto>
{
    public async Task<ReportRunDto> Handle(GetReportRunQuery request, CancellationToken cancellationToken)
    {
        var run = await db.Set<ReportRun>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Report run", request.Id);
        return RunProjection.Detail(run);
    }
}
