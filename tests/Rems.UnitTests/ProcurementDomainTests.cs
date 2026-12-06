using Rems.Modules.Procurement.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class VendorTests
{
    [Fact]
    public void Create_normalises_number_and_name_and_defaults_to_active()
    {
        var vendor = Vendor.Create(
            " ven-0001 ", " Coastline Civil Works ", VendorCategory.Contractor,
            " accounts@coastline.co.tz ", " +255 22 555 0101 ", " Amina Hassan ",
            " TIN-1 ", " Plot 12 ", " Civil works ");

        Assert.Equal("VEN-0001", vendor.Number);
        Assert.Equal("Coastline Civil Works", vendor.Name);
        Assert.Equal(VendorStatus.Active, vendor.Status);
        Assert.Equal("accounts@coastline.co.tz", vendor.Email);
        Assert.Equal("+255 22 555 0101", vendor.Phone);
        Assert.Equal("Amina Hassan", vendor.ContactName);
    }

    [Fact]
    public void Create_requires_a_number_and_a_name()
    {
        Assert.Equal("vendor.number.required", Assert.Throws<DomainException>(() => Vendor.Create(
            " ", "Coastline", VendorCategory.Contractor, null, null, null, null, null, null)).Code);

        Assert.Equal("vendor.name.required", Assert.Throws<DomainException>(() => Vendor.Create(
            "VEN-0001", " ", VendorCategory.Contractor, null, null, null, null, null, null)).Code);
    }

    [Fact]
    public void Update_changes_status_and_trims_optional_fields()
    {
        var vendor = Vendor.Create(
            "VEN-0002", "Tanga Cement", VendorCategory.Materials,
            null, null, null, null, null, null);

        vendor.Update(
            " Tanga Cement & Aggregates ", VendorCategory.Materials, VendorStatus.OnHold,
            " sales@tangacement.co.tz ", null, " Joseph Mwita ", null, " Industrial Area ", " ");

        Assert.Equal("Tanga Cement & Aggregates", vendor.Name);
        Assert.Equal(VendorStatus.OnHold, vendor.Status);
        Assert.Equal("sales@tangacement.co.tz", vendor.Email);
        Assert.Equal("Joseph Mwita", vendor.ContactName);
        Assert.Equal("Industrial Area", vendor.Address);
        Assert.Null(vendor.Notes);
    }
}

public class PurchaseOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static PurchaseOrder NewOrder()
    {
        var order = PurchaseOrder.Create(
            " po-2026-0001 ", Guid.NewGuid(), Today, Today.AddDays(14), "usd", null, Now);
        order.ReplaceLines([PurchaseOrderLine.Create("Cement", SpendCategory.Materials, 10m, 12.5m, 22.5m)]);
        return order;
    }

    [Fact]
    public void Create_normalises_number_and_currency()
    {
        var order = NewOrder();

        Assert.Equal("PO-2026-0001", order.Number);
        Assert.Equal("USD", order.Currency);
        Assert.Equal(PurchaseOrderLifecycle.Draft, order.Status);
    }

    [Fact]
    public void Expected_date_cannot_precede_the_order_date()
    {
        var error = Assert.Throws<DomainException>(() => PurchaseOrder.Create(
            "PO-2026-0002", Guid.NewGuid(), Today, Today.AddDays(-1), "USD", null, Now));

        Assert.Equal("order.expected.invalid", error.Code);
    }

    [Fact]
    public void Totals_are_derived_from_lines()
    {
        var order = NewOrder();

        Assert.Equal(125m, order.SubTotal);
        Assert.Equal(22.5m, order.TaxTotal);
        Assert.Equal(147.5m, order.Total);
    }

    [Fact]
    public void Order_requires_at_least_one_line()
    {
        var order = PurchaseOrder.Create(
            "PO-2026-0003", Guid.NewGuid(), Today, Today.AddDays(7), "USD", null, Now);

        Assert.Equal("order.lines.required", Assert.Throws<DomainException>(order.Recalculate).Code);
    }

    [Fact]
    public void Issue_freezes_the_draft_and_cannot_be_repeated()
    {
        var order = NewOrder();
        var issuer = Guid.NewGuid();

        order.Issue(Now, issuer);

        Assert.Equal(PurchaseOrderLifecycle.Issued, order.Status);
        Assert.Equal(Now, order.IssuedAt);
        Assert.Equal(issuer, order.IssuedBy);
        Assert.Equal("order.not_draft", Assert.Throws<DomainException>(() => order.Issue(Now, null)).Code);
    }

    [Fact]
    public void Receiving_more_than_ordered_is_rejected()
    {
        var order = NewOrder();
        var line = order.Lines.Single();

        line.Receive(4m);

        Assert.Equal(4m, line.QuantityReceived);
        Assert.Equal(6m, line.Remaining);
        Assert.True(order.HasReceipts);
        Assert.False(order.IsFullyReceived);

        var error = Assert.Throws<DomainException>(() => line.Receive(7m));
        Assert.Equal("order.receipt.exceeds", error.Code);
    }

    [Fact]
    public void Fully_received_order_is_detected()
    {
        var order = NewOrder();
        order.Lines.Single().Receive(10m);

        Assert.True(order.IsFullyReceived);
    }

    [Fact]
    public void Cancelling_records_a_reason_but_received_orders_are_protected()
    {
        var order = NewOrder();

        order.Cancel("Scope merged", Now);

        Assert.Equal(PurchaseOrderLifecycle.Cancelled, order.Status);
        Assert.Equal("Scope merged", order.CancelReason);
        Assert.Equal("order.already_cancelled",
            Assert.Throws<DomainException>(() => order.Cancel("Again", Now)).Code);

        var received = NewOrder();
        received.Lines.Single().Receive(1m);

        Assert.Equal("order.received",
            Assert.Throws<DomainException>(() => received.Cancel("Too late", Now)).Code);
    }

    [Fact]
    public void Line_inputs_are_validated()
    {
        Assert.Equal("order.line.description", Assert.Throws<DomainException>(() => PurchaseOrderLine.Create(
            " ", SpendCategory.Materials, 1m, 10m, 0m)).Code);

        Assert.Equal("order.line.quantity", Assert.Throws<DomainException>(() => PurchaseOrderLine.Create(
            "Cement", SpendCategory.Materials, 0m, 10m, 0m)).Code);

        Assert.Equal("order.line.price", Assert.Throws<DomainException>(() => PurchaseOrderLine.Create(
            "Cement", SpendCategory.Materials, 1m, -1m, 0m)).Code);
    }
}

public class GoodsReceiptTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public void Receipt_totals_follow_its_lines_and_normalise_the_number()
    {
        var orderId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var orderLine = PurchaseOrderLine.Create("Cement", SpendCategory.Materials, 10m, 12.5m, 0m);

        var receipt = GoodsReceipt.Create(
            " grn-2026-0001 ", orderId, vendorId, Today, " Site store ", null);
        receipt.ReplaceLines([
            GoodsReceiptLine.Create(orderLine.Id, "Cement", 4m),
            GoodsReceiptLine.Create(orderLine.Id, "Cement", 2.5m)
        ]);

        Assert.Equal("GRN-2026-0001", receipt.Number);
        Assert.Equal("Site store", receipt.ReceivedBy);
        Assert.Equal(6.5m, receipt.TotalQuantity);
        Assert.Equal(orderId, receipt.PurchaseOrderId);
        Assert.Equal(vendorId, receipt.VendorId);
    }

    [Fact]
    public void Receipt_requires_at_least_one_line()
    {
        var receipt = GoodsReceipt.Create(
            "GRN-2026-0002", Guid.NewGuid(), Guid.NewGuid(), Today, null, null);

        Assert.Equal("receipt.lines.required",
            Assert.Throws<DomainException>(() => receipt.ReplaceLines([])).Code);
    }

    [Fact]
    public void Receipt_line_quantities_must_be_positive()
    {
        Assert.Equal("receipt.line.quantity", Assert.Throws<DomainException>(() =>
            GoodsReceiptLine.Create(Guid.NewGuid(), "Cement", 0m)).Code);
    }
}
