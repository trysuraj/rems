using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory.Features.Stores;

public sealed record StoreDto(
    Guid Id,
    string Number,
    string Name,
    string Kind,
    string Status,
    string? Location,
    string? Notes,
    int ItemCount,
    decimal OnHand,
    decimal StockValue,
    DateTimeOffset? CreatedAt);

public sealed record StoreListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Kind,
    string Status,
    string? Location,
    int ItemCount,
    decimal OnHand,
    decimal StockValue);

public sealed record StoreOptionDto(Guid Id, string Number, string Name, string Status);

internal static class StoreMappings
{
    public static async Task<(int ItemCount, decimal OnHand, decimal StockValue)> AggregateAsync(
        IApplicationDbContext db,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        var movements = await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.StoreId == storeId)
            .GroupBy(m => m.ItemId)
            .Select(g => new { ItemId = g.Key, OnHand = g.Sum(x => x.Quantity) })
            .ToListAsync(cancellationToken);

        if (movements.Count == 0) return (0, 0m, 0m);

        var itemIds = movements.Select(m => m.ItemId).ToArray();
        var costs = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.UnitCost, cancellationToken);

        var onHand = InventoryItem.Round(movements.Sum(m => m.OnHand));
        var value = InventoryItem.Round(movements.Sum(m =>
            m.OnHand * (costs.TryGetValue(m.ItemId, out var cost) ? cost : 0m)));

        return (movements.Count, onHand, value);
    }
}

public sealed record ListStoresQuery(
    string? Search,
    StoreStatus? Status,
    StoreKind? Kind,
    PageRequest Page) : IQuery<PagedResult<StoreListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.stores.read";
}

internal sealed class ListStoresHandler(IApplicationDbContext db)
    : IQueryHandler<ListStoresQuery, PagedResult<StoreListItemDto>>
{
    public async Task<PagedResult<StoreListItemDto>> Handle(
        ListStoresQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Store>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(s => s.Status == request.Status.Value);
        if (request.Kind.HasValue) query = query.Where(s => s.Kind == request.Kind.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s => s.Number.Contains(term) || s.Name.Contains(term)
                || (s.Location != null && s.Location.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var stores = await query
            .OrderBy(s => s.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var storeIds = stores.Select(s => s.Id).ToArray();
        var movementRows = await db.Set<StockMovement>().AsNoTracking()
            .Where(m => storeIds.Contains(m.StoreId))
            .GroupBy(m => new { m.StoreId, m.ItemId })
            .Select(g => new { g.Key.StoreId, g.Key.ItemId, OnHand = g.Sum(x => x.Quantity) })
            .ToListAsync(cancellationToken);

        var itemIds = movementRows.Select(r => r.ItemId).Distinct().ToArray();
        var costs = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.UnitCost, cancellationToken);

        var grouped = movementRows.GroupBy(r => r.StoreId)
            .ToDictionary(g => g.Key, g =>
            {
                var rows = g.ToArray();
                var onHand = InventoryItem.Round(rows.Sum(r => r.OnHand));
                var value = InventoryItem.Round(rows.Sum(r =>
                    r.OnHand * (costs.TryGetValue(r.ItemId, out var cost) ? cost : 0m)));
                return (ItemCount: rows.Select(r => r.ItemId).Distinct().Count(), OnHand: onHand, StockValue: value);
            });

        return new PagedResult<StoreListItemDto>(
            stores.Select(s =>
            {
                grouped.TryGetValue(s.Id, out var aggregate);
                return new StoreListItemDto(
                    s.Id,
                    s.Number,
                    s.Name,
                    s.Kind.ToString(),
                    s.Status.ToString(),
                    s.Location,
                    aggregate.ItemCount,
                    aggregate.OnHand,
                    aggregate.StockValue);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetStoreQuery(Guid Id) : IQuery<StoreDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.stores.read";
}

internal sealed class GetStoreHandler(IApplicationDbContext db)
    : IQueryHandler<GetStoreQuery, StoreDto>
{
    public async Task<StoreDto> Handle(GetStoreQuery request, CancellationToken cancellationToken)
    {
        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Store", request.Id);

        var aggregate = await StoreMappings.AggregateAsync(db, store.Id, cancellationToken);

        return new StoreDto(
            store.Id,
            store.Number,
            store.Name,
            store.Kind.ToString(),
            store.Status.ToString(),
            store.Location,
            store.Notes,
            aggregate.ItemCount,
            aggregate.OnHand,
            aggregate.StockValue,
            store.CreatedAt);
    }
}

public sealed record StoreOptionsQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<StoreOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.stores.read";
}

internal sealed class StoreOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<StoreOptionsQuery, IReadOnlyList<StoreOptionDto>>
{
    public async Task<IReadOnlyList<StoreOptionDto>> Handle(
        StoreOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<Store>().AsNoTracking().Where(s => s.Status == StoreStatus.Active);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s => s.Number.Contains(term) || s.Name.Contains(term));
        }

        return await query
            .OrderBy(s => s.Name)
            .Take(Math.Clamp(request.Limit, 1, 200))
            .Select(s => new StoreOptionDto(s.Id, s.Number, s.Name, s.Status.ToString()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateStoreCommand(
    string Name,
    StoreKind Kind,
    string? Location,
    string? Notes) : ICommand<StoreDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.stores.create";
}

internal sealed class CreateStoreValidator : AbstractValidator<CreateStoreCommand>
{
    public CreateStoreValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Location).MaximumLength(300);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateStoreHandler(IApplicationDbContext db)
    : ICommandHandler<CreateStoreCommand, StoreDto>
{
    public async Task<StoreDto> Handle(CreateStoreCommand request, CancellationToken cancellationToken)
    {
        var number = await InventoryNumbers.NextStoreAsync(db, cancellationToken);
        var store = Store.Create(number, request.Name, request.Kind, request.Location, request.Notes);

        db.Set<Store>().Add(store);
        await db.SaveChangesAsync(cancellationToken);

        return new StoreDto(
            store.Id,
            store.Number,
            store.Name,
            store.Kind.ToString(),
            store.Status.ToString(),
            store.Location,
            store.Notes,
            0,
            0m,
            0m,
            store.CreatedAt);
    }
}

public sealed record UpdateStoreCommand(
    Guid Id,
    string Name,
    StoreKind Kind,
    StoreStatus Status,
    string? Location,
    string? Notes) : ICommand<StoreDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.stores.update";
}

internal sealed class UpdateStoreValidator : AbstractValidator<UpdateStoreCommand>
{
    public UpdateStoreValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Location).MaximumLength(300);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateStoreHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateStoreCommand, StoreDto>
{
    public async Task<StoreDto> Handle(UpdateStoreCommand request, CancellationToken cancellationToken)
    {
        var store = await db.Set<Store>().FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Store", request.Id);

        store.Update(request.Name, request.Kind, request.Status, request.Location, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var aggregate = await StoreMappings.AggregateAsync(db, store.Id, cancellationToken);

        return new StoreDto(
            store.Id,
            store.Number,
            store.Name,
            store.Kind.ToString(),
            store.Status.ToString(),
            store.Location,
            store.Notes,
            aggregate.ItemCount,
            aggregate.OnHand,
            aggregate.StockValue,
            store.CreatedAt);
    }
}
