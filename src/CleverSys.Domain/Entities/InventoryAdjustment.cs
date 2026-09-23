using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// تسوية جرد يدوية (Stock Adjustment) — تعديل رصيد المخزون عند الجرد الفعلي
/// (فائض/نقص) أو شطب بضاعة تالفة، مع ترحيل قيد محاسبي يثبت أثره في القوائم المالية.
/// </summary>
public class InventoryAdjustment : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }
    public DateTime AdjustmentDate { get; private set; }
    public StockMovementType Type { get; private set; }
    public decimal TotalValue { get; private set; }
    public string? Notes { get; private set; }

    public Guid? JournalEntryId { get; private set; }
    public JournalEntry? JournalEntry { get; private set; }

    public ICollection<InventoryAdjustmentItem> Items { get; private set; } = [];

    protected InventoryAdjustment()
    {
    }

    private InventoryAdjustment(
        string number,
        Guid warehouseId,
        StockMovementType type,
        string? notes,
        DateTime? adjustmentDate)
    {
        Number = number;
        WarehouseId = warehouseId;
        Type = type;
        Notes = notes;
        AdjustmentDate = adjustmentDate ?? DateTime.Now;
    }

    public static InventoryAdjustment Create(
        string number,
        Guid warehouseId,
        StockMovementType type,
        string? notes = null,
        DateTime? adjustmentDate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        if (type is not (StockMovementType.PositiveAdjustment or StockMovementType.NegativeAdjustment or StockMovementType.Wastage))
        {
            throw new ArgumentOutOfRangeException(nameof(type), "نوع تسوية المخزون غير صالح.");
        }

        return new InventoryAdjustment(number, warehouseId, type, notes, adjustmentDate);
    }

    public void AddItem(Guid itemId, decimal quantity, decimal unitCost)
    {
        var line = InventoryAdjustmentItem.Create(Id, itemId, quantity, unitCost);
        Items.Add(line);
        RecalculateTotal();
        Touch();
    }

    public void SetJournalEntry(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        Touch();
    }

    private void RecalculateTotal()
    {
        TotalValue = Items.Sum(i => i.Value);
    }
}