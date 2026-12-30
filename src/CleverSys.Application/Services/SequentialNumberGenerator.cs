using CleverSys.Application.Abstractions;

namespace CleverSys.Application.Services;

public sealed class SequentialNumberGenerator(INumberSequenceAllocator allocator) : INumberGenerator
{
    public async Task<string> NextAsync(NumberSeries series, CancellationToken ct = default)
    {
        var prefix = series switch
        {
            NumberSeries.SalesInvoice => "S",
            NumberSeries.PurchaseInvoice => "P",
            NumberSeries.JournalEntry => "JE",
            NumberSeries.SalesReturn => "SR",
            NumberSeries.CustomerPayment => "CP",
            NumberSeries.SupplierPayment => "SP",
            NumberSeries.PurchaseReturn => "PR",
            NumberSeries.InventoryAdjustment => "ADJ",
            NumberSeries.DebitNote => "DN",
            NumberSeries.CreditNote => "CN",
            NumberSeries.StockTransfer => "ST",
            NumberSeries.Stocktake => "STK",
            _ => throw new NotSupportedException($"السلسلة {series} غير مدعومة."),
        };

        var next = await allocator.NextAsync(series, ct);
        return $"{prefix}-{next.ToString("00000", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    public Task ResetAsync(CancellationToken ct = default) => allocator.ResetAsync(ct);
}
