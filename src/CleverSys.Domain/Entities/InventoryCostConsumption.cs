using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// سجل استهلاك طبقة تكلفة: أي حركة خارجية خصمت من أنهي طبقة وبأي كمية وسعر.
/// بيربط سطر الفاتورة بالطبقات، وده اللي بيخلي المرتجع يرجع للطبقة الصح.
/// </summary>
public class InventoryCostConsumption : Entity
{
    public Guid LayerId { get; private set; }
    public InventoryCostLayer? Layer { get; private set; }

    public Guid ItemId { get; private set; }
    public Guid WarehouseId { get; private set; }

    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal TotalCost => Quantity * UnitCost;

    /// <summary>نوع الحركة اللي استهلكت: SalesIssue.</summary>
    public string SourceType { get; private set; } = string.Empty;

    /// <summary>معرّف المستند (فاتورة البيع).</summary>
    public Guid? SourceId { get; private set; }

    /// <summary>معرّف سطر المستند (بند فاتورة البيع) — أساس إرجاع الكمية للطبقة عند المرتجع.</summary>
    public Guid? SourceLineId { get; private set; }

    public DateTime ConsumedAt { get; private set; }
    public bool IsRestored { get; private set; }

    protected InventoryCostConsumption()
    {
    }

    private InventoryCostConsumption(
        Guid layerId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        string sourceType,
        Guid? sourceId,
        Guid? sourceLineId,
        DateTime consumedAt)
    {
        LayerId = layerId;
        ItemId = itemId;
        WarehouseId = warehouseId;
        Quantity = quantity;
        UnitCost = unitCost;
        SourceType = sourceType;
        SourceId = sourceId;
        SourceLineId = sourceLineId;
        ConsumedAt = consumedAt;
    }

    public static InventoryCostConsumption Create(
        Guid layerId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        string sourceType,
        DateTime consumedAt,
        Guid? sourceId = null,
        Guid? sourceLineId = null)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "كمية الاستهلاك يجب أن تكون أكبر من صفر.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceType);

        return new InventoryCostConsumption(layerId, itemId, warehouseId, quantity, unitCost, sourceType.Trim(), sourceId, sourceLineId, consumedAt);
    }

    /// <summary>
    /// حركة إرجاع عكسية (مرتجع بيع): بترجّع كمية لطبقة التكلفة اللي البيع خصم منها.
    /// الكمية بتتخزن بالسالب عشان صافي السطر = الاستهلاك ناقص المرتجعات،
    /// وده اللي بيخلي المرتجع الجزئي المتكرر يعرف يرجّع المتبقي بس.
    /// </summary>
    public static InventoryCostConsumption CreateReversal(
        Guid layerId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        string sourceType,
        DateTime occurredAt,
        Guid? sourceId = null,
        Guid? sourceLineId = null)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "كمية الإرجاع يجب أن تكون أكبر من صفر.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceType);

        return new InventoryCostConsumption(
            layerId, itemId, warehouseId, -quantity, unitCost, sourceType.Trim(), sourceId, sourceLineId, occurredAt);
    }

    public void MarkRestored() => IsRestored = true;
}
