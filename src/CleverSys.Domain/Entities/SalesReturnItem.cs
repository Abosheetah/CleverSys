using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في مردود بيع — كمية مسترجعة من صنف/وحدة محددة بسعر فاتورة البيع الأصلية.
/// </summary>
public class SalesReturnItem : Entity
{
    public Guid SalesReturnId { get; private set; }
    public SalesReturn? SalesReturn { get; private set; }

    public Guid SalesInvoiceItemId { get; private set; }
    public SalesInvoiceItem? SalesInvoiceItem { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public Guid ItemUnitId { get; private set; }
    public ItemUnit? ItemUnit { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    public decimal LineTotal => Quantity * UnitPrice;

    protected SalesReturnItem()
    {
    }

    private SalesReturnItem(
        Guid salesReturnId,
        Guid salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        SalesReturnId = salesReturnId;
        SalesInvoiceItemId = salesInvoiceItemId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public static SalesReturnItem Create(
        Guid salesReturnId,
        Guid salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية المرتجعة يجب أن تكون أكبر من صفر.");
        }

        if (unitPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "السعر لا يمكن أن يكون سالباً.");
        }

        return new SalesReturnItem(salesReturnId, salesInvoiceItemId, itemId, itemUnitId, quantity, unitPrice);
    }
}