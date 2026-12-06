using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Procurement.Domain;

namespace Rems.Modules.Procurement.Features.Shared;

internal static class ProcurementNumbers
{
    public static async Task<string> NextVendorAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        const string prefix = "VEN-";
        var last = await db.Set<Vendor>()
            .IgnoreQueryFilters()
            .Where(v => v.Number.StartsWith(prefix))
            .OrderByDescending(v => v.Number)
            .Select(v => v.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextOrderAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"PO-{date.Year}-";
        var last = await db.Set<PurchaseOrder>()
            .IgnoreQueryFilters()
            .Where(o => o.Number.StartsWith(prefix))
            .OrderByDescending(o => o.Number)
            .Select(o => o.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextReceiptAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"GRN-{date.Year}-";
        var last = await db.Set<GoodsReceipt>()
            .IgnoreQueryFilters()
            .Where(r => r.Number.StartsWith(prefix))
            .OrderByDescending(r => r.Number)
            .Select(r => r.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal static class OrderStatus
{
    public static string For(PurchaseOrder order, DateOnly today)
    {
        if (order.Status == PurchaseOrderLifecycle.Cancelled) return "Cancelled";
        if (order.Status == PurchaseOrderLifecycle.Draft) return "Draft";

        var ordered = order.Lines.Sum(l => l.Quantity);
        var received = order.Lines.Sum(l => l.QuantityReceived);

        if (ordered > 0 && received >= ordered) return "Received";
        if (received > 0) return "PartiallyReceived";
        if (order.ExpectedDate < today) return "Overdue";
        return "Issued";
    }
}
