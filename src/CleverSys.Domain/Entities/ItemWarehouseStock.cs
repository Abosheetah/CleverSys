using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Entities;

/// <summary>
/// رصيد الصنف داخل مخزن محدد — الكمية المتاحة، المسلّة (المحجوزة)، وكمية الخطر (حد إعادة الطلب).
/// المفتاح الفريد هو (ItemId + WarehouseId) فلا يوجد صفان لنفس الصنف في نفس المخزن.
/// </summary>
public class ItemWarehouseStock : Entity
{
    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    /// <summary>إجمالي الكمية الموجودة فعلياً في المخزن.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>الكمية المسلّة / المحجوزة (لأوامر أو تعليمات مؤقتة).</summary>
    public decimal AllocatedQuantity { get; private set; }

    /// <summary>كمية الخطر — لو انخفض المخزون دونها يظهر تنبيه لإعادة الطلب.</summary>
    public decimal DangerQuantity { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>الكمية الصالحة للبيع الفوري = المتاحة - المسلّة.</summary>
    public decimal AvailableQuantity => Quantity - AllocatedQuantity;

    protected ItemWarehouseStock()
    {
    }

    private ItemWarehouseStock(Guid itemId, Guid warehouseId, decimal quantity, decimal dangerQuantity)
    {
        ItemId = itemId;
        WarehouseId = warehouseId;
        Quantity = quantity;
        DangerQuantity = dangerQuantity;
    }

    public static ItemWarehouseStock Create(Guid itemId, Guid warehouseId, decimal openingQuantity = 0, decimal dangerQuantity = 0)
    {
        if (openingQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(openingQuantity), "الكمية الافتتاحية لا يمكن أن تكون سالبة.");
        }

        if (dangerQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dangerQuantity), "كمية الخطر لا يمكن أن تكون سالبة.");
        }

        return new ItemWarehouseStock(itemId, warehouseId, openingQuantity, dangerQuantity);
    }

    public void AdjustQuantity(decimal delta)
    {
        if (delta < 0 && -delta > AvailableQuantity)
        {
            throw new InvalidOperationException("الكمية غير كافية في المخزن لإتمام هذه الحركة.");
        }

        Quantity += delta;
    }

    public void Allocate(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية المسلّة يجب أن تكون أكبر من صفر.");
        }

        if (quantity > AvailableQuantity)
        {
            throw new InvalidOperationException("الكمية المتاحة غير كافية لتسليف هذا القدر.");
        }

        AllocatedQuantity += quantity;
    }

    public void ReleaseAllocation(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر.");
        }

        if (quantity > AllocatedQuantity)
        {
            throw new InvalidOperationException("لا يمكن تحرير كمية أكبر من الكمية المسلّة.");
        }

        AllocatedQuantity -= quantity;
    }

    public void SetDangerQuantity(decimal dangerQuantity)
    {
        if (dangerQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dangerQuantity), "كمية الخطر لا يمكن أن تكون سالبة.");
        }

        DangerQuantity = dangerQuantity;
    }

    public bool IsBelowDangerLevel => Quantity <= DangerQuantity;
}