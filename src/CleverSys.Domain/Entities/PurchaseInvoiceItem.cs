using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في فاتورة المشتريات — صنف بوحدة محددة، الكمية، تكلفة الشراء، وسعر البيع المتوقع.
/// </summary>
public class PurchaseInvoiceItem : Entity
{
    public Guid InvoiceId { get; private set; }
    public PurchaseInvoice Invoice { get; private set; } = null!;
    public Guid ItemId { get; private set; }
    public Item Item { get; private set; } = null!;
    public Guid ItemUnitId { get; private set; }
    public ItemUnit ItemUnit { get; private set; } = null!;

    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal DiscountAmount { get; private set; }

    /// <summary>رقم اللوط/التشغيلة المستلمة (اختياري — للأصناف اللي بتتتبع صلاحية).</summary>
    public string? LotNumber { get; private set; }

    /// <summary>تاريخ إنتاج اللوط (اختياري).</summary>
    public DateOnly? ProductionDate { get; private set; }

    /// <summary>تاريخ انتهاء صلاحية اللوط (اختياري).</summary>
    public DateOnly? ExpiryDate { get; private set; }

    public decimal LineTotal => (UnitCost * Quantity) - DiscountAmount;

    protected PurchaseInvoiceItem()
    {
    }

    private PurchaseInvoiceItem(
        Guid invoiceId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost,
        decimal discountAmount,
        string? lotNumber,
        DateOnly? productionDate,
        DateOnly? expiryDate)
    {
        InvoiceId = invoiceId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        UnitCost = unitCost;
        DiscountAmount = discountAmount;
        LotNumber = lotNumber;
        ProductionDate = productionDate;
        ExpiryDate = expiryDate;
    }

    public static PurchaseInvoiceItem Create(
        Guid invoiceId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost,
        decimal discountAmount = 0,
        string? lotNumber = null,
        DateOnly? productionDate = null,
        DateOnly? expiryDate = null)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر.");
        }

        if (unitCost < 0 || discountAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitCost), "التكلفة والخصم لا يمكن أن يكونا سالبين.");
        }

        if (expiryDate.HasValue && productionDate.HasValue && expiryDate < productionDate)
        {
            throw new ArgumentOutOfRangeException(nameof(expiryDate), "تاريخ الانتهاء لا يمكن أن يسبق تاريخ الإنتاج.");
        }

        return new PurchaseInvoiceItem(
            invoiceId,
            itemId,
            itemUnitId,
            quantity,
            unitCost,
            discountAmount,
            string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            productionDate,
            expiryDate);
    }
}
