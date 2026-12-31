using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// مردود شراء — إرجاع أصناف من فاتورة شراء مرحّلة إلى المورد مع عكس الحركة المالية والمخزنية.
/// </summary>
public class PurchaseReturn : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime ReturnDate { get; private set; }

    public Guid PurchaseInvoiceId { get; private set; }
    public PurchaseInvoice? PurchaseInvoice { get; private set; }

    public Guid? WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    public Guid? SupplierId { get; private set; }
    public Supplier? Supplier { get; private set; }

    public PaymentType PaymentType { get; private set; } = PaymentType.Cash;
    public decimal Total { get; private set; }
    public string? Notes { get; private set; }

    public Guid? JournalEntryId { get; private set; }
    public JournalEntry? JournalEntry { get; private set; }

    public ICollection<PurchaseReturnItem> Items { get; private set; } = [];

    protected PurchaseReturn() { }

    private PurchaseReturn(
        string number,
        Guid purchaseInvoiceId,
        Guid? warehouseId,
        Guid? supplierId,
        PaymentType paymentType,
        string? notes,
        DateTime? returnDate)
    {
        Number = number;
        PurchaseInvoiceId = purchaseInvoiceId;
        WarehouseId = warehouseId;
        SupplierId = supplierId;
        PaymentType = paymentType;
        Notes = notes;
        ReturnDate = returnDate ?? DateTime.Now;
    }

    /// <summary>
    /// الوردية اللي اتحركت فيها النقدية — بتتحدد وقت الدفع لو الحركة كاش وفيه وردية مفتوحة.
    /// من غيرها الحركة بتغيّر الدرج من غير ما الوردية تعرف، فالإقفال بيطلع زيادة وهمية.
    /// </summary>
    public Guid? CashierShiftId { get; private set; }

    /// <summary>ربط الحركة بالوردية المفتوحة وقت الدفع (بتتنده من الـcommand بعد الإنشاء).</summary>
    public void AttachToShift(Guid? cashierShiftId) => CashierShiftId = cashierShiftId;

    public static PurchaseReturn Create(
        string number,
        Guid purchaseInvoiceId,
        Guid? warehouseId,
        Guid? supplierId,
        PaymentType paymentType,
        string? notes = null,
        DateTime? returnDate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        return new PurchaseReturn(number, purchaseInvoiceId, warehouseId, supplierId, paymentType, notes, returnDate);
    }

    public void AddItem(
        Guid purchaseInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost)
    {
        var line = PurchaseReturnItem.Create(Id, purchaseInvoiceItemId, itemId, itemUnitId, quantity, unitCost);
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
        Total = Items.Sum(i => i.LineTotal);
    }
}
