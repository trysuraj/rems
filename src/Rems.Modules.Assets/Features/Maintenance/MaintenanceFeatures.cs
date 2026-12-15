using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Assets.Features.Assets;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Assets.Features.Maintenance;

public sealed record MaintenanceItemDto(
    Guid Id,
    Guid AssetId,
    string AssetNumber,
    string AssetName,
    string Description,
    string Type,
    string Status,
    DateOnly ScheduledDate,
    string? Vendor,
    decimal Cost);

public sealed record ListMaintenanceQuery(
    string? Search,
    MaintenanceStatus? Status,
    PageRequest Page) : IQuery<PagedResult<MaintenanceItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.read";
}

internal sealed class ListMaintenanceHandler(IApplicationDbContext db)
    : IQueryHandler<ListMaintenanceQuery, PagedResult<MaintenanceItemDto>>
{
    public async Task<PagedResult<MaintenanceItemDto>> Handle(
        ListMaintenanceQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<MaintenanceRecord>().AsNoTracking().Include(m => m.Asset)
            .AsQueryable();

        if (request.Status.HasValue) query = query.Where(m => m.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(m => m.Description.Contains(term)
                || (m.Vendor != null && m.Vendor.Contains(term))
                || (m.Asset != null && (m.Asset.Number.Contains(term) || m.Asset.Name.Contains(term))));
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderBy(m => m.Status == MaintenanceStatus.Completed || m.Status == MaintenanceStatus.Cancelled)
            .ThenBy(m => m.ScheduledDate)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<MaintenanceItemDto>(
            records.Select(m => new MaintenanceItemDto(
                m.Id,
                m.AssetId,
                m.Asset?.Number ?? string.Empty,
                m.Asset?.Name ?? string.Empty,
                m.Description,
                m.Type.ToString(),
                m.Status.ToString(),
                m.ScheduledDate,
                m.Vendor,
                m.Cost)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

internal static class MaintenanceLoader
{
    public static async Task<Asset> LoadAsync(
        IApplicationDbContext db,
        Guid assetId,
        CancellationToken cancellationToken) =>
        await db.Set<Asset>()
            .Include(a => a.Maintenance)
            .FirstOrDefaultAsync(a => a.Id == assetId, cancellationToken)
        ?? throw new NotFoundException("Asset", assetId);

    public static MaintenanceRecord Find(Asset asset, Guid recordId) =>
        asset.Maintenance.FirstOrDefault(m => m.Id == recordId)
        ?? throw new NotFoundException("Maintenance record", recordId);
}

public sealed record ScheduleMaintenanceCommand(
    Guid AssetId,
    string Description,
    MaintenanceType Type,
    DateOnly ScheduledDate,
    string? Vendor,
    decimal EstimatedCost,
    string? Notes) : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.create";
}

internal sealed class ScheduleMaintenanceValidator : AbstractValidator<ScheduleMaintenanceCommand>
{
    public ScheduleMaintenanceValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ScheduledDate).NotEmpty();
        RuleFor(x => x.Vendor).MaximumLength(160);
        RuleFor(x => x.EstimatedCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class ScheduleMaintenanceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ScheduleMaintenanceCommand, AssetDto>
{
    public async Task<AssetDto> Handle(
        ScheduleMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        var asset = await MaintenanceLoader.LoadAsync(db, request.AssetId, cancellationToken);
        asset.ScheduleMaintenance(request.Description, request.Type, request.ScheduledDate,
            request.Vendor, request.EstimatedCost, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record UpdateMaintenanceCommand(
    Guid AssetId,
    Guid RecordId,
    string Description,
    MaintenanceType Type,
    DateOnly ScheduledDate,
    string? Vendor,
    decimal EstimatedCost,
    string? Notes) : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.update";
}

internal sealed class UpdateMaintenanceValidator : AbstractValidator<UpdateMaintenanceCommand>
{
    public UpdateMaintenanceValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ScheduledDate).NotEmpty();
        RuleFor(x => x.Vendor).MaximumLength(160);
        RuleFor(x => x.EstimatedCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateMaintenanceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateMaintenanceCommand, AssetDto>
{
    public async Task<AssetDto> Handle(
        UpdateMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        var asset = await MaintenanceLoader.LoadAsync(db, request.AssetId, cancellationToken);
        var record = MaintenanceLoader.Find(asset, request.RecordId);
        record.Update(request.Description, request.Type, request.ScheduledDate, request.Vendor,
            request.EstimatedCost, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record StartMaintenanceCommand(Guid AssetId, Guid RecordId)
    : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.start";
}

internal sealed class StartMaintenanceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<StartMaintenanceCommand, AssetDto>
{
    public async Task<AssetDto> Handle(
        StartMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        var asset = await MaintenanceLoader.LoadAsync(db, request.AssetId, cancellationToken);
        asset.StartMaintenance(request.RecordId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record CompleteMaintenanceCommand(
    Guid AssetId,
    Guid RecordId,
    DateOnly CompletedOn,
    decimal Cost,
    string? Vendor,
    string? Notes) : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.complete";
}

internal sealed class CompleteMaintenanceValidator : AbstractValidator<CompleteMaintenanceCommand>
{
    public CompleteMaintenanceValidator()
    {
        RuleFor(x => x.CompletedOn).NotEmpty();
        RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Vendor).MaximumLength(160);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CompleteMaintenanceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteMaintenanceCommand, AssetDto>
{
    public async Task<AssetDto> Handle(
        CompleteMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        var asset = await MaintenanceLoader.LoadAsync(db, request.AssetId, cancellationToken);
        asset.CompleteMaintenance(request.RecordId, request.CompletedOn, request.Cost,
            request.Vendor, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record CancelMaintenanceCommand(Guid AssetId, Guid RecordId)
    : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.maintenance.cancel";
}

internal sealed class CancelMaintenanceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelMaintenanceCommand, AssetDto>
{
    public async Task<AssetDto> Handle(
        CancelMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        var asset = await MaintenanceLoader.LoadAsync(db, request.AssetId, cancellationToken);
        asset.CancelMaintenance(request.RecordId);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}
