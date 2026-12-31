using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

public class SupplierPayment : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public Supplier? Supplier { get; private set; }
    public DateTime PaymentDate { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; } = PaymentMethod.Cash;
    public SupplierPaymentAllocationMode Mode { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Draft;
    public Guid? JournalEntryId { get; private set; }
    public JournalEntry? JournalEntry { get; private set; }
    public string? Notes { get; private set; }

    public decimal AllocatedTotal => Allocations.Sum(a => a.AllocatedAmount);
    public ICollection<SupplierPaymentAllocation> Allocations { get; private set; } = [];

    protected SupplierPayment() { }

    private SupplierPayment(
        string number,
        Guid supplierId,
        DateTime paymentDate,
        decimal amount,
        PaymentMethod paymentMethod,
        SupplierPaymentAllocationMode mode,
        Guid? journalEntryId,
        string? notes)
    {
        Number = number;
        SupplierId = supplierId;
        PaymentDate = paymentDate;
        Amount = amount;
        PaymentMethod = paymentMethod;
        Mode = mode;
        JournalEntryId = journalEntryId;
        Notes = notes;
    }

    /// <summary>
    /// الوردية اللي اتحركت فيها النقدية — بتتحدد وقت الدفع لو الحركة كاش وفيه وردية مفتوحة.
    /// من غيرها الحركة بتغيّر الدرج من غير ما الوردية تعرف، فالإقفال بيطلع زيادة وهمية.
    /// </summary>
    public Guid? CashierShiftId { get; private set; }

    /// <summary>ربط الحركة بالوردية المفتوحة وقت الدفع (بتتنده من الـcommand بعد الإنشاء).</summary>
    public void AttachToShift(Guid? cashierShiftId) => CashierShiftId = cashierShiftId;

    public static SupplierPayment Create(
        string number,
        Guid supplierId,
        DateTime paymentDate,
        decimal amount,
        PaymentMethod paymentMethod = PaymentMethod.Cash,
        SupplierPaymentAllocationMode mode = SupplierPaymentAllocationMode.OnAccount,
        string? notes = null)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        return new SupplierPayment(number, supplierId, paymentDate, amount, paymentMethod, mode, null, notes);
    }

    public void AddAllocation(SupplierPaymentAllocation allocation)
    {
        Allocations.Add(allocation);
        Touch();
    }

    public void Post()
    {
        if (Status != PaymentStatus.Draft) throw new InvalidOperationException("يمكن ترحيل السند في حالة المسودة فقط.");
        Status = PaymentStatus.Posted;
        
        RaiseDomainEvent(new SupplierBalanceUpdatedDomainEvent(SupplierId, -Amount, $"سند صرف {Number}"));
        
        Touch();
    }

    public void SetJournalEntry(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        Touch();
    }
}

