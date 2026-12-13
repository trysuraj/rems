using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory.Features.Items;

public sealed record ItemStoreBalanceDto(Guid StoreId, string StoreName, decimal OnHand);

public sealed record ItemDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string Unit,
    decimal ReorderLevel,
    decimal UnitCost,
    string Status,
    string? Notes,
    decimal OnHand,
    decimal StockValue,
    bool IsLow,
    IReadOnlyList<ItemStoreBalanceDto> StoreBalances,
    DateTimeOffset? CreatedAt);

public sealed record ItemListItemDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string Unit,
    decimal UnitCost,
    decimal ReorderLevel,
    string Status,
    decimal OnHand,
    decimal StockValue,
    bool IsLow);

public sealed record ItemOptionDto(Guid Id, string Code, string Name, string Unit, decimal UnitCost, string Status);

internal static class ItemMappings
{
    public static bool IsLowStock(decimal onHand, decimal reorderLevel) =>
        reorderLevel > 0 && onHand <= reorderLevel;
}

public sealed record ListItemsQuery(
    string? Search,
    ItemCategory? Category,
    ItemStatus? Status,
    bool LowStock,
    PageRequest Page) : IQuery<PagedResult<ItemListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.items.read";
}

internal sealed class ListItemsHandler(IApplicationDbContext db)
    : IQueryHandler<ListItemsQuery, PagedResult<ItemListItemDto>>
{
    public async Task<PagedResult<ItemListItemDto>> Handle(
        ListItemsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<InventoryItem>().AsNoTracking();

        if (request.Category.HasValue) query = query.Where(i => i.Category == request.Category.Value);
        if (request.Status.HasValue) query = query.Where(i => i.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(i => i.Code.Contains(term) || i.Name.Contains(term));
        }

        if (request.LowStock)
        {
            var all = await query.ToListAsync(cancellationToken);
            var balances = await StockBalances.ForItemsAsync(db, all.Select(i => i.Id).ToArray(), cancellationToken);
            var low = all
                .Where(i => ItemMappings.IsLowStock(
                    balances.TryGetValue(i.Id, out var onHand) ? onHand : 0m, i.ReorderLevel))
                .OrderBy(i => i.Name)
                .ToArray();

            return new PagedResult<ItemListItemDto>(
                low.Skip(page.Skip).Take(page.SafePageSize).Select(i =>
                {
                    var onHand = balances.TryGetValue(i.Id, out var qty) ? qty : 0m;
                    return ToListItem(i, onHand);
                }).ToArray(),
                page.SafePage,
                page.SafePageSize,
                low.Length);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(i => i.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var pageBalances = await StockBalances.ForItemsAsync(db, items.Select(i => i.Id).ToArray(), cancellationToken);

        return new PagedResult<ItemListItemDto>(
            items.Select(i =>
            {
                var onHand = pageBalances.TryGetValue(i.Id, out var qty) ? qty : 0m;
                return ToListItem(i, onHand);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }

    private static ItemListItemDto ToListItem(InventoryItem item, decimal onHand) => new(
        item.Id,
        item.Code,
        item.Name,
        item.Category.ToString(),
        item.Unit.ToString(),
        item.UnitCost,
        item.ReorderLevel,
        item.Status.ToString(),
        onHand,
        InventoryItem.Round(onHand * item.UnitCost),
        ItemMappings.IsLowStock(onHand, item.ReorderLevel));
}

public sealed record GetItemQuery(Guid Id) : IQuery<ItemDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.items.read";
}

internal sealed class GetItemHandler(IApplicationDbContext db)
    : IQueryHandler<GetItemQuery, ItemDto>
{
    public async Task<ItemDto> Handle(GetItemQuery request, CancellationToken cancellationToken)
    {
        var item = await db.Set<InventoryItem>().AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Inventory item", request.Id);

        var balances = await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.ItemId == item.Id)
            .GroupBy(m => m.StoreId)
            .Select(g => new { StoreId = g.Key, OnHand = g.Sum(x => x.Quantity) })
            .ToListAsync(cancellationToken);

        var storeIds = balances.Select(b => b.StoreId).ToArray();
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var storeBalances = balances
            .Select(b => new ItemStoreBalanceDto(
                b.StoreId,
                stores.TryGetValue(b.StoreId, out var name) ? name : "—",
                InventoryItem.Round(b.OnHand)))
            .OrderBy(b => b.StoreName)
            .ToArray();

        var onHand = InventoryItem.Round(balances.Sum(b => b.OnHand));

        return new ItemDto(
            item.Id,
            item.Code,
            item.Name,
            item.Category.ToString(),
            item.Unit.ToString(),
            item.ReorderLevel,
            item.UnitCost,
            item.Status.ToString(),
            item.Notes,
            onHand,
            InventoryItem.Round(onHand * item.UnitCost),
            ItemMappings.IsLowStock(onHand, item.ReorderLevel),
            storeBalances,
            item.CreatedAt);
    }
}

public sealed record ItemOptionsQuery(string? Search, Guid? StoreId, int Limit)
    : IQuery<IReadOnlyList<ItemOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.items.read";
}

internal sealed class ItemOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<ItemOptionsQuery, IReadOnlyList<ItemOptionDto>>
{
    public async Task<IReadOnlyList<ItemOptionDto>> Handle(
        ItemOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<InventoryItem>().AsNoTracking()
            .Where(i => i.Status == ItemStatus.Active);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(i => i.Code.Contains(term) || i.Name.Contains(term));
        }

        // StoreId is accepted so the UI can ask for items held by a store; balances are still
        // validated when the movement or transfer is posted.
        _ = request.StoreId;

        return await query
            .OrderBy(i => i.Name)
            .Take(Math.Clamp(request.Limit, 1, 300))
            .Select(i => new ItemOptionDto(
                i.Id, i.Code, i.Name, i.Unit.ToString(), i.UnitCost, i.Status.ToString()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateItemCommand(
    string Name,
    ItemCategory Category,
    ItemUnit Unit,
    decimal ReorderLevel,
    decimal UnitCost,
    string? Notes) : ICommand<ItemDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.items.create";
}

internal sealed class CreateItemValidator : AbstractValidator<CreateItemCommand>
{
    public CreateItemValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateItemHandler(IApplicationDbContext db)
    : ICommandHandler<CreateItemCommand, ItemDto>
{
    public async Task<ItemDto> Handle(CreateItemCommand request, CancellationToken cancellationToken)
    {
        var code = await InventoryNumbers.NextItemAsync(db, cancellationToken);
        var item = InventoryItem.Create(
            code, request.Name, request.Category, request.Unit,
            request.ReorderLevel, request.UnitCost, request.Notes);

        db.Set<InventoryItem>().Add(item);
        await db.SaveChangesAsync(cancellationToken);

        return new ItemDto(
            item.Id,
            item.Code,
            item.Name,
            item.Category.ToString(),
            item.Unit.ToString(),
            item.ReorderLevel,
            item.UnitCost,
            item.Status.ToString(),
            item.Notes,
            0m,
            0m,
            false,
            [],
            item.CreatedAt);
    }
}

public sealed record UpdateItemCommand(
    Guid Id,
    string Name,
    ItemCategory Category,
    ItemUnit Unit,
    decimal ReorderLevel,
    decimal UnitCost,
    ItemStatus Status,
    string? Notes) : ICommand<ItemDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.items.update";
}

internal sealed class UpdateItemValidator : AbstractValidator<UpdateItemCommand>
{
    public UpdateItemValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateItemHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateItemCommand, ItemDto>
{
    public async Task<ItemDto> Handle(UpdateItemCommand request, CancellationToken cancellationToken)
    {
        var item = await db.Set<InventoryItem>().FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Inventory item", request.Id);

        item.Update(
            request.Name, request.Category, request.Unit,
            request.ReorderLevel, request.UnitCost, request.Status, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var onHand = await StockBalances.ForItemAsync(db, item.Id, cancellationToken);

        return new ItemDto(
            item.Id,
            item.Code,
            item.Name,
            item.Category.ToString(),
            item.Unit.ToString(),
            item.ReorderLevel,
            item.UnitCost,
            item.Status.ToString(),
            item.Notes,
            onHand,
            InventoryItem.Round(onHand * item.UnitCost),
            ItemMappings.IsLowStock(onHand, item.ReorderLevel),
            [],
            item.CreatedAt);
    }
}
