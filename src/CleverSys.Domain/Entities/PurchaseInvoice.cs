using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// فاتورة المشتريات من المورد — تزيد من مخزون الأصناف وتسجل المديونية للمورد إن كانت آجلة.
/// </summary>
public class PurchaseInvoice : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime InvoiceDate { get; private set; }
    public Guid? SupplierId { get; private set; }
    public Supplier? Supplier { get; private set; }
    public Guid? WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }
    public PaymentType PaymentType { get; private set; } = PaymentType.Cash;
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Draft;
    public Guid? CreatedByUserId { get; private set; }

    public decimal SubTotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal Total { get; private set; }
    public decimal PaidAmount { get; private set; }
    public decimal ReturnedAmount { get; private set; }
    public string? Notes { get; private set; }

    public decimal RemainingAmount => Total - PaidAmount - ReturnedAmount;

    public Guid? JournalEntryId { get; private set; }
    public JournalEntry? JournalEntry { get; private set; }

    public ICollection<PurchaseInvoiceItem> Items { get; private set; } = [];

    protected PurchaseInvoice() { }

    private PurchaseInvoice(
        string number,
        DateTime invoiceDate,
        Guid? supplierId,
        Guid? warehouseId,
        PaymentType paymentType,
        Guid? createdByUserId,
        string? notes)
    {
        Number = number;
        InvoiceDate = invoiceDate;
        SupplierId = supplierId;
        WarehouseId = warehouseId;
        PaymentType = paymentType;
        CreatedByUserId = createdByUserId;
        Notes = notes;
    }

    /// <summary>
    /// الوردية اللي اتحركت فيها النقدية — بتتحدد وقت الدفع لو الحركة كاش وفيه وردية مفتوحة.
    /// من غيرها الحركة بتغيّر الدرج من غير ما الوردية تعرف، فالإقفال بيطلع زيادة وهمية.
    /// </summary>
    public Guid? CashierShiftId { get; private set; }

    /// <summary>ربط الحركة بالوردية المفتوحة وقت الدفع (بتتنده من الـcommand بعد الإنشاء).</summary>
    public void AttachToShift(Guid? cashierShiftId) => CashierShiftId = cashierShiftId;

    public static PurchaseInvoice Create(
        string number,
        DateTime invoiceDate,
        Guid? supplierId,
        Guid? warehouseId = null,
        PaymentType paymentType = PaymentType.Cash,
        Guid? createdByUserId = null,
        string? notes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        return new PurchaseInvoice(number, invoiceDate, supplierId, warehouseId, paymentType, createdByUserId, notes);
    }

    public void AddItem(
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitCost,
        decimal discountAmount = 0,
        string? lotNumber = null,
        DateOnly? productionDate = null,
        DateOnly? expiryDate = null)
    {
        EnsureIsDraft();

        var line = PurchaseInvoiceItem.Create(
            Id,
            itemId,
            itemUnitId,
            quantity,
            unitCost,
            discountAmount,
            lotNumber,
            productionDate,
            expiryDate);
        Items.Add(line);
        RecalculateTotals();
        Touch();
    }

    public void SetPayment(decimal paidAmount)
    {
        if (paidAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(paidAmount), "المبلغ المدفوع لا يمكن أن يكون سالباً.");
        }

        if (paidAmount > Total)
        {
            throw new InvalidOperationException("المبلغ المدفوع أكبر من إجمالي الفاتورة.");
        }

        PaidAmount = paidAmount;
        Touch();
    }

    public void MarkPosted()
    {
        if (Items.Count == 0)
        {
            throw new InvalidOperationException("لا يمكن ترحيل فاتورة بدون بنود.");
        }
        
        if (Status == InvoiceStatus.Void)
        {
            throw new InvalidOperationException("لا يمكن ترحيل فاتورة ملغاة.");
        }
        
        Status = InvoiceStatus.Posted;
        
        if (SupplierId.HasValue)
        {
            RaiseDomainEvent(new SupplierBalanceUpdatedDomainEvent(SupplierId.Value, Total, $"فاتورة مشتريات {Number}"));
        }
        
        Touch();
    }

    public void Void()
    {
        if (Status == InvoiceStatus.Void)
        {
            throw new InvalidOperationException("الفاتورة ملغاة بالفعل.");
        }

        Status = InvoiceStatus.Void;
        PaidAmount = 0;
        Touch();
    }

    private void EnsureIsDraft()
    {
        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("لا يمكن تعديل فاتورة تم ترحيلها أو إلغاؤها.");
        }
    }

    public void UpdatePaymentState(decimal totalPaidFromAllocations)
    {
        PaidAmount = totalPaidFromAllocations;
        Touch();
    }

    public void RegisterReturn(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "المبلغ يجب أن يكون أكبر من صفر.");
        }

        if (ReturnedAmount + amount > Total)
        {
            throw new InvalidOperationException("إجمالي المردود يتجاوز قيمة الفاتورة.");
        }

        ReturnedAmount += amount;
        Touch();
    }

    public void SetJournalEntry(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        Touch();
    }

    private void RecalculateTotals()
    {
        SubTotal = Items.Sum(i => i.UnitCost * i.Quantity);
        DiscountAmount = Items.Sum(i => i.DiscountAmount);
        Total = SubTotal - DiscountAmount;

        if (PaidAmount > Total)
        {
            PaidAmount = Total;
        }
    }
}


