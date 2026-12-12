using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// طبقة تكلفة: كل كمية داخلة للمخزون بسعرها وتاريخها، وتُستهلك بنظام الوارد أولاً صادر أولاً.
/// الرصيد المتبقي في الطبقة هو اللي بيتصرف منه، وأقدم طبقة ليها أولوية.
/// </summary>
public class InventoryCostLayer : Entity
{
    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    /// <summary>تاريخ دخول الكمية — أساس ترتيب الاستهلاك (الأقدم أولاً).</summary>
    public DateTime ReceivedAt { get; private set; }

    /// <summary>تكلفة الوحدة الأساسية في هذه الطبقة.</summary>
    public decimal UnitCost { get; private set; }

    public decimal OriginalQuantity { get; private set; }
    public decimal RemainingQuantity { get; private set; }

    /// <summary>نوع المستند اللي أنشأ الطبقة: PurchaseReceipt / OpeningBalance / PositiveAdjustment / TransferIn.</summary>
    public string SourceType { get; private set; } = string.Empty;
    public Guid? SourceId { get; private set; }
    public string? Reference { get; private set; }

    protected InventoryCostLayer()
    {
    }

    private InventoryCostLayer(
        Guid itemId,
        Guid warehouseId,
        DateTime receivedAt,
        decimal quantity,
        decimal unitCost,
        string sourceType,
        Guid? sourceId,
        string? reference)
    {
        ItemId = itemId;
        WarehouseId = warehouseId;
        ReceivedAt = receivedAt;
        UnitCost = unitCost;
        OriginalQuantity = quantity;
        RemainingQuantity = quantity;
        SourceType = sourceType;
        SourceId = sourceId;
        Reference = reference;
    }

    public static InventoryCostLayer Create(
        Guid itemId,
        Guid warehouseId,
        DateTime receivedAt,
        decimal quantity,
        decimal unitCost,
        string sourceType,
        Guid? sourceId = null,
        string? reference = null)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "كمية الطبقة يجب أن تكون أكبر من صفر.");
        }

        if (unitCost < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitCost), "تكلفة الوحدة لا يمكن أن تكون سالبة.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceType);

        return new InventoryCostLayer(itemId, warehouseId, receivedAt, quantity, unitCost, sourceType.Trim(), sourceId, reference);
    }

    /// <summary>يستهلك من الطبقة ويرجّع الكمية اللي اتخصمت فعلاً (مش أكتر من المتبقي).</summary>
    public decimal Consume(decimal quantity)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية المطلوب استهلاكها يجب أن تكون أكبر من صفر.");
        }

        var consumed = Math.Min(quantity, RemainingQuantity);
        RemainingQuantity -= consumed;

        return consumed;
    }

    /// <summary>يرجّع كمية للطبقة (مرتجع بيع أو إلغاء) — مش أكتر من الكمية الأصلية.</summary>
    public void Restore(decimal quantity)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية المرتجعة يجب أن تكون أكبر من صفر.");
        }

        RemainingQuantity = Math.Min(OriginalQuantity, RemainingQuantity + quantity);
    }

    public bool IsDepleted => RemainingQuantity <= 0m;
}
