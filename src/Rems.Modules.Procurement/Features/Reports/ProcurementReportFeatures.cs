using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Procurement.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Procurement.Features.Reports;

public sealed record ProcurementChartPointDto(string Label, decimal Value);

public sealed record VendorSpendDto(
    Guid VendorId,
    string VendorName,
    decimal Spend,
    int Orders);

public sealed record RecentPurchaseOrderDto(
    Guid Id,
    string Number,
    string VendorName,
    decimal Total,
    string Status,
    DateOnly Date,
    DateOnly ExpectedDate);

public sealed record ProcurementDashboardDto(
    decimal CommittedSpend,
    decimal ReceivedValue,
    decimal ThisMonthSpend,
    int OpenOrders,
    int PendingReceipts,
    int ActiveVendors,
    IReadOnlyList<ProcurementChartPointDto> SpendByMonth,
    IReadOnlyList<ProcurementChartPointDto> SpendByCategory,
    IReadOnlyList<VendorSpendDto> TopVendors,
    IReadOnlyList<RecentPurchaseOrderDto> RecentOrders);

public sealed record GetProcurementDashboardQuery
    : IQuery<ProcurementDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.dashboard.read";
}

internal sealed class GetProcurementDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetProcurementDashboardQuery, ProcurementDashboardDto>
{
    public async Task<ProcurementDashboardDto> Handle(
        GetProcurementDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var sixMonthStart = monthStart.AddMonths(-5);

        var orders = await db.Set<PurchaseOrder>().AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.Status != PurchaseOrderLifecycle.Cancelled)
            .ToListAsync(cancellationToken);

        var issued = orders.Where(o => o.Status == PurchaseOrderLifecycle.Issued).ToList();

        var committedSpend = issued.Sum(o => o.Total);
        var thisMonthSpend = issued
            .Where(o => o.Date >= monthStart && o.Date <= today)
            .Sum(o => o.Total);

        var openOrders = issued.Count(o => !o.IsFullyReceived);

        var receivedLines = await (
            from receiptLine in db.Set<GoodsReceiptLine>().AsNoTracking()
            join orderLine in db.Set<PurchaseOrderLine>().AsNoTracking()
                on receiptLine.PurchaseOrderLineId equals orderLine.Id
            join order in db.Set<PurchaseOrder>().AsNoTracking()
                on orderLine.PurchaseOrderId equals order.Id
            where order.Status == PurchaseOrderLifecycle.Issued
            select new { receiptLine.Quantity, orderLine.UnitPrice })
            .ToListAsync(cancellationToken);

        var receivedValue = receivedLines.Sum(x => x.Quantity * x.UnitPrice);

        var activeVendors = await db.Set<Vendor>().AsNoTracking()
            .CountAsync(v => v.Status == VendorStatus.Active, cancellationToken);

        var spendByMonth = new List<ProcurementChartPointDto>();
        for (var offset = 0; offset < 6; offset++)
        {
            var month = sixMonthStart.AddMonths(offset);
            var total = issued
                .Where(o => o.Date.Year == month.Year && o.Date.Month == month.Month)
                .Sum(o => o.Total);
            spendByMonth.Add(new ProcurementChartPointDto(month.ToString("MMM"), PurchaseOrder.Round(total)));
        }

        var spendByCategory = issued
            .SelectMany(o => o.Lines)
            .GroupBy(l => l.Category)
            .Select(g => new ProcurementChartPointDto(
                g.Key.ToString(),
                PurchaseOrder.Round(g.Sum(l => l.LineTotal))))
            .OrderByDescending(p => p.Value)
            .ToArray();

        var vendors = await db.Set<Vendor>().AsNoTracking()
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        var topVendors = issued
            .GroupBy(o => o.VendorId)
            .Select(g => new VendorSpendDto(
                g.Key,
                vendors.TryGetValue(g.Key, out var name) ? name : "—",
                PurchaseOrder.Round(g.Sum(o => o.Total)),
                g.Count()))
            .OrderByDescending(v => v.Spend)
            .Take(5)
            .ToArray();

        var recentOrders = orders
            .OrderByDescending(o => o.Date)
            .ThenByDescending(o => o.CreatedAt)
            .Take(5)
            .Select(o => new RecentPurchaseOrderDto(
                o.Id,
                o.Number,
                vendors.TryGetValue(o.VendorId, out var name) ? name : "—",
                o.Total,
                OrderStatus.For(o, today),
                o.Date,
                o.ExpectedDate))
            .ToArray();

        return new ProcurementDashboardDto(
            PurchaseOrder.Round(committedSpend),
            PurchaseOrder.Round(receivedValue),
            PurchaseOrder.Round(thisMonthSpend),
            openOrders,
            openOrders,
            activeVendors,
            spendByMonth,
            spendByCategory,
            topVendors,
            recentOrders);
    }
}
