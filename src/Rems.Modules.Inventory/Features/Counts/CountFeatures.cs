using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory.Features.Counts;

public sealed record CountLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    decimal SystemQuantity,
    decimal CountedQuantity,
    decimal Variance);

public sealed record CountListItemDto(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreName,
    DateOnly Date,
    string Status,
    int LineCount,
    decimal Variance);

public sealed record CountDto(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreName,
    DateOnly Date,
    string Status,
    string? Notes,
    decimal Variance,
    IReadOnlyList<CountLineDto> Lines,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CreatedAt);

internal static class CountMappings
{
    public static CountDto ToDto(
        StockCount count,
        string storeName,
        IReadOnlyDictionary<Guid, InventoryItem> items) => new(
        count.Id,
        count.Number,
        count.StoreId,
        storeName,
        count.Date,
        count.Status.ToString(),
        count.Notes,
        InventoryItem.Round(count.Lines.Sum(l => l.CountedQuantity - l.SystemQuantity)),
        count.Lines.OrderBy(l => l.Description).Select(l =>
        {
            items.TryGetValue(l.ItemId, out var item);
            return new CountLineDto(
                l.Id,
                l.ItemId,
                item?.Code ?? "—",
                l.Description,
                item?.Unit.ToString() ?? "—",
                l.SystemQuantity,
                l.CountedQuantity,
                l.Variance);
        }).ToArray(),
        count.CompletedAt,
        count.CreatedAt);
}

public sealed record ListCountsQuery(
    string? Search,
    CountStatus? Status,
    Guid? StoreId,
    PageRequest Page) : IQuery<PagedResult<CountListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.counts.read";
}

internal sealed class ListCountsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCountsQuery, PagedResult<CountListItemDto>>
{
    public async Task<PagedResult<CountListItemDto>> Handle(
        ListCountsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<StockCount>().AsNoTracking().Include(c => c.Lines).AsQueryable();

        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);
        if (request.StoreId.HasValue) query = query.Where(c => c.StoreId == request.StoreId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(term)
                || (c.Notes != null && c.Notes.Contains(term))
                || db.Set<Store>().Any(s => s.Id == c.StoreId && s.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var counts = await query
            .OrderByDescending(c => c.Date)
            .ThenByDescending(c => c.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var storeIds = counts.Select(c => c.StoreId).Distinct().ToArray();
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        return new PagedResult<CountListItemDto>(
            counts.Select(c => new CountListItemDto(
                c.Id,
                c.Number,
                c.StoreId,
                stores.TryGetValue(c.StoreId, out var name) ? name : "—",
                c.Date,
                c.Status.ToString(),
                c.Lines.Count,
                InventoryItem.Round(c.Lines.Sum(l => l.CountedQuantity - l.SystemQuantity)))).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetCountQuery(Guid Id) : IQuery<CountDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.counts.read";
}

internal sealed class GetCountHandler(IApplicationDbContext db)
    : IQueryHandler<GetCountQuery, CountDto>
{
    public async Task<CountDto> Handle(GetCountQuery request, CancellationToken cancellationToken)
    {
        var count = await db.Set<StockCount>().AsNoTracking()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock count", request.Id);

        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == count.StoreId, cancellationToken);

        var itemIds = count.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        return CountMappings.ToDto(count, store?.Name ?? "—", items);
    }
}

public sealed record CountLineInput(Guid ItemId, decimal CountedQuantity);

public sealed record CreateCountCommand(
    Guid StoreId,
    DateOnly Date,
    string? Notes,
    IReadOnlyList<CountLineInput> Lines) : ICommand<CountDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.counts.create";
}

internal sealed class CreateCountValidator : AbstractValidator<CreateCountCommand>
{
    public CreateCountValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotNull().NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.ItemId).NotEmpty();
            line.RuleFor(x => x.CountedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreateCountHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateCountCommand, CountDto>
{
    public async Task<CountDto> Handle(CreateCountCommand request, CancellationToken cancellationToken)
    {
        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.StoreId, cancellationToken)
            ?? throw new NotFoundException("Store", request.StoreId);

        if (store.Status == StoreStatus.Inactive)
            throw new ConflictException("A stock count cannot be raised for an inactive store.");

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var missing = itemIds.FirstOrDefault(id => !items.ContainsKey(id));
        if (missing != Guid.Empty) throw new NotFoundException("Inventory item", missing);

        var balances = await StockBalances.ForStoreAsync(db, store.Id, cancellationToken);

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var count = StockCount.Create(
            await InventoryNumbers.NextCountAsync(db, date, cancellationToken),
            store.Id,
            date,
            request.Notes);

        count.ReplaceLines(request.Lines.Select(line =>
        {
            var system = balances.TryGetValue(line.ItemId, out var qty) ? qty : 0m;
            return StockCountLine.Create(
                line.ItemId,
                items[line.ItemId].Name,
                system,
                line.CountedQuantity);
        }));

        db.Set<StockCount>().Add(count);
        await db.SaveChangesAsync(cancellationToken);

        return CountMappings.ToDto(count, store.Name, items);
    }
}

public sealed record CompleteCountCommand(Guid Id) : ICommand<CountDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.counts.complete";
}

internal sealed class CompleteCountHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteCountCommand, CountDto>
{
    public async Task<CountDto> Handle(CompleteCountCommand request, CancellationToken cancellationToken)
    {
        var count = await db.Set<StockCount>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock count", request.Id);

        if (count.Status != CountStatus.Draft)
            throw new DomainException("count.not_draft", "Only a draft stock count can be completed.");

        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == count.StoreId, cancellationToken)
            ?? throw new NotFoundException("Store", count.StoreId);

        var itemIds = count.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var variances = count.Lines
            .Select(l => new { Line = l, Variance = InventoryItem.Round(l.CountedQuantity - l.SystemQuantity) })
            .Where(x => x.Variance != 0)
            .ToArray();

        var numbers = await InventoryNumbers.NextMovementBatchAsync(
            db, count.Date, variances.Length, cancellationToken);

        for (var index = 0; index < variances.Length; index++)
        {
            var entry = variances[index];
            var movement = StockMovement.Create(
                numbers[index],
                entry.Line.ItemId,
                count.StoreId,
                MovementType.Adjustment,
                entry.Variance,
                count.Date,
                count.Number,
                "Stock count adjustment");
            db.Set<StockMovement>().Add(movement);
        }

        var now = clock.UtcNow;
        count.Complete(now);
        await db.SaveChangesAsync(cancellationToken);

        return CountMappings.ToDto(count, store.Name, items);
    }
}

public sealed record CancelCountCommand(Guid Id) : ICommand<CountDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.counts.complete";
}

internal sealed class CancelCountHandler(IApplicationDbContext db)
    : ICommandHandler<CancelCountCommand, CountDto>
{
    public async Task<CountDto> Handle(CancelCountCommand request, CancellationToken cancellationToken)
    {
        var count = await db.Set<StockCount>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock count", request.Id);

        count.Cancel();
        await db.SaveChangesAsync(cancellationToken);

        var store = await db.Set<Store>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == count.StoreId, cancellationToken);

        var itemIds = count.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        return CountMappings.ToDto(count, store?.Name ?? "—", items);
    }
}
