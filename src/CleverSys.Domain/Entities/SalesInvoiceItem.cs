using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند في فاتورة البيع — صنف بوحدة محددة، الكمية، السعر الافتراضي والنهائي، ونسبة الخصم.
/// </summary>
public class SalesInvoiceItem : Entity
{
    public Guid InvoiceId { get; private set; }
    public SalesInvoice Invoice { get; private set; } = null!;
    public Guid ItemId { get; private set; }
    public Item Item { get; private set; } = null!;
    public Guid ItemUnitId { get; private set; }
    public ItemUnit ItemUnit { get; private set; } = null!;

    public decimal Quantity { get; private set; }
    public decimal DefaultPrice { get; private set; }
    public decimal FinalPrice { get; private set; }
    public decimal DiscountAmount { get; private set; }

    /// <summary>الباركود الذي مُسح إلكترونياً عند إضافة البند (سياق تدقيقي — لا يؤثر على التسعير).</summary>
    public string? ScannedBarcode { get; private set; }

    /// <summary>وصف النوع/البديل المرتبط بالباركود الممسوح (مثال: "نكهة فراولة").</summary>
    public string? VariantDescription { get; private set; }

    public decimal LineTotal => (FinalPrice * Quantity) - DiscountAmount;

    protected SalesInvoiceItem()
    {
    }

    private SalesInvoiceItem(
        Guid invoiceId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal defaultPrice,
        decimal finalPrice,
        decimal discountAmount,
        string? scannedBarcode,
        string? variantDescription)
    {
        InvoiceId = invoiceId;
        ItemId = itemId;
        ItemUnitId = itemUnitId;
        Quantity = quantity;
        DefaultPrice = defaultPrice;
        FinalPrice = finalPrice;
        DiscountAmount = discountAmount;
        ScannedBarcode = scannedBarcode;
        VariantDescription = variantDescription;
    }

    public static SalesInvoiceItem Create(
        Guid invoiceId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal defaultPrice,
        decimal finalPrice,
        decimal discountAmount = 0,
        string? scannedBarcode = null,
        string? variantDescription = null)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر.");
        }

        if (finalPrice < 0 || discountAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(finalPrice), "السعر والخصم لا يمكن أن يكونا سالبين.");
        }

        return new SalesInvoiceItem(
            invoiceId,
            itemId,
            itemUnitId,
            quantity,
            defaultPrice,
            finalPrice,
            discountAmount,
            string.IsNullOrWhiteSpace(scannedBarcode) ? null : scannedBarcode.Trim(),
            string.IsNullOrWhiteSpace(variantDescription) ? null : variantDescription.Trim());
    }

    public void UpdatePrice(decimal finalPrice)
    {
        if (finalPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(finalPrice), "السعر لا يمكن أن يكون سالباً.");
        }

        FinalPrice = finalPrice;
    }

    public void UpdateQuantity(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر.");
        }

        Quantity = quantity;
    }

    /// <summary>تسجيل سياق المسح (الباركود الفعلي ووصف البديل) لأغراض التدقيق.</summary>
    public void SetScanContext(string? scannedBarcode, string? variantDescription)
    {
        ScannedBarcode = string.IsNullOrWhiteSpace(scannedBarcode) ? null : scannedBarcode.Trim();
        VariantDescription = string.IsNullOrWhiteSpace(variantDescription) ? null : variantDescription.Trim();
    }
}