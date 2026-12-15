using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Assets.Domain;
using Rems.Modules.Assets.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Assets.Features.Assets;

public sealed record MaintenanceRecordDto(
    Guid Id,
    string Description,
    string Type,
    string Status,
    DateOnly ScheduledDate,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? Vendor,
    decimal Cost,
    string? Notes);

public sealed record AssetDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Location,
    string? Custodian,
    string? SerialNumber,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    string Currency,
    int UsefulLifeYears,
    decimal SalvageValue,
    string Status,
    string? Notes,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? DisposedAt,
    decimal? DisposalProceeds,
    string? DisposalReason,
    decimal AccumulatedDepreciation,
    decimal NetBookValue,
    decimal MonthlyDepreciation,
    DateOnly? NextMaintenanceDate,
    IReadOnlyList<MaintenanceRecordDto> Maintenance);

public sealed record AssetListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string? Location,
    string Status,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    decimal AccumulatedDepreciation,
    decimal NetBookValue,
    int OpenMaintenance,
    DateOnly? NextMaintenanceDate);

internal static class AssetProjection
{
    public static MaintenanceRecordDto Record(MaintenanceRecord record) =>
        new(
            record.Id,
            record.Description,
            record.Type.ToString(),
            record.Status.ToString(),
            record.ScheduledDate,
            record.StartedAt,
            record.CompletedAt,
            record.Vendor,
            record.Cost,
            record.Notes);

    public static AssetDto Detail(Asset asset, DateOnly asOf)
    {
        var records = asset.Maintenance
            .OrderBy(m => m.Status == MaintenanceStatus.Completed || m.Status == MaintenanceStatus.Cancelled)
            .ThenBy(m => m.ScheduledDate)
            .ToArray();
        var (accumulated, netBookValue) = AssetMath.DepreciationAt(asset, asOf);

        return new AssetDto(
            asset.Id,
            asset.Number,
            asset.Name,
            asset.Category.ToString(),
            asset.Location,
            asset.Custodian,
            asset.SerialNumber,
            asset.PurchaseDate,
            asset.PurchaseCost,
            asset.Currency,
            asset.UsefulLifeYears,
            asset.SalvageValue,
            asset.Status.ToString(),
            asset.Notes,
            asset.CreatedAt,
            asset.DisposedAt,
            asset.DisposalProceeds,
            asset.DisposalReason,
            accumulated,
            netBookValue,
            AssetMath.MonthlyDepreciation(asset),
            NextDate(records),
            records.Select(Record).ToArray());
    }

    public static AssetListItemDto ListItem(
        Asset asset,
        IReadOnlyCollection<MaintenanceRecord> records,
        DateOnly asOf)
    {
        var (accumulated, netBookValue) = AssetMath.DepreciationAt(asset, asOf);
        return new AssetListItemDto(
            asset.Id,
            asset.Number,
            asset.Name,
            asset.Category.ToString(),
            asset.Location,
            asset.Status.ToString(),
            asset.PurchaseDate,
            asset.PurchaseCost,
            accumulated,
            netBookValue,
            records.Count(m => m.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress),
            NextDate(records));
    }

    private static DateOnly? NextDate(IEnumerable<MaintenanceRecord> records)
    {
        var dates = records
            .Where(m => m.Status is MaintenanceStatus.Scheduled or MaintenanceStatus.InProgress)
            .Select(m => m.ScheduledDate)
            .ToArray();
        return dates.Length == 0 ? null : dates.Min();
    }
}

public sealed record ListAssetsQuery(
    string? Search,
    AssetCategory? Category,
    AssetStatus? Status,
    PageRequest Page) : IQuery<PagedResult<AssetListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.assets.read";
}

internal sealed class ListAssetsHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<ListAssetsQuery, PagedResult<AssetListItemDto>>
{
    public async Task<PagedResult<AssetListItemDto>> Handle(
        ListAssetsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Asset>().AsNoTracking();

        if (request.Category.HasValue) query = query.Where(a => a.Category == request.Category.Value);
        if (request.Status.HasValue) query = query.Where(a => a.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => a.Number.Contains(term) || a.Name.Contains(term)
                || (a.Location != null && a.Location.Contains(term))
                || (a.Custodian != null && a.Custodian.Contains(term))
                || (a.SerialNumber != null && a.SerialNumber.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var assets = await query
            .OrderBy(a => a.Status == AssetStatus.Disposed)
            .ThenByDescending(a => a.PurchaseDate)
            .ThenBy(a => a.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var ids = assets.Select(a => a.Id).ToArray();
        var records = ids.Length == 0
            ? []
            : await db.Set<MaintenanceRecord>().AsNoTracking()
                .Where(m => ids.Contains(m.AssetId))
                .ToListAsync(cancellationToken);

        var byAsset = records.GroupBy(m => m.AssetId).ToDictionary(g => g.Key, g => g.ToArray());
        var asOf = clock.Today;

        return new PagedResult<AssetListItemDto>(
            assets.Select(a =>
            {
                byAsset.TryGetValue(a.Id, out var assetRecords);
                return AssetProjection.ListItem(a, assetRecords ?? [], asOf);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetAssetQuery(Guid Id) : IQuery<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.assets.read";
}

internal sealed class GetAssetHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetAssetQuery, AssetDto>
{
    public async Task<AssetDto> Handle(GetAssetQuery request, CancellationToken cancellationToken)
    {
        var asset = await db.Set<Asset>()
            .Include(a => a.Maintenance)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Asset", request.Id);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record CreateAssetCommand(
    string Name,
    AssetCategory Category,
    string? Location,
    string? Custodian,
    string? SerialNumber,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    string Currency,
    int UsefulLifeYears,
    decimal SalvageValue,
    string? Notes) : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.assets.create";
}

internal sealed class CreateAssetValidator : AbstractValidator<CreateAssetCommand>
{
    public CreateAssetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Location).MaximumLength(160);
        RuleFor(x => x.Custodian).MaximumLength(160);
        RuleFor(x => x.SerialNumber).MaximumLength(80);
        RuleFor(x => x.PurchaseDate).NotEmpty();
        RuleFor(x => x.PurchaseCost).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.UsefulLifeYears).InclusiveBetween(1, 80);
        RuleFor(x => x.SalvageValue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateAssetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateAssetCommand, AssetDto>
{
    public async Task<AssetDto> Handle(CreateAssetCommand request, CancellationToken cancellationToken)
    {
        var number = await AssetNumbers.NextAssetAsync(db, request.PurchaseDate.Year, cancellationToken);
        var asset = Asset.Create(number, request.Name, request.Category, request.Location,
            request.Custodian, request.SerialNumber, request.PurchaseDate, request.PurchaseCost,
            request.Currency, request.UsefulLifeYears, request.SalvageValue, request.Notes);

        db.Set<Asset>().Add(asset);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record UpdateAssetCommand(
    Guid Id,
    string Name,
    AssetCategory Category,
    string? Location,
    string? Custodian,
    string? SerialNumber,
    DateOnly PurchaseDate,
    decimal PurchaseCost,
    string Currency,
    int UsefulLifeYears,
    decimal SalvageValue,
    string? Notes) : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.assets.update";
}

internal sealed class UpdateAssetValidator : AbstractValidator<UpdateAssetCommand>
{
    public UpdateAssetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Location).MaximumLength(160);
        RuleFor(x => x.Custodian).MaximumLength(160);
        RuleFor(x => x.SerialNumber).MaximumLength(80);
        RuleFor(x => x.PurchaseDate).NotEmpty();
        RuleFor(x => x.PurchaseCost).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.UsefulLifeYears).InclusiveBetween(1, 80);
        RuleFor(x => x.SalvageValue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateAssetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateAssetCommand, AssetDto>
{
    public async Task<AssetDto> Handle(UpdateAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await db.Set<Asset>()
            .Include(a => a.Maintenance)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Asset", request.Id);

        asset.Update(request.Name, request.Category, request.Location, request.Custodian,
            request.SerialNumber, request.PurchaseDate, request.PurchaseCost, request.Currency,
            request.UsefulLifeYears, request.SalvageValue, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}

public sealed record DisposeAssetCommand(Guid Id, decimal? Proceeds, string Reason)
    : ICommand<AssetDto>, ISecuredRequest
{
    public string? RequiredModule => "assets";
    public string? RequiredPermission => "assets.assets.dispose";
}

internal sealed class DisposeAssetValidator : AbstractValidator<DisposeAssetCommand>
{
    public DisposeAssetValidator()
    {
        RuleFor(x => x.Proceeds).GreaterThanOrEqualTo(0).When(x => x.Proceeds.HasValue);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

internal sealed class DisposeAssetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<DisposeAssetCommand, AssetDto>
{
    public async Task<AssetDto> Handle(DisposeAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await db.Set<Asset>()
            .Include(a => a.Maintenance)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Asset", request.Id);

        asset.Dispose(request.Proceeds, request.Reason, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return AssetProjection.Detail(asset, clock.Today);
    }
}
