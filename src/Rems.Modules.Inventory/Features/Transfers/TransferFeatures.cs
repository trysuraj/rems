using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Inventory.Domain;
using Rems.Modules.Inventory.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Inventory.Features.Transfers;

public sealed record TransferLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    decimal Quantity);

public sealed record TransferListItemDto(
    Guid Id,
    string Number,
    Guid FromStoreId,
    string FromStoreName,
    Guid ToStoreId,
    string ToStoreName,
    DateOnly Date,
    string Status,
    decimal TotalQuantity);

public sealed record TransferDto(
    Guid Id,
    string Number,
    Guid FromStoreId,
    string FromStoreName,
    Guid ToStoreId,
    string ToStoreName,
    DateOnly Date,
    string Status,
    string? Notes,
    decimal TotalQuantity,
    IReadOnlyList<TransferLineDto> Lines,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CreatedAt);

internal static class TransferMappings
{
    public static TransferDto ToDto(
        StockTransfer transfer,
        string fromStoreName,
        string toStoreName,
        IReadOnlyDictionary<Guid, InventoryItem> items) => new(
        transfer.Id,
        transfer.Number,
        transfer.FromStoreId,
        fromStoreName,
        transfer.ToStoreId,
        toStoreName,
        transfer.Date,
        transfer.Status.ToString(),
        transfer.Notes,
        InventoryItem.Round(transfer.Lines.Sum(l => l.Quantity)),
        transfer.Lines.OrderBy(l => l.Description).Select(l =>
        {
            items.TryGetValue(l.ItemId, out var item);
            return new TransferLineDto(
                l.Id,
                l.ItemId,
                item?.Code ?? "—",
                l.Description,
                item?.Unit.ToString() ?? "—",
                l.Quantity);
        }).ToArray(),
        transfer.CompletedAt,
        transfer.CreatedAt);
}

public sealed record ListTransfersQuery(
    string? Search,
    TransferStatus? Status,
    PageRequest Page) : IQuery<PagedResult<TransferListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.transfers.read";
}

internal sealed class ListTransfersHandler(IApplicationDbContext db)
    : IQueryHandler<ListTransfersQuery, PagedResult<TransferListItemDto>>
{
    public async Task<PagedResult<TransferListItemDto>> Handle(
        ListTransfersQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<StockTransfer>().AsNoTracking().Include(t => t.Lines).AsQueryable();

        if (request.Status.HasValue) query = query.Where(t => t.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Number.Contains(term)
                || (t.Notes != null && t.Notes.Contains(term))
                || db.Set<Store>().Any(s => (s.Id == t.FromStoreId || s.Id == t.ToStoreId)
                    && s.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var transfers = await query
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var storeIds = transfers.SelectMany(t => new[] { t.FromStoreId, t.ToStoreId }).Distinct().ToArray();
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        return new PagedResult<TransferListItemDto>(
            transfers.Select(t => new TransferListItemDto(
                t.Id,
                t.Number,
                t.FromStoreId,
                stores.TryGetValue(t.FromStoreId, out var from) ? from : "—",
                t.ToStoreId,
                stores.TryGetValue(t.ToStoreId, out var to) ? to : "—",
                t.Date,
                t.Status.ToString(),
                InventoryItem.Round(t.Lines.Sum(l => l.Quantity)))).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetTransferQuery(Guid Id) : IQuery<TransferDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.transfers.read";
}

internal sealed class GetTransferHandler(IApplicationDbContext db)
    : IQueryHandler<GetTransferQuery, TransferDto>
{
    public async Task<TransferDto> Handle(GetTransferQuery request, CancellationToken cancellationToken)
    {
        var transfer = await db.Set<StockTransfer>().AsNoTracking()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock transfer", request.Id);

        var storeIds = new[] { transfer.FromStoreId, transfer.ToStoreId };
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var itemIds = transfer.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        return TransferMappings.ToDto(
            transfer,
            stores.TryGetValue(transfer.FromStoreId, out var from) ? from : "—",
            stores.TryGetValue(transfer.ToStoreId, out var to) ? to : "—",
            items);
    }
}

public sealed record TransferLineInput(Guid ItemId, decimal Quantity);

public sealed record CreateTransferCommand(
    Guid FromStoreId,
    Guid ToStoreId,
    DateOnly Date,
    string? Notes,
    IReadOnlyList<TransferLineInput> Lines) : ICommand<TransferDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.transfers.create";
}

internal sealed class CreateTransferValidator : AbstractValidator<CreateTransferCommand>
{
    public CreateTransferValidator()
    {
        RuleFor(x => x.FromStoreId).NotEmpty();
        RuleFor(x => x.ToStoreId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotNull().NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.ItemId).NotEmpty();
            line.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

internal sealed class CreateTransferHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(CreateTransferCommand request, CancellationToken cancellationToken)
    {
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => s.Id == request.FromStoreId || s.Id == request.ToStoreId)
            .ToListAsync(cancellationToken);

        var from = stores.FirstOrDefault(s => s.Id == request.FromStoreId)
            ?? throw new NotFoundException("Source store", request.FromStoreId);
        var to = stores.FirstOrDefault(s => s.Id == request.ToStoreId)
            ?? throw new NotFoundException("Destination store", request.ToStoreId);

        if (from.Status == StoreStatus.Inactive || to.Status == StoreStatus.Inactive)
            throw new ConflictException("Transfers require active source and destination stores.");

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var missing = itemIds.FirstOrDefault(id => !items.ContainsKey(id));
        if (missing != Guid.Empty) throw new NotFoundException("Inventory item", missing);

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var transfer = StockTransfer.Create(
            await InventoryNumbers.NextTransferAsync(db, date, cancellationToken),
            from.Id,
            to.Id,
            date,
            request.Notes);

        transfer.ReplaceLines(request.Lines.Select(line => StockTransferLine.Create(
            line.ItemId,
            items[line.ItemId].Name,
            line.Quantity)));

        db.Set<StockTransfer>().Add(transfer);
        await db.SaveChangesAsync(cancellationToken);

        return TransferMappings.ToDto(transfer, from.Name, to.Name, items);
    }
}

public sealed record CompleteTransferCommand(Guid Id) : ICommand<TransferDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.transfers.complete";
}

internal sealed class CompleteTransferHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(CompleteTransferCommand request, CancellationToken cancellationToken)
    {
        var transfer = await db.Set<StockTransfer>()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock transfer", request.Id);

        if (transfer.Status != TransferStatus.Draft)
            throw new DomainException("transfer.not_draft", "Only a draft transfer can be completed.");

        var storeIds = new[] { transfer.FromStoreId, transfer.ToStoreId };
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var itemIds = transfer.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        foreach (var line in transfer.Lines)
        {
            var available = await StockBalances.ForItemInStoreAsync(
                db, line.ItemId, transfer.FromStoreId, cancellationToken);
            if (available < line.Quantity)
            {
                var itemName = items.TryGetValue(line.ItemId, out var item) ? item.Name : line.Description;
                throw new ConflictException(
                    $"Only {available:N2} of \"{itemName}\" is on hand in the source store.");
            }
        }

        var now = clock.UtcNow;
        var numbers = await InventoryNumbers.NextMovementBatchAsync(
            db, transfer.Date, transfer.Lines.Count * 2, cancellationToken);

        var index = 0;
        foreach (var line in transfer.Lines)
        {
            var (outMovement, inMovement) = StockMovement.ForTransfer(
                numbers[index++],
                numbers[index++],
                line.ItemId,
                transfer.FromStoreId,
                transfer.ToStoreId,
                line.Quantity,
                transfer.Date,
                transfer.Number);

            db.Set<StockMovement>().Add(outMovement);
            db.Set<StockMovement>().Add(inMovement);
        }

        transfer.Complete(now);
        await db.SaveChangesAsync(cancellationToken);

        return TransferMappings.ToDto(
            transfer,
            stores.TryGetValue(transfer.FromStoreId, out var from) ? from.Name : "—",
            stores.TryGetValue(transfer.ToStoreId, out var to) ? to.Name : "—",
            items);
    }
}

public sealed record CancelTransferCommand(Guid Id) : ICommand<TransferDto>, ISecuredRequest
{
    public string? RequiredModule => "inventory";
    public string? RequiredPermission => "inventory.transfers.complete";
}

internal sealed class CancelTransferHandler(IApplicationDbContext db)
    : ICommandHandler<CancelTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(CancelTransferCommand request, CancellationToken cancellationToken)
    {
        var transfer = await db.Set<StockTransfer>()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Stock transfer", request.Id);

        transfer.Cancel();
        await db.SaveChangesAsync(cancellationToken);

        var storeIds = new[] { transfer.FromStoreId, transfer.ToStoreId };
        var stores = await db.Set<Store>().AsNoTracking()
            .Where(s => storeIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var itemIds = transfer.Lines.Select(l => l.ItemId).Distinct().ToArray();
        var items = await db.Set<InventoryItem>().AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        return TransferMappings.ToDto(
            transfer,
            stores.TryGetValue(transfer.FromStoreId, out var from) ? from : "—",
            stores.TryGetValue(transfer.ToStoreId, out var to) ? to : "—",
            items);
    }
}
