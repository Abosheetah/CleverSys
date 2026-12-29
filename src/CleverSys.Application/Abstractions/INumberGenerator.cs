namespace CleverSys.Application.Abstractions;

/// <summary>
/// سلاسل الترقيم التلقائي — فواتير، قيود، عملاء/موردين/أصناف إن لزم.
/// </summary>
public enum NumberSeries
{
    SalesInvoice,
    PurchaseInvoice,
    JournalEntry,
    Customer,
    Supplier,
    Item,
    SalesReturn,
    CustomerPayment,
    SupplierPayment,
    PurchaseReturn,
    InventoryAdjustment,
    DebitNote,
    CreditNote,
    StockTransfer,
    Stocktake,
}

/// <summary>
/// مولّد الأرقام التسلسلية لكل نوع مستند بالنمط: S-00001, P-00001, JE-00001 ...
/// </summary>
public interface INumberGenerator
{
    Task<string> NextAsync(NumberSeries series, CancellationToken ct = default);
    Task ResetAsync(CancellationToken ct = default);
}

public interface INumberSequenceAllocator
{
    Task<long> NextAsync(NumberSeries series, CancellationToken ct = default);
    Task ResetAsync(CancellationToken ct = default);
}