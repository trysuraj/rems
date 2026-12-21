using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Evaluation;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Reports.Features.Kpis;

public sealed record KpiDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Description,
    string Metric,
    string MetricName,
    string Unit,
    string Source,
    string Direction,
    decimal? TargetValue,
    decimal? CurrentValue,
    string Health,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ReportMetricOptionDto(
    string Code,
    string Name,
    string Unit,
    string Source,
    string Description);

public sealed record KpiCatalogDto(
    IReadOnlyList<string> Categories,
    IReadOnlyList<ReportMetricOptionDto> Metrics,
    IReadOnlyList<string> Directions);

internal static class KpiProjection
{
    public static KpiDto Detail(KpiDefinition kpi, decimal? currentValue)
    {
        var metric = MetricCatalog.Find(kpi.Metric);
        return new KpiDto(
            kpi.Id,
            kpi.Number,
            kpi.Name,
            kpi.Category,
            kpi.Description,
            kpi.Metric,
            metric?.Name ?? kpi.Metric,
            metric?.Unit ?? MetricUnits.Number,
            metric?.Source ?? string.Empty,
            kpi.Direction.ToString(),
            kpi.TargetValue,
            currentValue,
            kpi.Health(currentValue),
            kpi.Status.ToString(),
            kpi.ArchivedAt,
            kpi.CreatedAt,
            kpi.ModifiedAt);
    }

    public static async Task<KpiDto> DetailAsync(
        KpiDefinition kpi,
        ReportQueryRunner runner,
        CancellationToken cancellationToken)
    {
        var current = await runner.EvaluateMetricAsync(kpi.Metric, cancellationToken);
        return Detail(kpi, current);
    }
}

internal static class KpiLoader
{
    public static async Task<KpiDefinition> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<KpiDefinition>()
            .FirstOrDefaultAsync(k => k.Id == id, cancellationToken)
        ?? throw new NotFoundException("KPI", id);
}

internal static class ReportNumbers
{
    public static async Task<string> NextKpiAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"KPI-{clock.Today.Year:0000}-";
        var last = await db.Set<KpiDefinition>()
            .IgnoreQueryFilters()
            .Where(k => k.Number.StartsWith(prefix))
            .OrderByDescending(k => k.Number)
            .Select(k => k.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextViewAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"RPT-{clock.Today.Year:0000}-";
        var last = await db.Set<SavedReportView>()
            .IgnoreQueryFilters()
            .Where(v => v.Number.StartsWith(prefix))
            .OrderByDescending(v => v.Number)
            .Select(v => v.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextScheduleAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"EXP-{clock.Today.Year:0000}-";
        var last = await db.Set<ReportSchedule>()
            .IgnoreQueryFilters()
            .Where(s => s.Number.StartsWith(prefix))
            .OrderByDescending(s => s.Number)
            .Select(s => s.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListKpisQuery(
    string? Search,
    string? Category,
    KpiStatus? Status,
    PageRequest Page) : IQuery<PagedResult<KpiDto>>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.read";
}

internal sealed class ListKpisHandler(IApplicationDbContext db, ReportQueryRunner runner)
    : IQueryHandler<ListKpisQuery, PagedResult<KpiDto>>
{
    public async Task<PagedResult<KpiDto>> Handle(
        ListKpisQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<KpiDefinition>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue) query = query.Where(k => k.Status == request.Status.Value);
        var category = KpiCategories.Normalize(request.Category);
        if (category is not null) query = query.Where(k => k.Category == category);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(k => k.Number.Contains(term)
                || k.Name.Contains(term)
                || k.Category.Contains(term)
                || k.Metric.Contains(term)
                || (k.Description != null && k.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var kpis = await query
            .OrderBy(k => k.Status == KpiStatus.Archived ? 1 : 0)
            .ThenBy(k => k.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var values = await runner.EvaluateMetricsAsync(kpis.Select(k => k.Metric), cancellationToken);
        return new PagedResult<KpiDto>(
            kpis.Select(k => KpiProjection.Detail(k,
                values.TryGetValue(k.Metric, out var current) ? current : null)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetKpiCatalogQuery : IQuery<KpiCatalogDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.read";
}

internal sealed class GetKpiCatalogHandler : IQueryHandler<GetKpiCatalogQuery, KpiCatalogDto>
{
    public Task<KpiCatalogDto> Handle(GetKpiCatalogQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new KpiCatalogDto(
            KpiCategories.All,
            MetricCatalog.All
                .Select(m => new ReportMetricOptionDto(m.Code, m.Name, m.Unit, m.Source, m.Description))
                .ToArray(),
            Enum.GetNames<TargetDirection>()));
}

public sealed record GetKpiQuery(Guid Id) : IQuery<KpiDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.read";
}

internal sealed class GetKpiHandler(IApplicationDbContext db, ReportQueryRunner runner)
    : IQueryHandler<GetKpiQuery, KpiDto>
{
    public async Task<KpiDto> Handle(GetKpiQuery request, CancellationToken cancellationToken)
    {
        var kpi = await db.Set<KpiDefinition>().AsNoTracking()
            .FirstOrDefaultAsync(k => k.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("KPI", request.Id);
        return await KpiProjection.DetailAsync(kpi, runner, cancellationToken);
    }
}

public sealed record CreateKpiCommand(
    string Name,
    string? Category,
    string? Description,
    string Metric,
    TargetDirection Direction,
    decimal? TargetValue) : ICommand<KpiDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.create";
}

internal sealed class CreateKpiValidator : AbstractValidator<CreateKpiCommand>
{
    public CreateKpiValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(KpiDefinition.MaxNameLength);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(KpiDefinition.MaxCategoryLength);
        RuleFor(x => x.Description).MaximumLength(KpiDefinition.MaxDescriptionLength);
        RuleFor(x => x.Metric).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.TargetValue).GreaterThanOrEqualTo(0).When(x => x.TargetValue.HasValue);
    }
}

internal sealed class CreateKpiHandler(IApplicationDbContext db, IClock clock, ReportQueryRunner runner)
    : ICommandHandler<CreateKpiCommand, KpiDto>
{
    public async Task<KpiDto> Handle(CreateKpiCommand request, CancellationToken cancellationToken)
    {
        var number = await ReportNumbers.NextKpiAsync(db, clock, cancellationToken);
        var kpi = KpiDefinition.Create(number, request.Name, request.Category ?? string.Empty,
            request.Description, request.Metric, request.Direction, request.TargetValue);
        db.Set<KpiDefinition>().Add(kpi);
        await db.SaveChangesAsync(cancellationToken);

        return await KpiProjection.DetailAsync(kpi, runner, cancellationToken);
    }
}

public sealed record UpdateKpiCommand(
    Guid Id,
    string Name,
    string? Category,
    string? Description,
    string Metric,
    TargetDirection Direction,
    decimal? TargetValue) : ICommand<KpiDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.update";
}

internal sealed class UpdateKpiValidator : AbstractValidator<UpdateKpiCommand>
{
    public UpdateKpiValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(KpiDefinition.MaxNameLength);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(KpiDefinition.MaxCategoryLength);
        RuleFor(x => x.Description).MaximumLength(KpiDefinition.MaxDescriptionLength);
        RuleFor(x => x.Metric).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.TargetValue).GreaterThanOrEqualTo(0).When(x => x.TargetValue.HasValue);
    }
}

internal sealed class UpdateKpiHandler(IApplicationDbContext db, ReportQueryRunner runner)
    : ICommandHandler<UpdateKpiCommand, KpiDto>
{
    public async Task<KpiDto> Handle(UpdateKpiCommand request, CancellationToken cancellationToken)
    {
        var kpi = await KpiLoader.LoadAsync(db, request.Id, cancellationToken);
        kpi.Update(request.Name, request.Category ?? string.Empty, request.Description,
            request.Metric, request.Direction, request.TargetValue);
        await db.SaveChangesAsync(cancellationToken);

        return await KpiProjection.DetailAsync(kpi, runner, cancellationToken);
    }
}

public sealed record ArchiveKpiCommand(Guid Id) : ICommand<KpiDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.archive";
}

internal sealed class ArchiveKpiHandler(IApplicationDbContext db, IClock clock, ReportQueryRunner runner)
    : ICommandHandler<ArchiveKpiCommand, KpiDto>
{
    public async Task<KpiDto> Handle(ArchiveKpiCommand request, CancellationToken cancellationToken)
    {
        var kpi = await KpiLoader.LoadAsync(db, request.Id, cancellationToken);
        kpi.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return await KpiProjection.DetailAsync(kpi, runner, cancellationToken);
    }
}

public sealed record ReactivateKpiCommand(Guid Id) : ICommand<KpiDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.kpis.reactivate";
}

internal sealed class ReactivateKpiHandler(IApplicationDbContext db, ReportQueryRunner runner)
    : ICommandHandler<ReactivateKpiCommand, KpiDto>
{
    public async Task<KpiDto> Handle(ReactivateKpiCommand request, CancellationToken cancellationToken)
    {
        var kpi = await KpiLoader.LoadAsync(db, request.Id, cancellationToken);
        kpi.Reactivate();
        await db.SaveChangesAsync(cancellationToken);

        return await KpiProjection.DetailAsync(kpi, runner, cancellationToken);
    }
}
