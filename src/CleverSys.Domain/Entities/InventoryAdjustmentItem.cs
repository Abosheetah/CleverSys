using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند تسوية الجرد — صنف + الكمية بالوحدة الأساسية + تكلفة الوحدة وقيمة البند.
/// </summary>
public class InventoryAdjustmentItem : Entity
{
    public Guid AdjustmentId { get; private set; }
    public InventoryAdjustment? Adjustment { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal Value { get; private set; }

    protected InventoryAdjustmentItem()
    {
    }

    private InventoryAdjustmentItem(Guid adjustmentId, Guid itemId, decimal quantity, decimal unitCost)
    {
        AdjustmentId = adjustmentId;
        ItemId = itemId;
        Quantity = quantity;
        UnitCost = unitCost;
        Value = quantity * unitCost;
    }

    public static InventoryAdjustmentItem Create(Guid adjustmentId, Guid itemId, decimal quantity, decimal unitCost)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر.");
        }

        if (unitCost < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitCost), "التكلفة لا يمكن أن تكون سالبة.");
        }

        return new InventoryAdjustmentItem(adjustmentId, itemId, quantity, unitCost);
    }
}