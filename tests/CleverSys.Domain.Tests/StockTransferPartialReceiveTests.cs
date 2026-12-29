using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// الاستلام الجزئي لتحويل المخزون: كل بند بيحتفظ بالكمية اللي وصلت،
/// والتحويل مايتقفلش غير لما كل البنود توصل — والمخزن مايتضخمش بكميات مش موجودة.
/// </summary>
public sealed class StockTransferPartialReceiveTests
{
    private static StockTransfer TransferWithLines(params decimal[] quantities)
    {
        var transfer = StockTransfer.Create(
            "TR-00001",
            Guid.NewGuid(),
            Guid.NewGuid(),
            notes: null,
            transferDate: DateTime.Today);

        foreach (var q in quantities)
        {
            transfer.AddItem(Guid.NewGuid(), q);
        }

        return transfer;
    }

    [Fact]
    public void Partial_receive_keeps_the_transfer_open()
    {
        var transfer = TransferWithLines(10m, 5m);
        transfer.Ship();

        var first = transfer.Items.First();
        first.Receive(4m);

        Assert.Equal(4m, first.ReceivedQuantity);
        Assert.Equal(6m, first.RemainingQuantity);
        Assert.False(first.IsFullyReceived);
        Assert.False(transfer.AllLinesReceived);
    }

    [Fact]
    public void Transfer_is_complete_only_when_every_line_arrives()
    {
        var transfer = TransferWithLines(10m, 5m);
        transfer.Ship();

        transfer.Items.First().Receive(10m);
        Assert.False(transfer.AllLinesReceived);

        transfer.Items.Last().Receive(5m);
        Assert.True(transfer.AllLinesReceived);

        transfer.Receive();
        Assert.Equal(Domain.Enums.StockTransferStatus.Received, transfer.Status);
    }

    [Fact]
    public void Receiving_more_than_what_is_left_is_refused()
    {
        var transfer = TransferWithLines(10m);
        transfer.Ship();

        var line = transfer.Items.First();
        line.Receive(7m);

        var error = Assert.Throws<InvalidOperationException>(() => line.Receive(4m));
        Assert.Contains("أكبر من المتبقي", error.Message);
        Assert.Equal(7m, line.ReceivedQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.00001)]
    public void Receiving_a_non_positive_or_too_precise_quantity_is_refused(decimal quantity)
    {
        var transfer = TransferWithLines(10m);
        transfer.Ship();

        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.Items.First().Receive(quantity));
    }
}
