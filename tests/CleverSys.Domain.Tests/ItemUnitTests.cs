using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class ItemUnitTests
{
    [Fact]
    public void Update_ChangesFactorAndPricing_AndTouches()
    {
        var unit = ItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 20m);

        unit.Update(2m, 18m, 150m, 140m);

        Assert.Equal(2m, unit.ConversionFactor);
        Assert.Equal(18m, unit.PurchaseCost);
        Assert.Equal(150m, unit.DefaultSellingPrice);
        Assert.Equal(140m, unit.FinalSellingPrice);
        Assert.NotNull(unit.ModifiedAt);
    }

    [Fact]
    public void Update_WithZeroFactor_Throws()
    {
        var unit = ItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 20m);
        Assert.Throws<ArgumentOutOfRangeException>(() => unit.Update(0m, 10m, 20m));
    }
}
