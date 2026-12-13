using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Inventory.Domain;

public enum StoreKind { Main, Site, Transit, Other }

public enum StoreStatus { Active, Inactive }

public enum ItemCategory { Materials, Equipment, Consumables, Tools, Other }

public enum ItemUnit { Each, Bag, Tonne, Kilogram, Litre, Metre, Box, Roll }

public enum ItemStatus { Active, Inactive }

public enum MovementType { Receipt, Issue, TransferIn, TransferOut, Adjustment }

public enum TransferStatus { Draft, Completed, Cancelled }

public enum CountStatus { Draft, Completed, Cancelled }

/// <summary>A physical location that holds stock: a main store, a site store or transit.</summary>
public sealed class Store : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public StoreKind Kind { get; set; } = StoreKind.Other;
    public StoreStatus Status { get; set; } = StoreStatus.Active;
    public string? Location { get; set; }
    public string? Notes { get; set; }

    public static Store Create(
        string number,
        string name,
        StoreKind kind,
        string? location,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("store.number.required", "A store number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("store.name.required", "A store name is required.");

        return new Store
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Kind = kind,
            Status = StoreStatus.Active,
            Location = Clean(location),
            Notes = Clean(notes)
        };
    }

    public void Update(string name, StoreKind kind, StoreStatus status, string? location, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("store.name.required", "A store name is required.");

        Name = name.Trim();
        Kind = kind;
        Status = status;
        Location = Clean(location);
        Notes = Clean(notes);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>A stock-keeping unit held across one or more stores.</summary>
public sealed class InventoryItem : AggregateRoot
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ItemCategory Category { get; set; } = ItemCategory.Other;
    public ItemUnit Unit { get; set; } = ItemUnit.Each;
    public decimal ReorderLevel { get; set; }
    public decimal UnitCost { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Active;
    public string? Notes { get; set; }

    public static InventoryItem Create(
        string code,
        string name,
        ItemCategory category,
        ItemUnit unit,
        decimal reorderLevel,
        decimal unitCost,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("item.code.required", "An item code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("item.name.required", "An item name is required.");
        if (reorderLevel < 0)
            throw new DomainException("item.reorder.invalid", "The reorder level cannot be negative.");
        if (unitCost < 0)
            throw new DomainException("item.cost.invalid", "The unit cost cannot be negative.");

        return new InventoryItem
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = category,
            Unit = unit,
            ReorderLevel = Round(reorderLevel),
            UnitCost = Round(unitCost),
            Status = ItemStatus.Active,
            Notes = Store.Clean(notes)
        };
    }

    public void Update(
        string name,
        ItemCategory category,
        ItemUnit unit,
        decimal reorderLevel,
        decimal unitCost,
        ItemStatus status,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("item.name.required", "An item name is required.");
        if (reorderLevel < 0)
            throw new DomainException("item.reorder.invalid", "The reorder level cannot be negative.");
        if (unitCost < 0)
            throw new DomainException("item.cost.invalid", "The unit cost cannot be negative.");

        Name = name.Trim();
        Category = category;
        Unit = unit;
        ReorderLevel = Round(reorderLevel);
        UnitCost = Round(unitCost);
        Status = status;
        Notes = Store.Clean(notes);
    }

    internal static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Immutable stock ledger entry. <see cref="Quantity"/> is signed: positive increases stock,
/// negative decreases it. Receipts and transfer-ins are positive; issues and transfer-outs are
/// negative; adjustments may be either.
/// </summary>
public sealed class StockMovement : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid ItemId { get; set; }
    public Guid StoreId { get; set; }
    public MovementType Type { get; set; } = MovementType.Adjustment;
    public decimal Quantity { get; set; }
    public DateOnly Date { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }

    public InventoryItem? Item { get; set; }
    public Store? Store { get; set; }

    public bool IsInbound => Quantity > 0;

    public static StockMovement Create(
        string number,
        Guid itemId,
        Guid storeId,
        MovementType type,
        decimal quantity,
        DateOnly date,
        string? reference,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("movement.number.required", "A movement number is required.");
        if (itemId == Guid.Empty)
            throw new DomainException("movement.item.required", "A movement needs an item.");
        if (storeId == Guid.Empty)
            throw new DomainException("movement.store.required", "A movement needs a store.");
        if (quantity == 0)
            throw new DomainException("movement.quantity.invalid", "A movement quantity cannot be zero.");

        if (type is MovementType.Receipt or MovementType.TransferIn && quantity < 0)
            throw new DomainException("movement.quantity.direction",
                "A receipt or transfer-in must increase stock.");
        if (type is MovementType.Issue or MovementType.TransferOut && quantity > 0)
            throw new DomainException("movement.quantity.direction",
                "An issue or transfer-out must decrease stock.");

        return new StockMovement
        {
            Number = number.Trim().ToUpperInvariant(),
            ItemId = itemId,
            StoreId = storeId,
            Type = type,
            Quantity = InventoryItem.Round(quantity),
            Date = date,
            Reference = Store.Clean(reference),
            Notes = Store.Clean(notes)
        };
    }

    /// <summary>Creates the outbound and inbound legs of a store transfer.</summary>
    public static (StockMovement Out, StockMovement In) ForTransfer(
        string outNumber,
        string inNumber,
        Guid itemId,
        Guid fromStoreId,
        Guid toStoreId,
        decimal quantity,
        DateOnly date,
        string reference)
    {
        if (quantity <= 0)
            throw new DomainException("movement.quantity.invalid", "A transfer quantity must be greater than zero.");

        var outbound = Create(outNumber, itemId, fromStoreId, MovementType.TransferOut,
            -quantity, date, reference, "Transfer out");
        var inbound = Create(inNumber, itemId, toStoreId, MovementType.TransferIn,
            quantity, date, reference, "Transfer in");
        return (outbound, inbound);
    }
}

/// <summary>A store-to-store transfer. Completing it writes an outbound and inbound movement per line.</summary>
public sealed class StockTransfer : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid FromStoreId { get; set; }
    public Guid ToStoreId { get; set; }
    public DateOnly Date { get; set; }
    public TransferStatus Status { get; set; } = TransferStatus.Draft;
    public string? Notes { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public ICollection<StockTransferLine> Lines { get; set; } = [];

    public static StockTransfer Create(
        string number,
        Guid fromStoreId,
        Guid toStoreId,
        DateOnly date,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("transfer.number.required", "A transfer number is required.");
        if (fromStoreId == Guid.Empty || toStoreId == Guid.Empty)
            throw new DomainException("transfer.stores.required", "A transfer needs a source and destination store.");
        if (fromStoreId == toStoreId)
            throw new DomainException("transfer.stores.same", "The source and destination stores must differ.");

        return new StockTransfer
        {
            Number = number.Trim().ToUpperInvariant(),
            FromStoreId = fromStoreId,
            ToStoreId = toStoreId,
            Date = date,
            Status = TransferStatus.Draft,
            Notes = Store.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<StockTransferLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.StockTransferId = Id;
            Lines.Add(line);
        }

        if (Lines.Count == 0)
            throw new DomainException("transfer.lines.required", "A transfer needs at least one line.");
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != TransferStatus.Draft)
            throw new DomainException("transfer.not_draft", "Only a draft transfer can be completed.");
        if (Lines.Count == 0)
            throw new DomainException("transfer.lines.required", "A transfer needs at least one line.");

        Status = TransferStatus.Completed;
        CompletedAt = now;
    }

    public void Cancel()
    {
        if (Status != TransferStatus.Draft)
            throw new DomainException("transfer.not_draft", "Only a draft transfer can be cancelled.");
        Status = TransferStatus.Cancelled;
    }
}

public sealed class StockTransferLine : Entity
{
    public Guid StockTransferId { get; set; }
    public Guid ItemId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }

    public StockTransfer? StockTransfer { get; set; }

    public static StockTransferLine Create(Guid itemId, string description, decimal quantity)
    {
        if (itemId == Guid.Empty)
            throw new DomainException("transfer.line.item", "A transfer line must reference an item.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("transfer.line.description", "A transfer line needs a description.");
        if (quantity <= 0)
            throw new DomainException("transfer.line.quantity", "A transfer quantity must be greater than zero.");

        return new StockTransferLine
        {
            ItemId = itemId,
            Description = description.Trim(),
            Quantity = InventoryItem.Round(quantity)
        };
    }
}

/// <summary>A stock take. Completing it posts an adjustment for each counted line's variance.</summary>
public sealed class StockCount : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public DateOnly Date { get; set; }
    public CountStatus Status { get; set; } = CountStatus.Draft;
    public string? Notes { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public ICollection<StockCountLine> Lines { get; set; } = [];

    public static StockCount Create(string number, Guid storeId, DateOnly date, string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("count.number.required", "A stock count number is required.");
        if (storeId == Guid.Empty)
            throw new DomainException("count.store.required", "A stock count needs a store.");

        return new StockCount
        {
            Number = number.Trim().ToUpperInvariant(),
            StoreId = storeId,
            Date = date,
            Status = CountStatus.Draft,
            Notes = Store.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<StockCountLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.StockCountId = Id;
            Lines.Add(line);
        }

        if (Lines.Count == 0)
            throw new DomainException("count.lines.required", "A stock count needs at least one line.");
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != CountStatus.Draft)
            throw new DomainException("count.not_draft", "Only a draft stock count can be completed.");
        if (Lines.Count == 0)
            throw new DomainException("count.lines.required", "A stock count needs at least one line.");

        Status = CountStatus.Completed;
        CompletedAt = now;
    }

    public void Cancel()
    {
        if (Status != CountStatus.Draft)
            throw new DomainException("count.not_draft", "Only a draft stock count can be cancelled.");
        Status = CountStatus.Cancelled;
    }
}

public sealed class StockCountLine : Entity
{
    public Guid StockCountId { get; set; }
    public Guid ItemId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }

    public StockCount? StockCount { get; set; }

    public decimal Variance => InventoryItem.Round(CountedQuantity - SystemQuantity);

    public static StockCountLine Create(Guid itemId, string description, decimal systemQuantity, decimal countedQuantity)
    {
        if (itemId == Guid.Empty)
            throw new DomainException("count.line.item", "A count line must reference an item.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("count.line.description", "A count line needs a description.");
        if (countedQuantity < 0)
            throw new DomainException("count.line.quantity", "A counted quantity cannot be negative.");
        if (systemQuantity < 0)
            throw new DomainException("count.line.system", "A system quantity cannot be negative.");

        return new StockCountLine
        {
            ItemId = itemId,
            Description = description.Trim(),
            SystemQuantity = InventoryItem.Round(systemQuantity),
            CountedQuantity = InventoryItem.Round(countedQuantity)
        };
    }
}
