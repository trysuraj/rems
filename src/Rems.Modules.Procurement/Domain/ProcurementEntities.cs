using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Procurement.Domain;

public enum VendorCategory { Contractor, Materials, Professional, Logistics, Utilities, Other }

public enum VendorStatus { Active, OnHold, Inactive }

public enum PurchaseOrderLifecycle { Draft, Issued, Cancelled }

public enum SpendCategory { Works, Materials, Services, Equipment, Fees, Other }

/// <summary>Supplier master. Vendors are referenced by purchase orders and goods receipts.</summary>
public sealed class Vendor : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public VendorCategory Category { get; set; } = VendorCategory.Other;
    public VendorStatus Status { get; set; } = VendorStatus.Active;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? ContactName { get; set; }
    public string? TaxId { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }

    public static Vendor Create(
        string number,
        string name,
        VendorCategory category,
        string? email,
        string? phone,
        string? contactName,
        string? taxId,
        string? address,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("vendor.number.required", "A vendor number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("vendor.name.required", "A vendor name is required.");

        return new Vendor
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = category,
            Status = VendorStatus.Active,
            Email = Clean(email),
            Phone = Clean(phone),
            ContactName = Clean(contactName),
            TaxId = Clean(taxId),
            Address = Clean(address),
            Notes = Clean(notes)
        };
    }

    public void Update(
        string name,
        VendorCategory category,
        VendorStatus status,
        string? email,
        string? phone,
        string? contactName,
        string? taxId,
        string? address,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("vendor.name.required", "A vendor name is required.");

        Name = name.Trim();
        Category = category;
        Status = status;
        Email = Clean(email);
        Phone = Clean(phone);
        ContactName = Clean(contactName);
        TaxId = Clean(taxId);
        Address = Clean(address);
        Notes = Clean(notes);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// A purchase order raised against a vendor. Draft orders are editable; issuing freezes the
/// lines. Receipts record delivered quantities and drive the derived delivery status.
/// </summary>
public sealed class PurchaseOrder : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid VendorId { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly ExpectedDate { get; set; }
    public string Currency { get; set; } = "USD";
    public PurchaseOrderLifecycle Status { get; set; } = PurchaseOrderLifecycle.Draft;
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }
    public Guid? IssuedBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public ICollection<PurchaseOrderLine> Lines { get; set; } = [];
    public ICollection<GoodsReceipt> Receipts { get; set; } = [];

    public bool IsFullyReceived =>
        Lines.Count > 0 && Lines.All(l => l.QuantityReceived >= l.Quantity);

    public bool HasReceipts => Lines.Any(l => l.QuantityReceived > 0);

    public static PurchaseOrder Create(
        string number,
        Guid vendorId,
        DateOnly date,
        DateOnly expectedDate,
        string currency,
        string? notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("order.number.required", "A purchase order number is required.");
        if (vendorId == Guid.Empty)
            throw new DomainException("order.vendor.required", "A purchase order needs a vendor.");

        if (expectedDate < date)
            throw new DomainException("order.expected.invalid", "The expected date cannot be before the order date.");

        return new PurchaseOrder
        {
            Number = number.Trim().ToUpperInvariant(),
            VendorId = vendorId,
            Date = date,
            ExpectedDate = expectedDate,
            Currency = NormaliseCurrency(currency),
            Status = PurchaseOrderLifecycle.Draft,
            Notes = Vendor.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<PurchaseOrderLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.PurchaseOrderId = Id;
            Lines.Add(line);
        }

        Recalculate();
    }

    public void Recalculate()
    {
        if (Lines.Count == 0)
            throw new DomainException("order.lines.required", "Add at least one purchase order line.");

        SubTotal = Round(Lines.Sum(l => l.LineTotal - l.TaxAmount));
        TaxTotal = Round(Lines.Sum(l => l.TaxAmount));
        Total = Round(SubTotal + TaxTotal);

        if (Total <= 0)
            throw new DomainException("order.total.invalid", "The purchase order total must be greater than zero.");
    }

    public void Issue(DateTimeOffset now, Guid? issuedBy)
    {
        if (Status != PurchaseOrderLifecycle.Draft)
            throw new DomainException("order.not_draft", "Only a draft purchase order can be issued.");
        if (Lines.Count == 0)
            throw new DomainException("order.lines.required", "Add at least one purchase order line before issuing.");

        Recalculate();
        Status = PurchaseOrderLifecycle.Issued;
        IssuedAt = now;
        IssuedBy = issuedBy;
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        if (Status == PurchaseOrderLifecycle.Cancelled)
            throw new DomainException("order.already_cancelled", "This purchase order is already cancelled.");
        if (HasReceipts)
            throw new DomainException("order.received",
                "A purchase order with recorded receipts cannot be cancelled.");

        Status = PurchaseOrderLifecycle.Cancelled;
        CancelledAt = now;
        CancelReason = Vendor.Clean(reason) ?? "Cancelled.";
    }

    internal static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string NormaliseCurrency(string? currency) =>
        string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();
}

public sealed class PurchaseOrderLine : Entity
{
    public Guid PurchaseOrderId { get; set; }
    public string Description { get; set; } = string.Empty;
    public SpendCategory Category { get; set; } = SpendCategory.Other;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal QuantityReceived { get; set; }

    public PurchaseOrder? PurchaseOrder { get; set; }

    public decimal Remaining => decimal.Round(Quantity - QuantityReceived, 2, MidpointRounding.AwayFromZero);

    public static PurchaseOrderLine Create(
        string description,
        SpendCategory category,
        decimal quantity,
        decimal unitPrice,
        decimal taxAmount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("order.line.description", "A purchase order line needs a description.");
        if (quantity <= 0)
            throw new DomainException("order.line.quantity", "A line quantity must be greater than zero.");
        if (unitPrice < 0)
            throw new DomainException("order.line.price", "A line price cannot be negative.");
        if (taxAmount < 0)
            throw new DomainException("order.line.tax", "Tax cannot be negative.");

        var gross = PurchaseOrder.Round(quantity * unitPrice);
        return new PurchaseOrderLine
        {
            Description = description.Trim(),
            Category = category,
            Quantity = quantity,
            UnitPrice = unitPrice,
            TaxAmount = PurchaseOrder.Round(taxAmount),
            LineTotal = PurchaseOrder.Round(gross + taxAmount),
            QuantityReceived = 0m
        };
    }

    public void Receive(decimal quantity)
    {
        if (quantity <= 0)
            throw new DomainException("order.receipt.quantity", "A received quantity must be greater than zero.");
        if (QuantityReceived + quantity > Quantity)
            throw new DomainException("order.receipt.exceeds",
                $"Only {Remaining:N2} remain to be received on \"{Description}\".");

        QuantityReceived = PurchaseOrder.Round(QuantityReceived + quantity);
    }
}

/// <summary>Goods receipt note recording quantities delivered against an issued purchase order.</summary>
public sealed class GoodsReceipt : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid PurchaseOrderId { get; set; }
    public Guid VendorId { get; set; }
    public DateOnly Date { get; set; }
    public string? ReceivedBy { get; set; }
    public string? Notes { get; set; }
    public decimal TotalQuantity { get; set; }

    public PurchaseOrder? PurchaseOrder { get; set; }
    public ICollection<GoodsReceiptLine> Lines { get; set; } = [];

    public static GoodsReceipt Create(
        string number,
        Guid purchaseOrderId,
        Guid vendorId,
        DateOnly date,
        string? receivedBy,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("receipt.number.required", "A goods receipt number is required.");
        if (purchaseOrderId == Guid.Empty)
            throw new DomainException("receipt.order.required", "A goods receipt needs a purchase order.");

        return new GoodsReceipt
        {
            Number = number.Trim().ToUpperInvariant(),
            PurchaseOrderId = purchaseOrderId,
            VendorId = vendorId,
            Date = date,
            ReceivedBy = Vendor.Clean(receivedBy),
            Notes = Vendor.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<GoodsReceiptLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.GoodsReceiptId = Id;
            Lines.Add(line);
        }

        if (Lines.Count == 0)
            throw new DomainException("receipt.lines.required", "A goods receipt needs at least one line.");

        TotalQuantity = decimal.Round(Lines.Sum(l => l.Quantity), 2, MidpointRounding.AwayFromZero);
    }
}

public sealed class GoodsReceiptLine : Entity
{
    public Guid GoodsReceiptId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }

    public GoodsReceipt? GoodsReceipt { get; set; }

    public static GoodsReceiptLine Create(Guid purchaseOrderLineId, string description, decimal quantity)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new DomainException("receipt.line.order_line", "A receipt line must reference an order line.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("receipt.line.description", "A receipt line needs a description.");
        if (quantity <= 0)
            throw new DomainException("receipt.line.quantity", "A received quantity must be greater than zero.");

        return new GoodsReceiptLine
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            Description = description.Trim(),
            Quantity = PurchaseOrder.Round(quantity)
        };
    }
}
