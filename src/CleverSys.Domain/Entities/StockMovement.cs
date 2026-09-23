using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// سجل حركة مخزون — تتبع تاريخي لكل دخول/خروج للصنف في المخازن (مرجع لأي عملية).
/// </summary>
public class StockMovement : AuditableEntity
{
    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    /// <summary>الكمية المتغيرة: موجب = دخول للمخزن، سالب = خروج.</summary>
    public decimal QuantityDelta { get; private set; }

    public StockMovementType MovementType { get; private set; }
    public DateTime OccurredAt { get; private set; } = DateTime.UtcNow;

    /// <summary>رقم المستند المرتبط (رقم فاتورة، سند، ...).</summary>
    public string? Reference { get; private set; }

    public string? Notes { get; private set; }
    public Guid? CreatedByUserId { get; private set; }

    protected StockMovement()
    {
    }

    private StockMovement(
        Guid itemId,
        Guid warehouseId,
        decimal quantityDelta,
        StockMovementType movementType,
        string? reference,
        string? notes,
        Guid? createdByUserId)
    {
        ItemId = itemId;
        WarehouseId = warehouseId;
        QuantityDelta = quantityDelta;
        MovementType = movementType;
        Reference = reference;
        Notes = notes;
        CreatedByUserId = createdByUserId;
        OccurredAt = DateTime.UtcNow;
    }

    public static StockMovement Create(
        Guid itemId,
        Guid warehouseId,
        decimal quantityDelta,
        StockMovementType movementType,
        string? reference = null,
        string? notes = null,
        Guid? createdByUserId = null)
    {
        if (quantityDelta == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityDelta), "الكمية المتغيرة لا يمكن أن تكون صفراً.");
        }

        return new StockMovement(itemId, warehouseId, quantityDelta, movementType, reference, notes, createdByUserId);
    }
}