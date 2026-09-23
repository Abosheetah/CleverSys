using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في إشعار دائن — يربط بالبند الأصلي في فاتورة أو مردود بيع.
/// </summary>
public class SalesCreditNoteItem : Entity
{
    public Guid SalesCreditNoteId { get; private set; }
    public SalesCreditNote? SalesCreditNote { get; private set; }

    public Guid? SalesInvoiceItemId { get; private set; }
    public SalesInvoiceItem? SalesInvoiceItem { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public Guid ItemUnitId { get; private set; }
    public ItemUnit? ItemUnit { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    public decimal LineTotal => Quantity * UnitPrice;

    protected SalesCreditNoteItem() { }

    private SalesCreditNoteItem(
        Guid salesCreditNoteId,
        Guid? salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        SalesCreditNoteId = salesCreditNoteId;
        SalesInvoiceItemId = salesInvoiceItemId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public static SalesCreditNoteItem Create(
        Guid salesCreditNoteId,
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

        return new SalesCreditNoteItem(salesCreditNoteId, salesInvoiceItemId, itemId, itemUnitId, quantity, unitPrice);
    }
}
