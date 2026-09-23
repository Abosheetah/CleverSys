using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في إشعار مدين — يربط بالبند الأصلي في الفاتورة بشكل تدقيقي.
/// </summary>
public class SalesDebitNoteItem : Entity
{
    public Guid SalesDebitNoteId { get; private set; }
    public SalesDebitNote? SalesDebitNote { get; private set; }

    public Guid? SalesInvoiceItemId { get; private set; }
    public SalesInvoiceItem? SalesInvoiceItem { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public Guid ItemUnitId { get; private set; }
    public ItemUnit? ItemUnit { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    public decimal LineTotal => Quantity * UnitPrice;

    protected SalesDebitNoteItem() { }

    private SalesDebitNoteItem(
        Guid salesDebitNoteId,
        Guid? salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        SalesDebitNoteId = salesDebitNoteId;
        SalesInvoiceItemId = salesInvoiceItemId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public static SalesDebitNoteItem Create(
        Guid salesDebitNoteId,
        Guid? salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن أكبر من صفر.");
        }

        return new SalesDebitNoteItem(salesDebitNoteId, salesInvoiceItemId, itemId, itemUnitId, quantity, unitPrice);
    }
}
