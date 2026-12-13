using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory.Features.Movements;

public sealed record MovementListItemDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid StoreId,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    string Unit,
    DateOnly Date,
    string? Reference);

public sealed record MovementDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid StoreId,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    string Unit,
    DateOnly Date,
    string? Reference,
    string? Notes,
    DateTimeOffset? CreatedAt);

internal static class MovementMappings
{
    public static MovementDto ToDto(
        StockMovement movement,
        InventoryItem? item,
        Store? store) => new(
        movement.Id,
        movement.Number,
        movement.ItemId,
        item?.Code ?? "—",
        item?.Name ?? "—",
        movement.StoreId,
        store?.Name ?? "—",
        movement.Type.ToString(),
        MovementDirection.Label(movement.Type, movement.Quantity),
        movement.Quantity,
        item?.Unit.ToString() ?? "—",
        movement.Date,
        movement.Reference,
        movement.Notes,
        movement.CreatedAt);
}

public sealed record ListMovementsQuery(
    string? Search,
    MovementType? Type,
    Guid? StoreId,
    Guid? ItemId,
    PageRequest Page) : IQuery<PagedResult<MovementListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.movements.read";
}

internal sealed class ListMovementsHandler(IApplicationDbContext db)
    : IQueryHandler<ListMovementsQuery, PagedResult<MovementListItemDto>>
{
    public async Task<PagedResult<MovementListItemDto>> Handle(
        ListMovementsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<StockMovement>().AsNoTracking();

        if (request.Type.HasValue) query = query.Where(m => m.Type == request.Type.Value);
        if (request.StoreId.HasValue) query = query.Where(m => m.StoreId == request.StoreId.Value);
        if (request.ItemId.HasValue) query = query.Where(m => m.ItemId == request.ItemId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(m => m.Number.Contains(term)
                || (m.Reference != null && m.Reference.Contains(term))
                || db.Set<InventoryItem>().Any(i => i.Id == m.ItemId
                    && (i.Code.Contains(term) || i.Name.Contains(term)))
                || db.Set<Store>().Any(s => s.Id == m.StoreId && s.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var movements = await query
            .OrderByDescending(m => m.Date)
            .ThenByDescending(m => m.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var itemIds = movements.Select(m => m.ItemId).Distinct().ToArray();
        var storeIds = movements.Select(m => m.StoreId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        return new PagedResult<MovementListItemDto>(
            movements.Select(m =>
            {
                items.TryGetValue(m.ItemId, out var item);
                stores.TryGetValue(m.StoreId, out var store);
                return new MovementListItemDto(
                    m.Id,
                    m.Number,
                    m.ItemId,
                    item?.Code ?? "—",
                    item?.Name ?? "—",
                    m.StoreId,
                    store?.Name ?? "—",
                    m.Type.ToString(),
                    MovementDirection.Label(m.Type, m.Quantity),
                    m.Quantity,
                    item?.Unit.ToString() ?? "—",
                    m.Date,
                    m.Reference);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record CreateMovementCommand(
    Guid ItemId,
    Guid StoreId,
    MovementType Type,
    decimal Quantity,
    DateOnly Date,
    string? Reference,
    string? Notes) : ICommand<MovementDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.movements.create";
}

internal sealed class CreateMovementValidator : AbstractValidator<CreateMovementCommand>
{
    public CreateMovementValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Quantity).NotEqual(0);
        RuleFor(x => x.Reference).MaximumLength(120);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateMovementHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateMovementCommand, MovementDto>
{
    public async Task<MovementDto> Handle(CreateMovementCommand request, CancellationToken cancellationToken)
    {
        var item = await db.Set<InventoryItem>().AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken)
            ?? throw new NotFoundException("Inventory item", request.ItemId);
        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.StoreId, cancellationToken)
            ?? throw new NotFoundException("Store", request.StoreId);

        if (item.Status == ItemStatus.Inactive)
            throw new ConflictException("Inactive items cannot be moved.");
        if (store.Status == StoreStatus.Inactive)
            throw new ConflictException("An inactive store cannot receive stock movements.");

        // Inbound types always add; outbound types always subtract. Adjustments keep their sign.
        var signed = request.Type switch
        {
            MovementType.Receipt or MovementType.TransferIn => Math.Abs(request.Quantity),
            MovementType.Issue or MovementType.TransferOut => -Math.Abs(request.Quantity),
            _ => request.Quantity
        };

        if (signed == 0)
            throw new DomainException("movement.quantity.invalid", "A movement quantity cannot be zero.");

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;

        if (signed < 0)
        {
            var available = await StockBalances.ForItemInStoreAsync(db, item.Id, store.Id, cancellationToken);
            if (available + signed < 0)
                throw new ConflictException(
                    $"Only {available:N2} {item.Unit} of \"{item.Name}\" is on hand in {store.Name}.");
        }

        var numbers = await InventoryNumbers.NextMovementBatchAsync(db, date, 1, cancellationToken);
        var movement = StockMovement.Create(
            numbers[0], item.Id, store.Id, request.Type, signed, date, request.Reference, request.Notes);

        db.Set<StockMovement>().Add(movement);
        await db.SaveChangesAsync(cancellationToken);

        return MovementMappings.ToDto(movement, item, store);
    }
}
