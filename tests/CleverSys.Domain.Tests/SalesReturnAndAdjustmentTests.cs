using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class SalesReturnTests
{
    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            SalesReturn.Create("  ", Guid.NewGuid(), Guid.NewGuid(), null, PaymentType.Cash));
    }

    [Fact]
    public void AddItem_RecalculatesTotal()
    {
        var salesReturn = SalesReturn.Create("SR-001", Guid.NewGuid(), Guid.NewGuid(), null, PaymentType.Cash);
        salesReturn.AddItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2m, 10m);
        salesReturn.AddItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, 5m);

        Assert.Equal(2, salesReturn.Items.Count);
        Assert.Equal(25m, salesReturn.Total);
    }

    [Fact]
    public void PostReturn_WithCustomer_RaisesBalanceEvent()
    {
        var customerId = Guid.NewGuid();
        var salesReturn = SalesReturn.Create("SR-002", Guid.NewGuid(), Guid.NewGuid(), customerId, PaymentType.Cash);
        salesReturn.AddItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, 30m);

        salesReturn.PostReturn();

        Assert.Contains(salesReturn.DomainEvents, e => e is CustomerBalanceUpdatedDomainEvent
            && ((CustomerBalanceUpdatedDomainEvent)e).AmountChange == -30m);
    }

    [Fact]
    public void PostReturn_WithoutCustomer_RaisesNoBalanceEvent()
    {
        var salesReturn = SalesReturn.Create("SR-003", Guid.NewGuid(), Guid.NewGuid(), null, PaymentType.Cash);
        salesReturn.AddItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, 10m);

        salesReturn.PostReturn();

        Assert.DoesNotContain(salesReturn.DomainEvents, e => e is CustomerBalanceUpdatedDomainEvent);
    }
}

public sealed class InventoryAdjustmentTests
{
    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            InventoryAdjustment.Create(" ", Guid.NewGuid(), StockMovementType.PositiveAdjustment));
    }

    [Theory]
    [InlineData(StockMovementType.Opening)]
    [InlineData(StockMovementType.PurchaseReceipt)]
    [InlineData(StockMovementType.SalesIssue)]
    public void Create_WithUnsupportedType_ShouldThrow(StockMovementType type)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            InventoryAdjustment.Create("ADJ-001", Guid.NewGuid(), type));
    }

    [Fact]
    public void AddItem_RecalculatesTotalValue()
    {
        var adjustment = InventoryAdjustment.Create("ADJ-001", Guid.NewGuid(), StockMovementType.PositiveAdjustment);
        adjustment.AddItem(Guid.NewGuid(), 2m, 10m);
        adjustment.AddItem(Guid.NewGuid(), 1m, 5m);

        Assert.Equal(2, adjustment.Items.Count);
        Assert.Equal(25m, adjustment.TotalValue);
    }

    [Fact]
    public void SetJournalEntry_LinksEntry()
    {
        var adjustment = InventoryAdjustment.Create("ADJ-002", Guid.NewGuid(), StockMovementType.Wastage);
        var entryId = Guid.NewGuid();
        adjustment.SetJournalEntry(entryId);
        Assert.Equal(entryId, adjustment.JournalEntryId);
    }
}