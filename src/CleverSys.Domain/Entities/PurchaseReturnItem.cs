using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في مردود شراء — كمية مرجعة من صنف/وحدة محددة بالتكلفة الأصلية للفاتورة.
/// </summary>
public class PurchaseReturnItem : Entity
{
    public Guid PurchaseReturnId { get; private set; }
    public PurchaseReturn? PurchaseReturn { get; private set; }

    public Guid PurchaseInvoiceItemId { get; private set; }
    public PurchaseInvoiceItem? PurchaseInvoiceItem { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public Guid ItemUnitId { get; private set; }
    public ItemUnit? ItemUnit { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }

    public decimal LineTotal => Quantity * UnitCost;

    protected PurchaseReturnItem() { }

    private PurchaseReturnItem(
        Guid purchaseReturnId,
        Guid purchaseInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost)
    {
        PurchaseReturnId = purchaseReturnId;
        PurchaseInvoiceItemId = purchaseInvoiceItemId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        UnitCost = unitCost;
    }

    public static PurchaseReturnItem Create(
        Guid purchaseReturnId,
        Guid purchaseInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية المرجعة يجب أن تكون أكبر من صفر.");
        }

        if (unitCost < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitCost), "التكلفة لا يمكن أن تكون سالبة.");
        }

        return new PurchaseReturnItem(purchaseReturnId, purchaseInvoiceItemId, itemId, itemUnitId, quantity, unitCost);
    }
}