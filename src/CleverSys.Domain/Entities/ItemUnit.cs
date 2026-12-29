using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// وحدة تعبئة للصنف — ربط الصنف بوحدة قياس مع معامل التحويل والأسعار الخاصة بها
/// (البيع بالقطعة، الكرتونة، البالتة، الباكيت...).
/// </summary>
public class ItemUnit : AuditableEntity
{
    public Guid ItemId { get; private set; }
    public Item Item { get; private set; } = null!;
    public Guid UnitOfMeasureId { get; private set; }
    public UnitOfMeasure UnitOfMeasure { get; private set; } = null!;
    public decimal ConversionFactor { get; private set; } = 1m;
    public decimal PurchaseCost { get; private set; }
    public decimal DefaultSellingPrice { get; private set; }
    public decimal? FinalSellingPrice { get; private set; }

    /// <summary>سعر الجملة للوحدة — فاضي معناه «الجملة بتاخد سعر التجزئة».</summary>
    public decimal? WholesalePrice { get; private set; }

    protected ItemUnit()
    {
    }

    private ItemUnit(
        Guid itemId,
        Guid unitOfMeasureId,
        decimal conversionFactor,
        decimal purchaseCost,
        decimal defaultSellingPrice,
        decimal? finalSellingPrice)
    {
        ItemId = itemId;
        UnitOfMeasureId = unitOfMeasureId;
        ConversionFactor = conversionFactor;
        PurchaseCost = purchaseCost;
        DefaultSellingPrice = defaultSellingPrice;
        FinalSellingPrice = finalSellingPrice;
    }

    public static ItemUnit Create(
        Guid itemId,
        Guid unitOfMeasureId,
        decimal conversionFactor,
        decimal purchaseCost = 0,
        decimal defaultSellingPrice = 0,
        decimal? finalSellingPrice = null)
    {
        if (conversionFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(conversionFactor), "معامل التحويل يجب أن يكون أكبر من صفر.");
        }

        return new ItemUnit(
            itemId,
            unitOfMeasureId,
            conversionFactor,
            purchaseCost,
            defaultSellingPrice,
            finalSellingPrice);
    }

    public void SetConversionFactor(decimal conversionFactor)
    {
        if (conversionFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(conversionFactor), "معامل التحويل يجب أن يكون أكبر من صفر.");
        }

        ConversionFactor = conversionFactor;
        Touch();
    }

    public void UpdatePricing(decimal purchaseCost, decimal defaultSellingPrice, decimal? finalSellingPrice = null)
    {
        if (purchaseCost < 0 || defaultSellingPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(purchaseCost), "الأسعار لا يمكن أن تكون سالبة.");
        }

        PurchaseCost = purchaseCost;
        DefaultSellingPrice = defaultSellingPrice;
        FinalSellingPrice = finalSellingPrice;
        Touch();
    }

    /// <summary>
    /// تحديد سعر الجملة للوحدة. null معناه إن الجملة بتاخد سعر التجزئة.
    /// </summary>
    public void SetWholesalePrice(decimal? wholesalePrice)
    {
        if (wholesalePrice is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(wholesalePrice), "سعر الجملة لا يمكن أن يكون سالباً.");
        }

        WholesalePrice = wholesalePrice;
        Touch();
    }

    /// <summary>
    /// يزامن تكلفة شراء الوحدة مع تكلفة الوحدة الأساسية (آخر سعر شراء).
    /// التكلفة × معامل التحويل = تكلفة الوحدة (كرتونة، باكيت، ...).
    /// </summary>
    public void SyncPurchaseCostFromBaseCost(decimal costPerBaseUnit)
    {
        if (costPerBaseUnit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(costPerBaseUnit), "التكلفة لا يمكن أن تكون سالبة.");
        }

        PurchaseCost = Math.Round(costPerBaseUnit * ConversionFactor, 4, MidpointRounding.AwayFromZero);
        Touch();
    }

    public void Update(
        decimal conversionFactor,
        decimal purchaseCost,
        decimal defaultSellingPrice,
        decimal? finalSellingPrice = null)
    {
        if (conversionFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(conversionFactor), "معامل التحويل يجب أن يكون أكبر من صفر.");
        }

        if (purchaseCost < 0 || defaultSellingPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(purchaseCost), "الأسعار لا يمكن أن تكون سالبة.");
        }

        ConversionFactor = conversionFactor;
        PurchaseCost = purchaseCost;
        DefaultSellingPrice = defaultSellingPrice;
        FinalSellingPrice = finalSellingPrice;
        Touch();
    }
}

