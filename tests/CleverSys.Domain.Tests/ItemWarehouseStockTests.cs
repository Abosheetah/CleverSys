using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class ItemWarehouseStockTests
{
    [Fact]
    public void Create_WithNegativeOpeningQuantity_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: -1m));
    }

    [Fact]
    public void Create_WithNegativeDangerQuantity_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), dangerQuantity: -1m));
    }

    [Fact]
    public void AvailableQuantity_IsQuantityMinusAllocated()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 10m);
        stock.Allocate(4m);

        Assert.Equal(10m, stock.Quantity);
        Assert.Equal(4m, stock.AllocatedQuantity);
        Assert.Equal(6m, stock.AvailableQuantity);
    }

    [Fact]
    public void AdjustQuantity_NegativeDelta_BelowZero_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 5m);
        Assert.Throws<InvalidOperationException>(() => stock.AdjustQuantity(-6m));
        Assert.Equal(5m, stock.Quantity);
    }

    [Fact]
    public void AdjustQuantity_NegativeDelta_BeyondAvailable_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 10m);
        stock.Allocate(6m);

        Assert.Throws<InvalidOperationException>(() => stock.AdjustQuantity(-5m));
        Assert.Equal(10m, stock.Quantity);
    }

    [Fact]
    public void AdjustQuantity_PositiveDelta_Increases()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 5m);
        stock.AdjustQuantity(3m);
        Assert.Equal(8m, stock.Quantity);
    }

    [Fact]
    public void Allocate_WithNonPositiveQuantity_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 10m);
        Assert.Throws<ArgumentOutOfRangeException>(() => stock.Allocate(0));
    }

    [Fact]
    public void Allocate_ExceedingAvailable_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 3m);
        Assert.Throws<InvalidOperationException>(() => stock.Allocate(5m));
    }

    [Fact]
    public void ReleaseAllocation_ExceedingAllocated_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 10m);
        stock.Allocate(2m);
        Assert.Throws<InvalidOperationException>(() => stock.ReleaseAllocation(3m));
    }

    [Fact]
    public void IsBelowDangerLevel_ReflectsQuantityVsDanger()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), openingQuantity: 10m, dangerQuantity: 15m);
        Assert.True(stock.IsBelowDangerLevel);

        stock.AdjustQuantity(10m);
        Assert.False(stock.IsBelowDangerLevel);
    }

    [Fact]
    public void SetDangerQuantity_Negative_ShouldThrow()
    {
        var stock = ItemWarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid());
        Assert.Throws<ArgumentOutOfRangeException>(() => stock.SetDangerQuantity(-1m));
    }
}