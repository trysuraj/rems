using Rems.Modules.Inventory.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class StoreTests
{
    [Fact]
    public void Create_normalises_the_number_and_defaults_to_active()
    {
        var store = Store.Create(" str-0001 ", " Central Warehouse ", StoreKind.Main,
            " Plot 7, Nyerere Road ", " Primary receiving store ");

        Assert.Equal("STR-0001", store.Number);
        Assert.Equal("Central Warehouse", store.Name);
        Assert.Equal(StoreKind.Main, store.Kind);
        Assert.Equal(StoreStatus.Active, store.Status);
        Assert.Equal("Plot 7, Nyerere Road", store.Location);
        Assert.Equal("Primary receiving store", store.Notes);
    }

    [Fact]
    public void Create_requires_a_number_and_a_name()
    {
        Assert.Equal("store.number.required", Assert.Throws<DomainException>(() => Store.Create(
            " ", "Central", StoreKind.Main, null, null)).Code);

        Assert.Equal("store.name.required", Assert.Throws<DomainException>(() => Store.Create(
            "STR-0001", " ", StoreKind.Main, null, null)).Code);
    }

    [Fact]
    public void Update_changes_kind_and_status_and_clears_blank_optional_fields()
    {
        var store = Store.Create("STR-0002", "Palm Grove", StoreKind.Site, "Mbezi", "Staging");

        store.Update(" Palm Grove Site Store ", StoreKind.Site, StoreStatus.Inactive, " ", "  ");

        Assert.Equal("Palm Grove Site Store", store.Name);
        Assert.Equal(StoreStatus.Inactive, store.Status);
        Assert.Null(store.Location);
        Assert.Null(store.Notes);
    }

    [Fact]
    public void Update_rejects_a_blank_name()
    {
        var store = Store.Create("STR-0003", "Kigamboni", StoreKind.Site, null, null);

        Assert.Equal("store.name.required", Assert.Throws<DomainException>(() =>
            store.Update(" ", StoreKind.Site, StoreStatus.Active, null, null)).Code);
    }
}

public class InventoryItemTests
{
    [Fact]
    public void Create_normalises_the_code_and_defaults_to_active()
    {
        var item = InventoryItem.Create(" itm-0001 ", " Cement 50kg bags ", ItemCategory.Materials,
            ItemUnit.Bag, 400m, 12.5m, " OPC cement ");

        Assert.Equal("ITM-0001", item.Code);
        Assert.Equal("Cement 50kg bags", item.Name);
        Assert.Equal(ItemCategory.Materials, item.Category);
        Assert.Equal(ItemUnit.Bag, item.Unit);
        Assert.Equal(400m, item.ReorderLevel);
        Assert.Equal(12.5m, item.UnitCost);
        Assert.Equal(ItemStatus.Active, item.Status);
        Assert.Equal("OPC cement", item.Notes);
    }

    [Fact]
    public void Create_requires_a_code_and_a_name()
    {
        Assert.Equal("item.code.required", Assert.Throws<DomainException>(() => InventoryItem.Create(
            " ", "Cement", ItemCategory.Materials, ItemUnit.Bag, 0m, 1m, null)).Code);

        Assert.Equal("item.name.required", Assert.Throws<DomainException>(() => InventoryItem.Create(
            "ITM-0001", " ", ItemCategory.Materials, ItemUnit.Bag, 0m, 1m, null)).Code);
    }

    [Fact]
    public void Reorder_level_and_unit_cost_cannot_be_negative()
    {
        Assert.Equal("item.reorder.invalid", Assert.Throws<DomainException>(() => InventoryItem.Create(
            "ITM-0001", "Cement", ItemCategory.Materials, ItemUnit.Bag, -1m, 1m, null)).Code);

        Assert.Equal("item.cost.invalid", Assert.Throws<DomainException>(() => InventoryItem.Create(
            "ITM-0001", "Cement", ItemCategory.Materials, ItemUnit.Bag, 0m, -1m, null)).Code);
    }

    [Fact]
    public void Update_changes_status_and_trims_values()
    {
        var item = InventoryItem.Create("ITM-0002", "Sand", ItemCategory.Materials,
            ItemUnit.Tonne, 40m, 28m, null);

        item.Update(" River sand ", ItemCategory.Materials, ItemUnit.Tonne,
            55m, 30m, ItemStatus.Inactive, "   ");

        Assert.Equal("River sand", item.Name);
        Assert.Equal(55m, item.ReorderLevel);
        Assert.Equal(30m, item.UnitCost);
        Assert.Equal(ItemStatus.Inactive, item.Status);
        Assert.Null(item.Notes);
    }
}

public class StockMovementTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public void Receipts_are_inbound_and_carry_a_positive_quantity()
    {
        var movement = StockMovement.Create(" mov-2026-0001 ", Guid.NewGuid(), Guid.NewGuid(),
            MovementType.Receipt, 25m, Today, " GRN-1 ", " Delivery ");

        Assert.Equal("MOV-2026-0001", movement.Number);
        Assert.Equal(25m, movement.Quantity);
        Assert.True(movement.IsInbound);
        Assert.Equal("GRN-1", movement.Reference);
    }

    [Fact]
    public void Issues_are_outbound_and_carry_a_negative_quantity()
    {
        var movement = StockMovement.Create("MOV-2026-0002", Guid.NewGuid(), Guid.NewGuid(),
            MovementType.Issue, -10m, Today, null, null);

        Assert.Equal(-10m, movement.Quantity);
        Assert.False(movement.IsInbound);
    }

    [Fact]
    public void Direction_must_match_the_movement_type()
    {
        Assert.Equal("movement.quantity.direction", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-1", Guid.NewGuid(), Guid.NewGuid(),
                MovementType.Receipt, -1m, Today, null, null)).Code);

        Assert.Equal("movement.quantity.direction", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-2", Guid.NewGuid(), Guid.NewGuid(),
                MovementType.Issue, 1m, Today, null, null)).Code);

        Assert.Equal("movement.quantity.direction", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-3", Guid.NewGuid(), Guid.NewGuid(),
                MovementType.TransferOut, 1m, Today, null, null)).Code);
    }

    [Fact]
    public void Zero_quantities_and_missing_references_are_rejected()
    {
        Assert.Equal("movement.quantity.invalid", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-1", Guid.NewGuid(), Guid.NewGuid(),
                MovementType.Adjustment, 0m, Today, null, null)).Code);

        Assert.Equal("movement.item.required", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-1", Guid.Empty, Guid.NewGuid(),
                MovementType.Receipt, 1m, Today, null, null)).Code);

        Assert.Equal("movement.store.required", Assert.Throws<DomainException>(() =>
            StockMovement.Create("MOV-1", Guid.NewGuid(), Guid.Empty,
                MovementType.Receipt, 1m, Today, null, null)).Code);
    }

    [Fact]
    public void Adjustments_keep_their_sign()
    {
        var up = StockMovement.Create("MOV-1", Guid.NewGuid(), Guid.NewGuid(),
            MovementType.Adjustment, 3m, Today, null, null);
        var down = StockMovement.Create("MOV-2", Guid.NewGuid(), Guid.NewGuid(),
            MovementType.Adjustment, -3m, Today, null, null);

        Assert.Equal(3m, up.Quantity);
        Assert.Equal(-3m, down.Quantity);
    }

    [Fact]
    public void Transfer_creates_paired_outbound_and_inbound_legs()
    {
        var itemId = Guid.NewGuid();
        var fromStore = Guid.NewGuid();
        var toStore = Guid.NewGuid();

        var (outbound, inbound) = StockMovement.ForTransfer(
            "MOV-10", "MOV-11", itemId, fromStore, toStore, 40m, Today, "TRF-2026-0001");

        Assert.Equal(MovementType.TransferOut, outbound.Type);
        Assert.Equal(-40m, outbound.Quantity);
        Assert.Equal(fromStore, outbound.StoreId);
        Assert.Equal(MovementType.TransferIn, inbound.Type);
        Assert.Equal(40m, inbound.Quantity);
        Assert.Equal(toStore, inbound.StoreId);
        Assert.Equal("TRF-2026-0001", outbound.Reference);
        Assert.Equal("TRF-2026-0001", inbound.Reference);
    }

    [Fact]
    public void Transfer_requires_a_positive_quantity()
    {
        Assert.Equal("movement.quantity.invalid", Assert.Throws<DomainException>(() =>
            StockMovement.ForTransfer("MOV-10", "MOV-11", Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), 0m, Today, "TRF-1")).Code);
    }
}

public class StockTransferTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static StockTransfer NewTransfer()
    {
        var transfer = StockTransfer.Create(" trf-2026-0001 ", Guid.NewGuid(), Guid.NewGuid(),
            Today, " Phase 2 materials ");
        transfer.ReplaceLines([
            StockTransferLine.Create(Guid.NewGuid(), "Cement", 40m),
            StockTransferLine.Create(Guid.NewGuid(), "Sand", 5m)
        ]);
        return transfer;
    }

    [Fact]
    public void Create_normalises_the_number_and_starts_as_draft()
    {
        var transfer = NewTransfer();

        Assert.Equal("TRF-2026-0001", transfer.Number);
        Assert.Equal(TransferStatus.Draft, transfer.Status);
        Assert.Equal(2, transfer.Lines.Count);
        Assert.Equal("Phase 2 materials", transfer.Notes);
    }

    [Fact]
    public void Source_and_destination_stores_must_differ()
    {
        var storeId = Guid.NewGuid();

        Assert.Equal("transfer.stores.same", Assert.Throws<DomainException>(() =>
            StockTransfer.Create("TRF-1", storeId, storeId, Today, null)).Code);
    }

    [Fact]
    public void Transfer_requires_at_least_one_line()
    {
        var transfer = StockTransfer.Create("TRF-1", Guid.NewGuid(), Guid.NewGuid(), Today, null);

        Assert.Equal("transfer.lines.required",
            Assert.Throws<DomainException>(() => transfer.ReplaceLines([])).Code);
    }

    [Fact]
    public void Complete_freezes_the_transfer_and_cannot_be_repeated()
    {
        var transfer = NewTransfer();

        transfer.Complete(Now);

        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal(Now, transfer.CompletedAt);
        Assert.Equal("transfer.not_draft",
            Assert.Throws<DomainException>(() => transfer.Complete(Now)).Code);
    }

    [Fact]
    public void Cancel_only_applies_to_drafts()
    {
        var draft = NewTransfer();
        draft.Cancel();
        Assert.Equal(TransferStatus.Cancelled, draft.Status);

        var completed = NewTransfer();
        completed.Complete(Now);
        Assert.Equal("transfer.not_draft",
            Assert.Throws<DomainException>(completed.Cancel).Code);
    }

    [Fact]
    public void Line_inputs_are_validated()
    {
        Assert.Equal("transfer.line.item", Assert.Throws<DomainException>(() =>
            StockTransferLine.Create(Guid.Empty, "Cement", 1m)).Code);

        Assert.Equal("transfer.line.description", Assert.Throws<DomainException>(() =>
            StockTransferLine.Create(Guid.NewGuid(), " ", 1m)).Code);

        Assert.Equal("transfer.line.quantity", Assert.Throws<DomainException>(() =>
            StockTransferLine.Create(Guid.NewGuid(), "Cement", 0m)).Code);
    }
}

public class StockCountTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static StockCount NewCount()
    {
        var count = StockCount.Create(" cnt-2026-0001 ", Guid.NewGuid(), Today, " Quarterly count ");
        count.ReplaceLines([
            StockCountLine.Create(Guid.NewGuid(), "Cement", 100m, 98m),
            StockCountLine.Create(Guid.NewGuid(), "Sand", 20m, 20m)
        ]);
        return count;
    }

    [Fact]
    public void Create_normalises_the_number_and_starts_as_draft()
    {
        var count = NewCount();

        Assert.Equal("CNT-2026-0001", count.Number);
        Assert.Equal(CountStatus.Draft, count.Status);
        Assert.Equal(2, count.Lines.Count);
        Assert.Equal("Quarterly count", count.Notes);
    }

    [Fact]
    public void Count_requires_a_store()
    {
        Assert.Equal("count.store.required", Assert.Throws<DomainException>(() =>
            StockCount.Create("CNT-1", Guid.Empty, Today, null)).Code);
    }

    [Fact]
    public void Variance_is_the_difference_between_counted_and_system_quantity()
    {
        var line = StockCountLine.Create(Guid.NewGuid(), "Cement", 100m, 98m);

        Assert.Equal(-2m, line.Variance);
    }

    [Fact]
    public void Complete_freezes_the_count_and_cannot_be_repeated()
    {
        var count = NewCount();

        count.Complete(Now);

        Assert.Equal(CountStatus.Completed, count.Status);
        Assert.Equal(Now, count.CompletedAt);
        Assert.Equal("count.not_draft",
            Assert.Throws<DomainException>(() => count.Complete(Now)).Code);
    }

    [Fact]
    public void Cancel_only_applies_to_drafts()
    {
        var draft = NewCount();
        draft.Cancel();
        Assert.Equal(CountStatus.Cancelled, draft.Status);

        var completed = NewCount();
        completed.Complete(Now);
        Assert.Equal("count.not_draft",
            Assert.Throws<DomainException>(completed.Cancel).Code);
    }

    [Fact]
    public void Count_requires_at_least_one_line()
    {
        var count = StockCount.Create("CNT-1", Guid.NewGuid(), Today, null);

        Assert.Equal("count.lines.required",
            Assert.Throws<DomainException>(() => count.ReplaceLines([])).Code);
    }

    [Fact]
    public void Line_inputs_are_validated()
    {
        Assert.Equal("count.line.item", Assert.Throws<DomainException>(() =>
            StockCountLine.Create(Guid.Empty, "Cement", 1m, 1m)).Code);

        Assert.Equal("count.line.description", Assert.Throws<DomainException>(() =>
            StockCountLine.Create(Guid.NewGuid(), " ", 1m, 1m)).Code);

        Assert.Equal("count.line.quantity", Assert.Throws<DomainException>(() =>
            StockCountLine.Create(Guid.NewGuid(), "Cement", 1m, -1m)).Code);

        Assert.Equal("count.line.system", Assert.Throws<DomainException>(() =>
            StockCountLine.Create(Guid.NewGuid(), "Cement", -1m, 1m)).Code);
    }
}
