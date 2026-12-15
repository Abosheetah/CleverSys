using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// صنف جديد لسه مش متسجل في المخزن: التسوية بتفتح له رصيد صفر الأول،
/// وبعدها الرصيد الافتتاحي بيتحسب بمتوسط التكلفة الصح.
/// </summary>
public sealed class InventoryOpeningBalanceFlowTests
{
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static Item NewItem() => Item.Create("ITM-NEW", "صنف جديد", 0m, 100m);

    [Fact]
    public void NewItem_StartsWithNoWarehouseStock()
    {
        var item = NewItem();

        Assert.Empty(item.Stocks);
    }

    [Fact]
    public void OpeningAdjustment_OnItemWithoutStock_CreatesZeroStockRowThenAppliesCost()
    {
        var item = NewItem();

        // نفس اللي CreateInventoryAdjustmentCommand بيعمله لما الصنف مش متسجل في المخزن.
        var stock = item.AddStock(WarehouseId);

        Assert.Equal(0m, stock.Quantity);
        Assert.Equal(0m, stock.AvailableQuantity);

        item.AdjustStock(WarehouseId, 12m, StockMovementType.Opening, reference: "ADJ-0001");
        item.ApplyStockAdditionCost(quantityOnHandBefore: 0m, addedQuantity: 12m, unitCost: 7.25m);

        Assert.Equal(12m, item.Stocks.Single().Quantity);
        Assert.Equal(7.25m, item.AverageCost);
    }

    [Fact]
    public void AddStock_TwiceForSameWarehouse_Throws()
    {
        var item = NewItem();
        item.AddStock(WarehouseId);

        Assert.Throws<InvalidOperationException>(() => item.AddStock(WarehouseId));
    }
}

