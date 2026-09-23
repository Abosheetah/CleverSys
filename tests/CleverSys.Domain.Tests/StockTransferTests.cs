using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

public sealed class StockTransferTests
{
    private static Guid WarehouseA() => Guid.NewGuid();

    private static Guid WarehouseB() => Guid.NewGuid();

    private static StockTransfer Draft(string number = "ST-001") =>
        StockTransfer.Create(number, WarehouseA(), WarehouseB());

    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create(" ", WarehouseA(), WarehouseB()));
    }

    [Fact]
    public void Create_SameFromAndToWarehouse_ShouldThrow()
    {
        var warehouse = WarehouseA();
        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create("ST-001", warehouse, warehouse));
    }

    [Fact]
    public void Create_EmptyWarehouses_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => StockTransfer.Create("ST-001", Guid.Empty, WarehouseB()));
        Assert.Throws<ArgumentException>(() => StockTransfer.Create("ST-001", WarehouseA(), Guid.Empty));
    }

    [Fact]
    public void Create_StartsAsDraft_WithZeroItems()
    {
        var transfer = Draft();
        Assert.Equal(StockTransferStatus.Draft, transfer.Status);
        Assert.Empty(transfer.Items);
        Assert.Null(transfer.ShippedAt);
        Assert.Null(transfer.ReceivedAt);
    }

    [Fact]
    public void AddItem_AddsLine()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 5m);

        Assert.Single(transfer.Items);
        Assert.Equal(5m, transfer.Items.First().Quantity);
    }

    [Fact]
    public void AddItem_WithNonPositiveQuantity_ShouldThrow()
    {
        var transfer = Draft();
        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddItem(Guid.NewGuid(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddItem(Guid.NewGuid(), -2m));
    }

    [Fact]
    public void AddItem_WithMoreThanFourDecimalPlaces_ShouldThrow()
    {
        var transfer = Draft();
        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddItem(Guid.NewGuid(), 1.00001m));
    }

    [Fact]
    public void AddItem_WithEmptyItemId_ShouldThrow()
    {
        var transfer = Draft();
        Assert.Throws<ArgumentException>(() => transfer.AddItem(Guid.Empty, 1m));
    }

    [Fact]
    public void AddItem_DuplicateItem_ShouldThrow()
    {
        var transfer = Draft();
        var itemId = Guid.NewGuid();
        transfer.AddItem(itemId, 1m);

        Assert.Throws<InvalidOperationException>(() => transfer.AddItem(itemId, 2m));
        Assert.Single(transfer.Items);
    }

    [Fact]
    public void Ship_MovesToSent_AndStampShippedAt()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);

        transfer.Ship();

        Assert.Equal(StockTransferStatus.Sent, transfer.Status);
        Assert.NotNull(transfer.ShippedAt);
    }

    [Fact]
    public void Ship_WithNoItems_ShouldThrow()
    {
        var transfer = Draft();
        Assert.Throws<InvalidOperationException>(() => transfer.Ship());
    }

    [Fact]
    public void Ship_Twice_ShouldThrow()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Ship();

        Assert.Throws<InvalidOperationException>(() => transfer.Ship());
    }

    [Fact]
    public void Receive_FromSent_MovesToReceived()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Ship();

        transfer.Receive();

        Assert.Equal(StockTransferStatus.Received, transfer.Status);
        Assert.NotNull(transfer.ReceivedAt);
    }

    [Fact]
    public void Receive_FromDraft_ShouldThrow()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);

        Assert.Throws<InvalidOperationException>(() => transfer.Receive());
    }

    [Fact]
    public void AddItem_AfterShip_ShouldThrow()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Ship();

        Assert.Throws<InvalidOperationException>(() => transfer.AddItem(Guid.NewGuid(), 2m));
    }

    [Fact]
    public void Cancel_FromDraft_MovesToCancelled()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);

        transfer.Cancel();

        Assert.Equal(StockTransferStatus.Cancelled, transfer.Status);
    }

    [Fact]
    public void Cancel_FromSent_MovesToCancelled()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Ship();

        transfer.Cancel();

        Assert.Equal(StockTransferStatus.Cancelled, transfer.Status);
    }

    [Fact]
    public void Cancel_FromReceived_ShouldThrow()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Ship();
        transfer.Receive();

        Assert.Throws<InvalidOperationException>(() => transfer.Cancel());
    }

    [Fact]
    public void Cancel_Twice_ShouldThrow()
    {
        var transfer = Draft();
        transfer.AddItem(Guid.NewGuid(), 1m);
        transfer.Cancel();

        Assert.Throws<InvalidOperationException>(() => transfer.Cancel());
    }
}