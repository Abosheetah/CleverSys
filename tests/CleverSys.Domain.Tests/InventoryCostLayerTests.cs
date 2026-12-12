using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// طبقات تكلفة المخزون (وارد أولاً صادر أولاً): الاستهلاك من الأقدم،
/// المرتجع يرجّع لنفس الطبقة، والتسويات تفتح طبقة بسعرها.
/// </summary>
public sealed class InventoryCostLayerTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static InventoryCostLayer NewLayer(decimal quantity, decimal unitCost, DateTime receivedAt, string sourceType = "PurchaseReceipt")
        => InventoryCostLayer.Create(ItemId, WarehouseId, receivedAt, quantity, unitCost, sourceType);

    private static readonly DateTime FirstReceipt = new(2026, 11, 12, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SecondReceipt = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>نفس ترتيب الخدمة: الأقدم استلاماً الأول.</summary>
    private static decimal ConsumeOldestFirst(IEnumerable<InventoryCostLayer> layers, decimal quantity)
    {
        var remaining = quantity;
        var total = 0m;

        foreach (var layer in layers.OrderBy(l => l.ReceivedAt).ThenBy(l => l.Id))
        {
            if (remaining <= 0m)
            {
                break;
            }

            var consumed = layer.Consume(remaining);
            total += consumed * layer.UnitCost;
            remaining -= consumed;
        }

        return total;
    }

    [Fact]
    public void Sale_ConsumesOldestLayerFirst_AtItsOwnCost()
    {
        var first = NewLayer(10m, 5.50m, FirstReceipt);
        var second = NewLayer(10m, 6.00m, SecondReceipt);

        // بيع 4 وحدات: كلهم من دفعة 12/11 بسعر 5.50
        var cost = ConsumeOldestFirst([second, first], 4m);

        Assert.Equal(22.00m, cost);
        Assert.Equal(6m, first.RemainingQuantity);
        Assert.Equal(10m, second.RemainingQuantity);
    }

    [Fact]
    public void Sale_LargerThanOldestBatch_ContinuesIntoNextBatchAtItsCost()
    {
        var first = NewLayer(10m, 5.50m, FirstReceipt);
        var second = NewLayer(10m, 6.00m, SecondReceipt);

        // بيع 12: 10 من 5.50 + 2 من 6.00
        var cost = ConsumeOldestFirst([second, first], 12m);

        Assert.Equal(67.00m, cost);
        Assert.True(first.IsDepleted);
        Assert.Equal(8m, second.RemainingQuantity);
    }

    [Fact]
    public void Consume_MoreThanRemaining_ReturnsOnlyWhatWasThere()
    {
        var layer = NewLayer(5m, 4m, FirstReceipt);

        var consumed = layer.Consume(8m);

        Assert.Equal(5m, consumed);
        Assert.Equal(0m, layer.RemainingQuantity);
        Assert.True(layer.IsDepleted);
    }

    [Fact]
    public void Return_RestoresToTheSameLayer()
    {
        var first = NewLayer(10m, 5.50m, FirstReceipt);
        var second = NewLayer(10m, 6.00m, SecondReceipt);

        ConsumeOldestFirst([first, second], 12m);
        Assert.Equal(0m, first.RemainingQuantity);
        Assert.Equal(8m, second.RemainingQuantity);

        // مرتجع وحدتين بيرجعوا للطبقة اللي خرجوا منها (الثانية) مش لطبقة جديدة.
        second.Restore(2m);

        Assert.Equal(10m, second.RemainingQuantity);
        Assert.Equal(0m, first.RemainingQuantity);
    }

    [Fact]
    public void Restore_NeverExceedsOriginalQuantity()
    {
        var layer = NewLayer(10m, 5m, FirstReceipt);

        layer.Consume(3m);
        layer.Restore(50m);

        Assert.Equal(10m, layer.RemainingQuantity);
    }

    [Fact]
    public void Create_WithZeroQuantity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewLayer(0m, 5m, FirstReceipt));
    }

    [Fact]
    public void Create_WithNegativeUnitCost_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewLayer(5m, -1m, FirstReceipt));
    }

    [Fact]
    public void AdjustmentIncrease_OpensLayerWithItsTypedCost()
    {
        var layer = InventoryCostLayer.Create(
            ItemId,
            WarehouseId,
            SecondReceipt,
            7m,
            5.75m,
            "PositiveAdjustment",
            Guid.NewGuid(),
            "ADJ-0007");

        Assert.Equal(7m, layer.OriginalQuantity);
        Assert.Equal(7m, layer.RemainingQuantity);
        Assert.Equal(5.75m, layer.UnitCost);
        Assert.Equal("PositiveAdjustment", layer.SourceType);
        Assert.Equal("ADJ-0007", layer.Reference);
        Assert.False(layer.IsDepleted);
    }

    [Fact]
    public void Create_WithLotAndExpiry_KeepsThem()
    {
        var layer = InventoryCostLayer.Create(
            ItemId,
            WarehouseId,
            SecondReceipt,
            4m,
            6m,
            "PurchaseReceipt",
            null,
            "PUR-1",
            " L-77 ",
            new DateOnly(2026, 11, 1),
            new DateOnly(2027, 3, 1));

        Assert.Equal("L-77", layer.LotNumber);
        Assert.Equal(new DateOnly(2026, 11, 1), layer.ProductionDate);
        Assert.Equal(new DateOnly(2027, 3, 1), layer.ExpiryDate);
    }

    [Fact]
    public void Create_WithExpiryBeforeProduction_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InventoryCostLayer.Create(
            ItemId,
            WarehouseId,
            SecondReceipt,
            4m,
            6m,
            "PurchaseReceipt",
            null,
            null,
            "L-1",
            new DateOnly(2027, 1, 1),
            new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void Consumption_RemembersTheSalesLine_SoReturnsFindTheLayer()
    {
        var layer = NewLayer(10m, 5.50m, FirstReceipt);
        var salesLineId = Guid.NewGuid();

        layer.Consume(3m);
        var consumption = InventoryCostConsumption.Create(
            layer.Id,
            ItemId,
            WarehouseId,
            3m,
            5.50m,
            "SalesIssue",
            SecondReceipt,
            Guid.NewGuid(),
            salesLineId);

        Assert.Equal(salesLineId, consumption.SourceLineId);
        Assert.Equal(16.50m, consumption.TotalCost);
        Assert.False(consumption.IsRestored);

        consumption.MarkRestored();

        Assert.True(consumption.IsRestored);
    }
}
