using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Procurement.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Procurement.Features.Receipts;

public sealed record GoodsReceiptLineDto(
    Guid Id,
    Guid PurchaseOrderLineId,
    string Description,
    decimal Quantity);

public sealed record GoodsReceiptListItemDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string OrderNumber,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    string? ReceivedBy,
    decimal TotalQuantity);

public sealed record GoodsReceiptDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string OrderNumber,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    string? ReceivedBy,
    string? Notes,
    decimal TotalQuantity,
    IReadOnlyList<GoodsReceiptLineDto> Lines,
    DateTimeOffset? CreatedAt);

internal static class ReceiptMappings
{
    public static GoodsReceiptDto ToDto(GoodsReceipt receipt, string orderNumber, string vendorName) => new(
        receipt.Id,
        receipt.Number,
        receipt.PurchaseOrderId,
        orderNumber,
        receipt.VendorId,
        vendorName,
        receipt.Date,
        receipt.ReceivedBy,
        receipt.Notes,
        receipt.TotalQuantity,
        receipt.Lines.OrderBy(l => l.CreatedAt).Select(l => new GoodsReceiptLineDto(
            l.Id,
            l.PurchaseOrderLineId,
            l.Description,
            l.Quantity)).ToArray(),
        receipt.CreatedAt);
}

public sealed record ListGoodsReceiptsQuery(
    string? Search,
    PageRequest Page) : IQuery<PagedResult<GoodsReceiptListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.receipts.read";
}

internal sealed class ListGoodsReceiptsHandler(IApplicationDbContext db)
    : IQueryHandler<ListGoodsReceiptsQuery, PagedResult<GoodsReceiptListItemDto>>
{
    public async Task<PagedResult<GoodsReceiptListItemDto>> Handle(
        ListGoodsReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<GoodsReceipt>().AsNoTracking()
            .Include(r => r.PurchaseOrder)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(r => r.Number.Contains(term)
                || (r.ReceivedBy != null && r.ReceivedBy.Contains(term))
                || (r.PurchaseOrder != null && r.PurchaseOrder.Number.Contains(term))
                || db.Set<Vendor>().Any(v => v.Id == r.VendorId && v.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var receipts = await query
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var vendorIds = receipts.Select(r => r.VendorId).Distinct().ToArray();
        var vendors = await db.Set<Vendor>().AsNoTracking()
            .Where(v => vendorIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        return new PagedResult<GoodsReceiptListItemDto>(
            receipts.Select(r => new GoodsReceiptListItemDto(
                r.Id,
                r.Number,
                r.PurchaseOrderId,
                r.PurchaseOrder?.Number ?? "—",
                r.VendorId,
                vendors.TryGetValue(r.VendorId, out var name) ? name : "—",
                r.Date,
                r.ReceivedBy,
                r.TotalQuantity)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetGoodsReceiptQuery(Guid Id)
    : IQuery<GoodsReceiptDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.receipts.read";
}

internal sealed class GetGoodsReceiptHandler(IApplicationDbContext db)
    : IQueryHandler<GetGoodsReceiptQuery, GoodsReceiptDto>
{
    public async Task<GoodsReceiptDto> Handle(
        GetGoodsReceiptQuery request,
        CancellationToken cancellationToken)
    {
        var receipt = await db.Set<GoodsReceipt>().AsNoTracking()
            .Include(r => r.PurchaseOrder)
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Goods receipt", request.Id);

        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == receipt.VendorId, cancellationToken);

        return ReceiptMappings.ToDto(receipt, receipt.PurchaseOrder?.Number ?? "—", vendor?.Name ?? "—");
    }
}

public sealed record GoodsReceiptLineInput(Guid PurchaseOrderLineId, decimal Quantity);

public sealed record CreateGoodsReceiptCommand(
    Guid PurchaseOrderId,
    DateOnly Date,
    string? ReceivedBy,
    string? Notes,
    IReadOnlyList<GoodsReceiptLineInput> Lines) : ICommand<GoodsReceiptDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.receipts.create";
}

internal sealed class CreateGoodsReceiptValidator : AbstractValidator<CreateGoodsReceiptCommand>
{
    public CreateGoodsReceiptValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.ReceivedBy).MaximumLength(120);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotNull().NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.PurchaseOrderLineId).NotEmpty();
            line.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

internal sealed class CreateGoodsReceiptHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateGoodsReceiptCommand, GoodsReceiptDto>
{
    public async Task<GoodsReceiptDto> Handle(
        CreateGoodsReceiptCommand request,
        CancellationToken cancellationToken)
    {
        var order = await db.Set<PurchaseOrder>()
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == request.PurchaseOrderId, cancellationToken)
            ?? throw new NotFoundException("Purchase order", request.PurchaseOrderId);

        if (order.Status != PurchaseOrderLifecycle.Issued)
            throw new DomainException("receipt.order.not_issued",
                "Goods can only be received against an issued purchase order.");

        var inputs = request.Lines.Where(l => l.Quantity > 0).ToArray();
        if (inputs.Length == 0)
            throw new DomainException("receipt.lines.required", "Enter at least one received quantity.");

        var receiptLines = new List<GoodsReceiptLine>();
        foreach (var input in inputs)
        {
            var line = order.Lines.FirstOrDefault(l => l.Id == input.PurchaseOrderLineId)
                ?? throw new DomainException("receipt.line.unknown",
                    "A receipt line references a purchase order line that does not exist.");

            line.Receive(input.Quantity);
            receiptLines.Add(GoodsReceiptLine.Create(line.Id, line.Description, input.Quantity));
        }

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var receipt = GoodsReceipt.Create(
            await ProcurementNumbers.NextReceiptAsync(db, date, cancellationToken),
            order.Id,
            order.VendorId,
            date,
            request.ReceivedBy,
            request.Notes);

        receipt.ReplaceLines(receiptLines);
        db.Set<GoodsReceipt>().Add(receipt);
        await db.SaveChangesAsync(cancellationToken);

        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == receipt.VendorId, cancellationToken);

        return ReceiptMappings.ToDto(receipt, order.Number, vendor?.Name ?? "—");
    }
}
