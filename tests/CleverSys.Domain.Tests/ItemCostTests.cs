using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// متوسط التكلفة المرجّح وآخر سعر شراء على الصنف (المرحلة 1 — التكلفة).
/// </summary>
public sealed class ItemCostTests
{
    private static readonly Guid PieceUnitId = Guid.NewGuid();
    private static readonly Guid CartonUnitId = Guid.NewGuid();

    private static Item NewItem(decimal purchaseUnitCost = 0m)
        => Item.Create("ITM-COST", "صنف تكلفة", purchaseUnitCost, 100m);

    [Fact]
    public void NewItem_StartsWithZeroAverageCost()
    {
        var item = NewItem(10m);

        Assert.Equal(0m, item.AverageCost);
        Assert.Equal(0m, item.LastPurchaseCost);
        Assert.Null(item.LastPurchaseAt);
    }

    [Fact]
    public void ApplyPurchaseCost_OnEmptyStock_SetsCostToInvoiceCost()
    {
        var item = NewItem();
        var at = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

        item.ApplyPurchaseCost(quantityOnHandBefore: 0m, receivedQuantity: 10m, unitCost: 10m, at: at);

        Assert.Equal(10m, item.AverageCost);
        Assert.Equal(10m, item.LastPurchaseCost);
        Assert.Equal(at, item.LastPurchaseAt);
    }

    [Fact]
    public void ApplyPurchaseCost_WeightedAverage_AcrossTwoReceipts()
    {
        var item = NewItem();

        item.ApplyPurchaseCost(0m, 10m, 10m, new DateTime(2026, 12, 12));
        item.ApplyPurchaseCost(10m, 10m, 20m, new DateTime(2026, 12, 13));

        Assert.Equal(15m, item.AverageCost);
        Assert.Equal(20m, item.LastPurchaseCost);
    }

    [Fact]
    public void ApplyPurchaseCost_WeightsByExistingStock()
    {
        var item = NewItem();
        item.ApplyPurchaseCost(0m, 30m, 10m, new DateTime(2026, 12, 12));

        item.ApplyPurchaseCost(30m, 10m, 30m, new DateTime(2026, 12, 13));

        // (30×10 + 10×30) ÷ 40 = 15
        Assert.Equal(15m, item.AverageCost);
    }

    [Fact]
    public void ApplyPurchaseCost_SyncsUnitCostsByConversionFactor()
    {
        var item = NewItem();
        item.AddUnit(PieceUnitId, conversionFactor: 1m, purchaseCost: 0m, defaultSellingPrice: 100m);
        item.AddUnit(CartonUnitId, conversionFactor: 12m, purchaseCost: 0m, defaultSellingPrice: 1200m);

        item.ApplyPurchaseCost(0m, 12m, 10m, new DateTime(2026, 12, 12));

        var piece = item.Units.Single(u => u.UnitOfMeasureId == PieceUnitId);
        var carton = item.Units.Single(u => u.UnitOfMeasureId == CartonUnitId);

        Assert.Equal(10m, piece.PurchaseCost);
        Assert.Equal(120m, carton.PurchaseCost);
    }

    [Fact]
    public void ApplyPurchaseCost_WithZeroQuantity_Throws()
    {
        var item = NewItem();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            item.ApplyPurchaseCost(0m, 0m, 10m, DateTime.UtcNow));
    }

    [Fact]
    public void ApplyPurchaseCost_WithNegativeCost_Throws()
    {
        var item = NewItem();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            item.ApplyPurchaseCost(0m, 1m, -1m, DateTime.UtcNow));
    }

    [Fact]
    public void ApplyPurchaseCost_WithNegativeStockBefore_Throws()
    {
        var item = NewItem();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            item.ApplyPurchaseCost(-5m, 1m, 10m, DateTime.UtcNow));
    }

    [Fact]
    public void ReversePurchaseCost_RemovesPortionFromAverage()
    {
        var item = NewItem();
        item.ApplyPurchaseCost(0m, 10m, 10m, new DateTime(2026, 12, 12));
        item.ApplyPurchaseCost(10m, 10m, 20m, new DateTime(2026, 12, 13));

        // رصيد 20 بمتوسط 15، نرجّع 10 بتكلفة 20 → (20×15 − 10×20) ÷ 10 = 10
        item.ReversePurchaseCost(quantityOnHandBefore: 20m, returnedQuantity: 10m, unitCost: 20m);

        Assert.Equal(10m, item.AverageCost);
    }

    [Fact]
    public void ReversePurchaseCost_WhenStockFallsToZero_KeepsAverage()
    {
        var item = NewItem();
        item.ApplyPurchaseCost(0m, 10m, 10m, new DateTime(2026, 12, 12));

        item.ReversePurchaseCost(quantityOnHandBefore: 10m, returnedQuantity: 10m, unitCost: 10m);

        Assert.Equal(10m, item.AverageCost);
    }

    [Fact]
    public void ReversePurchaseCost_WithZeroQuantity_Throws()
    {
        var item = NewItem();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            item.ReversePurchaseCost(10m, 0m, 10m));
    }

    [Fact]
    public void ApplyPurchaseCost_WithOpeningStock_UsesPurchaseCostAsStartingAverage()
    {
        // سيناريو محمد: صنف رصيده الافتتاحي 10 بتكلفة 5، وفاتورة شراء 10 بسعر 5.5.
        // المتوقع (10 × 5 + 10 × 5.5) ÷ 20 = 5.25
        var item = NewItem(5m);

        item.ApplyPurchaseCost(quantityOnHandBefore: 10m, receivedQuantity: 10m, unitCost: 5.5m, at: new DateTime(2026, 12, 12));

        Assert.Equal(5.25m, item.AverageCost);
        Assert.Equal(5.5m, item.LastPurchaseCost);
    }

    [Fact]
    public void ApplyPurchaseCost_WithExistingStockAndZeroAverage_FallsBackToPurchaseCost()
    {
        // صنف عنده رصيد ومتوسطه لسه صفر: لازم يبدأ من تكلفة الشراء، مش من صفر.
        var item = NewItem(4m);

        item.ApplyPurchaseCost(quantityOnHandBefore: 6m, receivedQuantity: 2m, unitCost: 8m, at: new DateTime(2026, 12, 12));

        // (6 × 4 + 2 × 8) ÷ 8 = 5
        Assert.Equal(5m, item.AverageCost);
    }

    [Fact]
    public void SeedAverageCostFromOpeningStock_SetsAverageToPurchaseCost()
    {
        var item = NewItem(5m);

        item.SeedAverageCostFromOpeningStock(openingQuantity: 10m);

        Assert.Equal(5m, item.AverageCost);
    }

    [Fact]
    public void SeedAverageCostFromOpeningStock_WithZeroQuantity_KeepsAverageZero()
    {
        var item = NewItem(5m);

        item.SeedAverageCostFromOpeningStock(openingQuantity: 0m);

        Assert.Equal(0m, item.AverageCost);
    }

    [Fact]
    public void SeedAverageCostFromOpeningStock_KeepsUnitPurchaseCostAsTyped()
    {
        var item = NewItem(5m);
        item.AddUnit(PieceUnitId, conversionFactor: 1m, purchaseCost: 7m, defaultSellingPrice: 100m);

        item.SeedAverageCostFromOpeningStock(openingQuantity: 10m);

        Assert.Equal(5m, item.AverageCost);
        Assert.Equal(7m, item.Units.Single().PurchaseCost);
    }

    [Fact]
    public void ApplyPurchaseCost_UnitCostFollowsLastPurchasePrice_NotAverage()
    {
        // سطر فاتورة شراء جديد لازم يبدأ بآخر سعر شراء (5.5)، مش بالمتوسط (5.25).
        var item = NewItem(5m);
        item.AddUnit(PieceUnitId, conversionFactor: 1m, purchaseCost: 5m, defaultSellingPrice: 100m);
        item.SeedAverageCostFromOpeningStock(openingQuantity: 10m);

        item.ApplyPurchaseCost(quantityOnHandBefore: 10m, receivedQuantity: 10m, unitCost: 5.5m, at: new DateTime(2026, 12, 12));

        Assert.Equal(5.25m, item.AverageCost);
        Assert.Equal(5.5m, item.LastPurchaseCost);
        Assert.Equal(5.5m, item.Units.Single().PurchaseCost);
    }

    [Fact]
    public void ReversePurchaseCost_WithSeededAverage_KeepsWeightedBalance()
    {
        var item = NewItem(5m);
        item.SeedAverageCostFromOpeningStock(openingQuantity: 10m);
        item.ApplyPurchaseCost(quantityOnHandBefore: 10m, receivedQuantity: 10m, unitCost: 5.5m, at: new DateTime(2026, 12, 12));

        item.ReversePurchaseCost(quantityOnHandBefore: 20m, returnedQuantity: 10m, unitCost: 5.5m);

        // (20 × 5.25 − 10 × 5.5) ÷ 10 = 5
        Assert.Equal(5m, item.AverageCost);
    }

    [Fact]
    public void ApplyStockAdditionCost_OnEmptyStock_SetsCostToTypedCost()
    {
        var item = NewItem();

        item.ApplyStockAdditionCost(quantityOnHandBefore: 0m, addedQuantity: 10m, unitCost: 6.5m);

        Assert.Equal(6.5m, item.AverageCost);
        Assert.Equal(0m, item.LastPurchaseCost);
        Assert.Null(item.LastPurchaseAt);
    }

    [Fact]
    public void ApplyStockAdditionCost_WithExistingStock_WeightsTheBalance()
    {
        var item = NewItem(5m);

        item.ApplyStockAdditionCost(quantityOnHandBefore: 10m, addedQuantity: 10m, unitCost: 5.5m);

        Assert.Equal(5.25m, item.AverageCost);
    }

    [Fact]
    public void ApplyStockAdditionCost_DoesNotChangeLastPurchasePrice()
    {
        var item = NewItem(5m);
        item.ApplyPurchaseCost(quantityOnHandBefore: 0m, receivedQuantity: 10m, unitCost: 5.5m, at: new DateTime(2026, 12, 12));

        item.ApplyStockAdditionCost(quantityOnHandBefore: 10m, addedQuantity: 5m, unitCost: 9m);

        Assert.Equal(5.5m, item.LastPurchaseCost);
    }
}
