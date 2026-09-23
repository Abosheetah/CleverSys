using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class ItemTests
{
    [Fact]
    public void Create_TrimsCodeAndName()
    {
        var item = Item.Create("  ITM-1  ", "  شامبو  ", 10m, 20m);

        Assert.Equal("ITM-1", item.Code);
        Assert.Equal("شامبو", item.Name);
        Assert.Equal(10m, item.PurchaseUnitCost);
        Assert.Equal(20m, item.DefaultSellingPrice);
        Assert.True(item.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankCode_ShouldThrow(string code)
    {
        Assert.Throws<ArgumentException>(() => Item.Create(code, "شامبو"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_ShouldThrow(string name)
    {
        Assert.Throws<ArgumentException>(() => Item.Create("ITM-1", name));
    }

    [Fact]
    public void Create_WithNegativeCost_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Item.Create("ITM-1", "شامبو", purchaseUnitCost: -1m));
    }

    [Fact]
    public void Create_WithNegativeSellingPrice_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Item.Create("ITM-1", "شامبو", defaultSellingPrice: -5m));
    }

    [Fact]
    public void Create_WithExpiryBeforeProduction_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            Item.Create("ITM-1", "شامبو",
                productionDate: new DateOnly(2026, 6, 1),
                expiryDate: new DateOnly(2026, 5, 1)));
    }

    [Fact]
    public void SetDates_WithExpiryBeforeProduction_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        Assert.Throws<ArgumentException>(() =>
            item.SetDates(new DateOnly(2026, 6, 1), new DateOnly(2026, 5, 1)));
        Assert.Null(item.ProductionDate);
    }

    [Fact]
    public void SetDates_Valid_UpdatesAndTouches()
    {
        var item = Item.Create("ITM-1", "شامبو");
        item.SetDates(new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        Assert.Equal(new DateOnly(2026, 1, 1), item.ProductionDate);
        Assert.Equal(new DateOnly(2027, 1, 1), item.ExpiryDate);
        Assert.NotNull(item.ModifiedAt);
    }

    [Fact]
    public void SetPrices_Negative_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        Assert.Throws<ArgumentOutOfRangeException>(() => item.SetPrices(10m, -1m));
    }

    [Fact]
    public void SetPrices_UpdatesCostAndPrices()
    {
        var item = Item.Create("ITM-1", "شامبو");
        item.SetPrices(15m, 30m, 28m);

        Assert.Equal(15m, item.PurchaseUnitCost);
        Assert.Equal(30m, item.DefaultSellingPrice);
        Assert.Equal(28m, item.FinalSellingPrice);
    }

    [Fact]
    public void AddUnit_FirstUnitMustBeBaseUnit_WithConversionOne()
    {
        var item = Item.Create("ITM-1", "شامبو");

        Assert.Throws<InvalidOperationException>(() => item.AddUnit(Guid.NewGuid(), 6m, 10m, 20m));

        var baseUnit = item.AddUnit(Guid.NewGuid(), 1m, 10m, 20m);
        Assert.Equal(1m, baseUnit.ConversionFactor);
        Assert.Single(item.Units);
    }

    [Fact]
    public void AddUnit_DuplicateUnitOfMeasure_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var unitId = Guid.NewGuid();
        item.AddUnit(unitId, 1m, 10m, 20m);

        Assert.Throws<InvalidOperationException>(() => item.AddUnit(unitId, 2m, 12m, 22m));
        Assert.Single(item.Units);
    }

    [Fact]
    public void AddBarcode_Duplicate_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");

        item.AddBarcode("6291001234567");
        Assert.Throws<InvalidOperationException>(() => item.AddBarcode("6291001234567"));
    }

    [Fact]
    public void AddBarcode_Primary_ResetsOtherPrimaryBarcodes()
    {
        var item = Item.Create("ITM-1", "شامبو");

        var first = item.AddBarcode("6291000000001", isPrimary: true);
        var second = item.AddBarcode("6291000000002", isPrimary: true);

        Assert.True(second.IsPrimary);
        Assert.False(first.IsPrimary);
    }

    [Fact]
    public void SetPrimaryBarcode_MakesTargetTheOnlyPrimary()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var first = item.AddBarcode("6291000000001", isPrimary: true);
        var second = item.AddBarcode("6291000000002");

        var promoted = item.SetPrimaryBarcode(second.Id);

        Assert.Same(second, promoted);
        Assert.True(second.IsPrimary);
        Assert.False(first.IsPrimary);
    }

    [Fact]
    public void SetPrimaryBarcode_UnknownBarcode_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        item.AddBarcode("6291000000001");

        Assert.Throws<InvalidOperationException>(() => item.SetPrimaryBarcode(Guid.NewGuid()));
    }

    [Fact]
    public void EnsurePrimaryBarcodeOrDefault_WithoutBarcodes_CreatesSkuPrimary()
    {
        var item = Item.Create("ITM-1", "شامبو");

        var primary = item.EnsurePrimaryBarcodeOrDefault("ITM-1");

        Assert.Equal("ITM-1", primary.Barcode);
        Assert.True(primary.IsPrimary);
        Assert.Single(item.Barcodes);
    }

    [Fact]
    public void EnsurePrimaryBarcodeOrDefault_WithoutPrimary_PromotesFirst()
    {
        var item = Item.Create("ITM-1", "شامبو");
        item.AddBarcode("6291000000001");

        var primary = item.EnsurePrimaryBarcodeOrDefault("ITM-1");

        Assert.True(primary.IsPrimary);
        Assert.Equal("6291000000001", primary.Barcode);
    }

    [Fact]
    public void RemoveBarcode_RemovesExisting()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var barcode = item.AddBarcode("6291000000001");

        item.RemoveBarcode(barcode.Id);

        Assert.Empty(item.Barcodes);
    }

    [Fact]
    public void RemoveBarcode_Unknown_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        item.AddBarcode("6291000000001");

        Assert.Throws<InvalidOperationException>(() => item.RemoveBarcode(Guid.NewGuid()));
    }

    [Fact]
    public void AddStock_DuplicateWarehouse_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 10m);

        Assert.Throws<InvalidOperationException>(() => item.AddStock(warehouseId, openingQuantity: 5m));
        Assert.Single(item.Stocks);
    }

    [Fact]
    public void AdjustStock_MovesQuantityAndRaisesDomainEvent()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 10m);

        item.AdjustStock(warehouseId, -4m, StockMovementType.SalesIssue, reference: "S-0001");

        Assert.Equal(6m, item.Stocks.Single().Quantity);
        Assert.Contains(item.DomainEvents, e => e is StockAdjustedDomainEvent
            && ((StockAdjustedDomainEvent)e).QuantityDelta == -4m
            && ((StockAdjustedDomainEvent)e).Reference == "S-0001");
        item.ClearDomainEvents();
        Assert.Empty(item.DomainEvents);
    }

    [Fact]
    public void AdjustStock_BelowZero_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 3m);

        Assert.Throws<InvalidOperationException>(() =>
            item.AdjustStock(warehouseId, -5m, StockMovementType.SalesIssue));
    }

    [Fact]
    public void AllocateStock_DecreasesAvailableQuantity()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 10m);

        item.AllocateStock(warehouseId, 4m);

        Assert.Equal(6m, item.Stocks.Single().AvailableQuantity);
        Assert.Equal(4m, item.Stocks.Single().AllocatedQuantity);
    }

    [Fact]
    public void AllocateStock_ExceedingAvailable_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 2m);

        Assert.Throws<InvalidOperationException>(() => item.AllocateStock(warehouseId, 5m));
    }

    [Fact]
    public void ReleaseAllocatedStock_RestoresAvailableQuantity()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 10m);
        item.AllocateStock(warehouseId, 6m);

        item.ReleaseAllocatedStock(warehouseId, 4m);

        Assert.Equal(8m, item.Stocks.Single().AvailableQuantity);
        Assert.Equal(2m, item.Stocks.Single().AllocatedQuantity);
    }

    [Fact]
    public void ReleaseAllocatedStock_ExceedingAllocated_ShouldThrow()
    {
        var item = Item.Create("ITM-1", "شامبو");
        var warehouseId = Guid.NewGuid();
        item.AddStock(warehouseId, openingQuantity: 10m);
        item.AllocateStock(warehouseId, 2m);

        Assert.Throws<InvalidOperationException>(() => item.ReleaseAllocatedStock(warehouseId, 5m));
    }
}