using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Evaluation;
using Rems.Modules.Reports.Features.Export;
using Rems.Modules.Reports.Features.Kpis;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Reports.Features.Views;

public sealed record SavedViewDto(
    Guid Id,
    string Number,
    string Name,
    string? Description,
    string Dataset,
    string DatasetName,
    string Owner,
    bool IsShared,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record ReportDatasetDto(
    string Code,
    string Name,
    string Description,
    string Source,
    IReadOnlyList<ReportDatasetColumnDto> Columns);

internal static class SavedViewProjection
{
    public static SavedViewDto Detail(SavedReportView view) =>
        new(
            view.Id,
            view.Number,
            view.Name,
            view.Description,
            view.Dataset,
            DatasetCatalog.Find(view.Dataset)?.Name ?? view.Dataset,
            view.Owner,
            view.IsShared,
            view.Status.ToString(),
            view.ArchivedAt,
            view.CreatedAt,
            view.ModifiedAt);
}

internal static class SavedViewLoader
{
    public static async Task<SavedReportView> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<SavedReportView>()
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
        ?? throw new NotFoundException("Saved view", id);

    public static async Task<SavedReportView> LoadReadOnlyAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<SavedReportView>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
        ?? throw new NotFoundException("Saved view", id);
}

public sealed record ListReportDatasetsQuery : IQuery<IReadOnlyList<ReportDatasetDto>>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.read";
}

internal sealed class ListReportDatasetsHandler : IQueryHandler<ListReportDatasetsQuery, IReadOnlyList<ReportDatasetDto>>
{
    public Task<IReadOnlyList<ReportDatasetDto>> Handle(
        ListReportDatasetsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ReportDatasetDto> datasets = DatasetCatalog.All
            .Select(d => new ReportDatasetDto(
                d.Code,
                d.Name,
                d.Description,
                d.Source,
                d.Columns.Select(c => new ReportDatasetColumnDto(c.Key, c.Label, c.Type)).ToArray()))
            .ToArray();
        return Task.FromResult(datasets);
    }
}

public sealed record ListSavedViewsQuery(
    string? Search,
    string? Dataset,
    SavedViewStatus? Status,
    PageRequest Page) : IQuery<PagedResult<SavedViewDto>>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.read";
}

internal sealed class ListSavedViewsHandler(IApplicationDbContext db)
    : IQueryHandler<ListSavedViewsQuery, PagedResult<SavedViewDto>>
{
    public async Task<PagedResult<SavedViewDto>> Handle(
        ListSavedViewsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<SavedReportView>().AsNoTracking().AsQueryable();

        var dataset = DatasetCatalog.Normalize(request.Dataset);
        if (dataset is not null) query = query.Where(v => v.Dataset == dataset);
        if (request.Status.HasValue) query = query.Where(v => v.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(v => v.Number.Contains(term)
                || v.Name.Contains(term)
                || v.Dataset.Contains(term)
                || v.Owner.Contains(term)
                || (v.Description != null && v.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var views = await query
            .OrderBy(v => v.Status == SavedViewStatus.Archived ? 1 : 0)
            .ThenBy(v => v.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<SavedViewDto>(
            views.Select(SavedViewProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetSavedViewQuery(Guid Id) : IQuery<SavedViewDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.read";
}

internal sealed class GetSavedViewHandler(IApplicationDbContext db)
    : IQueryHandler<GetSavedViewQuery, SavedViewDto>
{
    public async Task<SavedViewDto> Handle(GetSavedViewQuery request, CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadReadOnlyAsync(db, request.Id, cancellationToken);
        return SavedViewProjection.Detail(view);
    }
}

public sealed record CreateSavedViewCommand(
    string Name,
    string? Description,
    string Dataset,
    string Owner,
    bool IsShared) : ICommand<SavedViewDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.create";
}

internal sealed class CreateSavedViewValidator : AbstractValidator<CreateSavedViewCommand>
{
    public CreateSavedViewValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(SavedReportView.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(SavedReportView.MaxDescriptionLength);
        RuleFor(x => x.Dataset).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Owner).NotEmpty().MaximumLength(SavedReportView.MaxOwnerLength);
    }
}

internal sealed class CreateSavedViewHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateSavedViewCommand, SavedViewDto>
{
    public async Task<SavedViewDto> Handle(CreateSavedViewCommand request, CancellationToken cancellationToken)
    {
        var number = await ReportNumbers.NextViewAsync(db, clock, cancellationToken);
        var view = SavedReportView.Create(number, request.Name, request.Description,
            request.Dataset, request.Owner, request.IsShared);
        db.Set<SavedReportView>().Add(view);
        await db.SaveChangesAsync(cancellationToken);

        return SavedViewProjection.Detail(view);
    }
}

public sealed record UpdateSavedViewCommand(
    Guid Id,
    string Name,
    string? Description,
    string Dataset,
    string Owner,
    bool IsShared) : ICommand<SavedViewDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.update";
}

internal sealed class UpdateSavedViewValidator : AbstractValidator<UpdateSavedViewCommand>
{
    public UpdateSavedViewValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(SavedReportView.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(SavedReportView.MaxDescriptionLength);
        RuleFor(x => x.Dataset).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Owner).NotEmpty().MaximumLength(SavedReportView.MaxOwnerLength);
    }
}

internal sealed class UpdateSavedViewHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateSavedViewCommand, SavedViewDto>
{
    public async Task<SavedViewDto> Handle(UpdateSavedViewCommand request, CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadAsync(db, request.Id, cancellationToken);
        view.Update(request.Name, request.Description, request.Dataset, request.Owner, request.IsShared);
        await db.SaveChangesAsync(cancellationToken);

        return SavedViewProjection.Detail(view);
    }
}

public sealed record ArchiveSavedViewCommand(Guid Id) : ICommand<SavedViewDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.archive";
}

internal sealed class ArchiveSavedViewHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveSavedViewCommand, SavedViewDto>
{
    public async Task<SavedViewDto> Handle(ArchiveSavedViewCommand request, CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadAsync(db, request.Id, cancellationToken);
        view.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return SavedViewProjection.Detail(view);
    }
}

public sealed record RestoreSavedViewCommand(Guid Id) : ICommand<SavedViewDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.restore";
}

internal sealed class RestoreSavedViewHandler(IApplicationDbContext db)
    : ICommandHandler<RestoreSavedViewCommand, SavedViewDto>
{
    public async Task<SavedViewDto> Handle(RestoreSavedViewCommand request, CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadAsync(db, request.Id, cancellationToken);
        view.Restore();
        await db.SaveChangesAsync(cancellationToken);

        return SavedViewProjection.Detail(view);
    }
}

public sealed record GetSavedViewResultQuery(Guid Id) : IQuery<ReportDatasetResultDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.read";
}

internal sealed class GetSavedViewResultHandler(IApplicationDbContext db, ReportQueryRunner runner)
    : IQueryHandler<GetSavedViewResultQuery, ReportDatasetResultDto>
{
    public async Task<ReportDatasetResultDto> Handle(
        GetSavedViewResultQuery request,
        CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadReadOnlyAsync(db, request.Id, cancellationToken);
        return await runner.QueryDatasetAsync(view.Dataset, cancellationToken);
    }
}

public sealed record ExportSavedViewQuery(Guid Id, string? Format) : IQuery<ReportExportFile>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.views.export";
}

internal sealed class ExportSavedViewHandler(
    IApplicationDbContext db,
    IClock clock,
    ReportQueryRunner runner)
    : IQueryHandler<ExportSavedViewQuery, ReportExportFile>
{
    public async Task<ReportExportFile> Handle(
        ExportSavedViewQuery request,
        CancellationToken cancellationToken)
    {
        var view = await SavedViewLoader.LoadReadOnlyAsync(db, request.Id, cancellationToken);
        var format = ParseFormat(request.Format);
        var result = await runner.QueryDatasetAsync(view.Dataset, cancellationToken);
        var baseName = $"{view.Number}-{view.Dataset}-{clock.Today:yyyyMMdd}";
        return ReportExporters.Build(result, format, baseName);
    }

    private static ExportFormat ParseFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return ExportFormat.Csv;
        return format.Trim().ToLowerInvariant() switch
        {
            "csv" => ExportFormat.Csv,
            "excel" or "xlsx" => ExportFormat.Excel,
            _ => throw new DomainException("reports.export.format", "Select a valid export format (csv or excel).")
        };
    }
}
