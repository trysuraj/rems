using Microsoft.EntityFrameworkCore;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Core.Features.Audit;

public sealed record AuditEntryDto(
    long Id,
    DateTimeOffset OccurredAt,
    string? UserEmail,
    string Action,
    string EntityName,
    string? EntityId,
    string? ModuleCode,
    string? ChangedColumns,
    string? IpAddress,
    string? CorrelationId,
    string RowHash);

public sealed record ListAuditQuery(string? Entity, string? Action, string? Module, string? Search, PageRequest Page)
    : IQuery<PagedResult<AuditEntryDto>>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.audit.read";
}

internal sealed class ListAuditHandler(IApplicationDbContext db)
    : IQueryHandler<ListAuditQuery, PagedResult<AuditEntryDto>>
{
    public async Task<PagedResult<AuditEntryDto>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<AuditEntry>().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Entity))
            query = query.Where(a => a.EntityName == request.Entity);

        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(a => a.Action == request.Action);

        if (!string.IsNullOrWhiteSpace(request.Module))
            query = query.Where(a => a.ModuleCode == request.Module);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => (a.UserEmail != null && a.UserEmail.Contains(term)) ||
                                     (a.EntityId != null && a.EntityId.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.Id)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(a => new AuditEntryDto(a.Id, a.OccurredAt, a.UserEmail, a.Action, a.EntityName, a.EntityId,
                a.ModuleCode, a.ChangedColumns, a.IpAddress, a.CorrelationId, a.RowHash))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditEntryDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record AuditVerificationDto(bool IsIntact, long CheckedRows, long? FirstBrokenId, string Message);

public sealed record VerifyAuditQuery : IQuery<AuditVerificationDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.audit.verify";
}

internal sealed class VerifyAuditHandler(IApplicationDbContext db) : IQueryHandler<VerifyAuditQuery, AuditVerificationDto>
{
    public async Task<AuditVerificationDto> Handle(VerifyAuditQuery request, CancellationToken cancellationToken)
    {
        var rows = await db.Set<AuditEntry>().AsNoTracking()
            .OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.PrevHash, a.RowHash })
            .ToListAsync(cancellationToken);

        var previous = "GENESIS";
        foreach (var row in rows)
        {
            if (!string.Equals(row.PrevHash, previous, StringComparison.Ordinal))
            {
                return new AuditVerificationDto(false, rows.Count, row.Id,
                    $"Hash chain broken at audit row {row.Id}.");
            }

            previous = row.RowHash;
        }

        return new AuditVerificationDto(true, rows.Count, null, "Audit hash chain is intact.");
    }
}
