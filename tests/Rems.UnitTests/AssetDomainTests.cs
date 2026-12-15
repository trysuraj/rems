using Rems.Modules.Assets.Domain;
using Rems.Modules.Assets.Features.Shared;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class AssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    private static Asset NewAsset(
        decimal cost = 12_000m,
        decimal salvage = 1_200m,
        int life = 5,
        DateOnly? purchased = null) =>
        Asset.Create(" ast-2024-0001 ", " Site generator ", AssetCategory.Plant,
            " Plant yard ", " Facilities ", " GEN-001 ",
            purchased ?? new DateOnly(2024, 1, 10), cost, " usd ", life, salvage, " Backup power ");

    [Fact]
    public void Create_normalises_the_register_entry_and_starts_in_service()
    {
        var asset = NewAsset();

        Assert.Equal("AST-2024-0001", asset.Number);
        Assert.Equal("Site generator", asset.Name);
        Assert.Equal(AssetCategory.Plant, asset.Category);
        Assert.Equal("Plant yard", asset.Location);
        Assert.Equal("Facilities", asset.Custodian);
        Assert.Equal("GEN-001", asset.SerialNumber);
        Assert.Equal("USD", asset.Currency);
        Assert.Equal(AssetStatus.InService, asset.Status);
        Assert.Equal("Backup power", asset.Notes);
    }

    [Fact]
    public void Create_rejects_impossible_economics()
    {
        Assert.Equal("asset.name.required", Assert.Throws<DomainException>(() =>
            Asset.Create("AST-1", " ", AssetCategory.Plant, null, null, null,
                new DateOnly(2024, 1, 1), 1_000m, "USD", 5, 0m, null)).Code);

        Assert.Equal("asset.cost.invalid", Assert.Throws<DomainException>(() =>
            Asset.Create("AST-1", "Generator", AssetCategory.Plant, null, null, null,
                new DateOnly(2024, 1, 1), 0m, "USD", 5, 0m, null)).Code);

        Assert.Equal("asset.salvage.invalid", Assert.Throws<DomainException>(() =>
            Asset.Create("AST-1", "Generator", AssetCategory.Plant, null, null, null,
                new DateOnly(2024, 1, 1), 1_000m, "USD", 5, 1_000m, null)).Code);

        Assert.Equal("asset.life.invalid", Assert.Throws<DomainException>(() =>
            Asset.Create("AST-1", "Generator", AssetCategory.Plant, null, null, null,
                new DateOnly(2024, 1, 1), 1_000m, "USD", 0, 0m, null)).Code);
    }

    [Fact]
    public void Update_is_rejected_once_the_asset_is_disposed()
    {
        var asset = NewAsset();
        asset.Update(" Generator ", AssetCategory.Plant, " New yard ", null, null,
            new DateOnly(2024, 1, 10), 13_000m, "EUR", 6, 1_500m, null);

        Assert.Equal("Generator", asset.Name);
        Assert.Equal("New yard", asset.Location);
        Assert.Equal(13_000m, asset.PurchaseCost);
        Assert.Equal("EUR", asset.Currency);

        asset.Dispose(4_000m, "Sold at auction", Now);

        Assert.Equal("asset.disposed", Assert.Throws<DomainException>(() =>
            asset.Update("Again", AssetCategory.Plant, null, null, null,
                new DateOnly(2024, 1, 10), 13_000m, "EUR", 6, 1_500m, null)).Code);
    }

    [Fact]
    public void Maintenance_lifecycle_controls_the_asset_status()
    {
        var asset = NewAsset();
        var job = asset.ScheduleMaintenance("Annual service", MaintenanceType.Preventive,
            new DateOnly(2026, 2, 1), "Cummins", 2_400m, null);

        Assert.Equal(MaintenanceStatus.Scheduled, job.Status);
        Assert.Equal(AssetStatus.InService, asset.Status);

        asset.StartMaintenance(job.Id, Now);
        Assert.Equal(MaintenanceStatus.InProgress, job.Status);
        Assert.Equal(Now, job.StartedAt);
        Assert.Equal(AssetStatus.UnderMaintenance, asset.Status);

        asset.CompleteMaintenance(job.Id, new DateOnly(2026, 1, 20), 2_550m, "Cummins", "Done");
        Assert.Equal(MaintenanceStatus.Completed, job.Status);
        Assert.Equal(2_550m, job.Cost);
        Assert.Equal(AssetStatus.InService, asset.Status);
    }

    [Fact]
    public void Maintenance_steps_require_the_previous_state()
    {
        var asset = NewAsset();
        var job = asset.ScheduleMaintenance("Annual service", MaintenanceType.Preventive,
            new DateOnly(2026, 2, 1), null, 100m, null);

        Assert.Equal("asset.maintenance.not_started", Assert.Throws<DomainException>(() =>
            asset.CompleteMaintenance(job.Id, new DateOnly(2026, 1, 20), 100m, null, null)).Code);

        job.Start(Now);
        Assert.Equal("asset.maintenance.not_scheduled", Assert.Throws<DomainException>(() =>
            job.Start(Now)).Code);
        Assert.Equal("asset.maintenance.locked", Assert.Throws<DomainException>(() =>
            job.Update("Again", MaintenanceType.Inspection, new DateOnly(2026, 3, 1), null, 0m, null)).Code);

        job.Complete(new DateOnly(2026, 1, 20), 100m, null, null);
        Assert.Equal("asset.maintenance.not_open", Assert.Throws<DomainException>(() =>
            job.Cancel()).Code);
    }

    [Fact]
    public void Cancelling_an_in_progress_job_returns_the_asset_to_service()
    {
        var asset = NewAsset();
        var job = asset.ScheduleMaintenance("Inspection", MaintenanceType.Inspection,
            new DateOnly(2026, 2, 1), null, 0m, null);
        asset.StartMaintenance(job.Id, Now);

        asset.CancelMaintenance(job.Id);

        Assert.Equal(MaintenanceStatus.Cancelled, job.Status);
        Assert.Equal(AssetStatus.InService, asset.Status);
    }

    [Fact]
    public void Disposal_is_blocked_while_maintenance_is_open()
    {
        var asset = NewAsset();
        asset.ScheduleMaintenance("Annual service", MaintenanceType.Preventive,
            new DateOnly(2026, 2, 1), null, 100m, null);

        Assert.Equal("asset.maintenance.open", Assert.Throws<DomainException>(() =>
            asset.Dispose(null, "Scrapped", Now)).Code);

        Assert.Equal("asset.disposal.reason", Assert.Throws<DomainException>(() =>
            NewAsset().Dispose(null, " ", Now)).Code);
    }

    [Fact]
    public void Disposal_records_proceeds_and_writes_off_the_book_value()
    {
        var asset = NewAsset();
        asset.Dispose(4_250.555m, " Replaced ", Now);

        Assert.Equal(AssetStatus.Disposed, asset.Status);
        Assert.Equal(Now, asset.DisposedAt);
        Assert.Equal(4_250.56m, asset.DisposalProceeds);
        Assert.Equal("Replaced", asset.DisposalReason);

        var (accumulated, netBookValue) = AssetMath.DepreciationAt(asset, new DateOnly(2026, 1, 15));
        Assert.Equal(10_800m, accumulated);
        Assert.Equal(0m, netBookValue);
    }

    [Fact]
    public void Depreciation_is_straight_line_and_capped_at_the_depreciable_base()
    {
        var asset = NewAsset(cost: 12_000m, salvage: 1_200m, life: 5,
            purchased: new DateOnly(2024, 1, 10));

        Assert.Equal(180m, AssetMath.MonthlyDepreciation(asset));

        var beforePurchase = AssetMath.DepreciationAt(asset, new DateOnly(2023, 12, 1));
        Assert.Equal(0m, beforePurchase.Accumulated);
        Assert.Equal(12_000m, beforePurchase.NetBookValue);

        var firstYear = AssetMath.DepreciationAt(asset, new DateOnly(2025, 1, 10));
        Assert.Equal(2_160m, firstYear.Accumulated);
        Assert.Equal(9_840m, firstYear.NetBookValue);

        var atEnd = AssetMath.DepreciationAt(asset, new DateOnly(2032, 1, 10));
        Assert.Equal(10_800m, atEnd.Accumulated);
        Assert.Equal(1_200m, atEnd.NetBookValue);
    }

    [Fact]
    public void Monthly_depreciation_rounds_to_two_decimals()
    {
        var asset = NewAsset(cost: 10_000m, salvage: 0m, life: 7,
            purchased: new DateOnly(2026, 1, 1));

        Assert.Equal(119.05m, AssetMath.MonthlyDepreciation(asset));
    }
}
