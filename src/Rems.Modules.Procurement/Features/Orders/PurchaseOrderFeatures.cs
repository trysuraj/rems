using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Procurement.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Procurement.Features.Orders;

public sealed record PurchaseOrderLineDto(
    Guid Id,
    string Description,
    string Category,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount,
    decimal LineTotal,
    decimal QuantityReceived,
    decimal Remaining);

public sealed record GoodsReceiptSummaryDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string? ReceivedBy,
    decimal TotalQuantity);

public sealed record PurchaseOrderListItemDto(
    Guid Id,
    string Number,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    DateOnly ExpectedDate,
    string Currency,
    decimal Total,
    string Status,
    DateTimeOffset? IssuedAt);

public sealed record PurchaseOrderDto(
    Guid Id,
    string Number,
    Guid VendorId,
    string VendorName,
    string VendorNumber,
    DateOnly Date,
    DateOnly ExpectedDate,
    string Currency,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Total,
    string? Notes,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    IReadOnlyList<PurchaseOrderLineDto> Lines,
    IReadOnlyList<GoodsReceiptSummaryDto> Receipts,
    DateTimeOffset? CreatedAt);

internal static class OrderMappings
{
    public static PurchaseOrderLineDto ToDto(PurchaseOrderLine line) => new(
        line.Id,
        line.Description,
        line.Category.ToString(),
        line.Quantity,
        line.UnitPrice,
        line.TaxAmount,
        line.LineTotal,
        line.QuantityReceived,
        line.Remaining);

    public static PurchaseOrderListItemDto ToListItem(
        PurchaseOrder order,
        string vendorName,
        DateOnly today) => new(
        order.Id,
        order.Number,
        order.VendorId,
        vendorName,
        order.Date,
        order.ExpectedDate,
        order.Currency,
        order.Total,
        OrderStatus.For(order, today),
        order.IssuedAt);

    public static PurchaseOrderDto ToDto(
        PurchaseOrder order,
        Vendor? vendor,
        DateOnly today) => new(
        order.Id,
        order.Number,
        order.VendorId,
        vendor?.Name ?? "—",
        vendor?.Number ?? "—",
        order.Date,
        order.ExpectedDate,
        order.Currency,
        OrderStatus.For(order, today),
        order.SubTotal,
        order.TaxTotal,
        order.Total,
        order.Notes,
        order.IssuedAt,
        order.CancelledAt,
        order.CancelReason,
        order.Lines.OrderBy(l => l.CreatedAt).Select(ToDto).ToArray(),
        order.Receipts.OrderByDescending(r => r.Date).Select(r => new GoodsReceiptSummaryDto(
            r.Id,
            r.Number,
            r.Date,
            r.ReceivedBy,
            r.TotalQuantity)).ToArray(),
        order.CreatedAt);
}

public sealed record ListPurchaseOrdersQuery(
    string? Status,
    Guid? VendorId,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<PurchaseOrderListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.orders.read";
}

internal sealed class ListPurchaseOrdersHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<ListPurchaseOrdersQuery, PagedResult<PurchaseOrderListItemDto>>
{
    public async Task<PagedResult<PurchaseOrderListItemDto>> Handle(
        ListPurchaseOrdersQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var query = db.Set<PurchaseOrder>().AsNoTracking().Include(o => o.Lines).AsQueryable();

        if (request.VendorId.HasValue)
            query = query.Where(o => o.VendorId == request.VendorId.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(o => o.Number.Contains(term)
                || (o.Notes != null && o.Notes.Contains(term))
                || db.Set<Vendor>().Any(v => v.Id == o.VendorId && v.Name.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            query = request.Status.Trim().ToLowerInvariant() switch
            {
                "draft" => query.Where(o => o.Status == PurchaseOrderLifecycle.Draft),
                "cancelled" => query.Where(o => o.Status == PurchaseOrderLifecycle.Cancelled),
                "issued" => query.Where(o => o.Status == PurchaseOrderLifecycle.Issued
                    && o.Lines.Sum(l => l.QuantityReceived) == 0),
                "partiallyreceived" => query.Where(o => o.Status == PurchaseOrderLifecycle.Issued
                    && o.Lines.Sum(l => l.QuantityReceived) > 0
                    && o.Lines.Sum(l => l.QuantityReceived) < o.Lines.Sum(l => l.Quantity)),
                "received" => query.Where(o => o.Status == PurchaseOrderLifecycle.Issued
                    && o.Lines.Sum(l => l.QuantityReceived) >= o.Lines.Sum(l => l.Quantity)),
                "overdue" => query.Where(o => o.Status == PurchaseOrderLifecycle.Issued
                    && o.Lines.Sum(l => l.QuantityReceived) < o.Lines.Sum(l => l.Quantity)
                    && o.ExpectedDate < today),
                _ => query
            };
        }

        var total = await query.CountAsync(cancellationToken);
        var orders = await query
            .OrderByDescending(o => o.Date)
            .ThenByDescending(o => o.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var vendorIds = orders.Select(o => o.VendorId).Distinct().ToArray();
        var vendors = await db.Set<Vendor>().AsNoTracking()
            .Where(v => vendorIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        return new PagedResult<PurchaseOrderListItemDto>(
            orders.Select(o => OrderMappings.ToListItem(
                o,
                vendors.TryGetValue(o.VendorId, out var name) ? name : "—",
                today)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetPurchaseOrderQuery(Guid Id)
    : IQuery<PurchaseOrderDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.orders.read";
}

internal sealed class GetPurchaseOrderHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetPurchaseOrderQuery, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(
        GetPurchaseOrderQuery request,
        CancellationToken cancellationToken)
    {
        var order = await db.Set<PurchaseOrder>().AsNoTracking()
            .Include(o => o.Lines)
            .Include(o => o.Receipts)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Purchase order", request.Id);

        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.VendorId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        return OrderMappings.ToDto(order, vendor, today);
    }
}

public sealed record PurchaseOrderLineInput(
    string Description,
    SpendCategory Category,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount);

public sealed record CreatePurchaseOrderCommand(
    Guid VendorId,
    DateOnly Date,
    DateOnly ExpectedDate,
    string Currency,
    string? Notes,
    IReadOnlyList<PurchaseOrderLineInput> Lines) : ICommand<PurchaseOrderDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.orders.create";
}

internal sealed class CreatePurchaseOrderValidator : AbstractValidator<CreatePurchaseOrderCommand>
{
    public CreatePurchaseOrderValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotNull().NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreatePurchaseOrderHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreatePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(
        CreatePurchaseOrderCommand request,
        CancellationToken cancellationToken)
    {
        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.VendorId, cancellationToken)
            ?? throw new NotFoundException("Vendor", request.VendorId);
        if (vendor.Status == VendorStatus.Inactive)
            throw new ConflictException("Inactive vendors cannot receive new purchase orders.");

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var expected = request.ExpectedDate == default ? date : request.ExpectedDate;
        var number = await ProcurementNumbers.NextOrderAsync(db, date, cancellationToken);

        var order = PurchaseOrder.Create(
            number,
            request.VendorId,
            date,
            expected,
            request.Currency,
            request.Notes,
            now);

        order.ReplaceLines(request.Lines.Select(line => PurchaseOrderLine.Create(
            line.Description,
            line.Category,
            line.Quantity,
            line.UnitPrice,
            line.TaxAmount)));

        db.Set<PurchaseOrder>().Add(order);
        await db.SaveChangesAsync(cancellationToken);

        return OrderMappings.ToDto(order, vendor, DateOnly.FromDateTime(now.UtcDateTime));
    }
}

public sealed record IssuePurchaseOrderCommand(Guid Id)
    : ICommand<PurchaseOrderDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.orders.issue";
}

internal sealed class IssuePurchaseOrderHandler(IApplicationDbContext db, IClock clock, ICurrentUser currentUser)
    : ICommandHandler<IssuePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(
        IssuePurchaseOrderCommand request,
        CancellationToken cancellationToken)
    {
        var order = await db.Set<PurchaseOrder>()
            .Include(o => o.Lines)
            .Include(o => o.Receipts)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Purchase order", request.Id);

        var now = clock.UtcNow;
        order.Issue(now, currentUser.UserId);
        await db.SaveChangesAsync(cancellationToken);

        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.VendorId, cancellationToken);
        return OrderMappings.ToDto(order, vendor, DateOnly.FromDateTime(now.UtcDateTime));
    }
}

public sealed record CancelPurchaseOrderCommand(Guid Id, string Reason)
    : ICommand<PurchaseOrderDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.orders.cancel";
}

internal sealed class CancelPurchaseOrderHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelPurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(
        CancelPurchaseOrderCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new DomainException("order.cancel.reason", "Enter a reason before cancelling the order.");

        var order = await db.Set<PurchaseOrder>()
            .Include(o => o.Lines)
            .Include(o => o.Receipts)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Purchase order", request.Id);

        var now = clock.UtcNow;
        order.Cancel(request.Reason, now);
        await db.SaveChangesAsync(cancellationToken);

        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.VendorId, cancellationToken);
        return OrderMappings.ToDto(order, vendor, DateOnly.FromDateTime(now.UtcDateTime));
    }
}
