using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// سند قبض من عميل — دفعة تقلل من رصيد مديونية العميل وقد تُسنَد لفواتير متعددة (Allocations)
/// أو تُسجَّل على الحساب (Unallocated) لتنزيلها لاحقاً.
/// </summary>
public class CustomerPayment : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public Customer? Customer { get; private set; }
    public DateTime PaymentDate { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; } = PaymentMethod.Cash;
    public CustomerPaymentAllocationMode Mode { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Draft;


    /// <summary>المبلغ الإجمالي المخصص للفواتير.</summary>
    public decimal AllocatedTotal => Allocations.Sum(a => a.AllocatedAmount);

    /// <summary>رقم القيد المحاسبي المرتبط بالسند.</summary>
    public Guid? JournalEntryId { get; private set; }
    public JournalEntry? JournalEntry { get; private set; }

    public Guid? CashierShiftId { get; private set; }
    public CashierShift? CashierShift { get; private set; }
    public Guid? AccountId { get; private set; }
    public Account? Account { get; private set; }

    /// <summary>عملة السداد — فاضية تعني العملة الأساسية.</summary>
    public Guid? CurrencyId { get; private set; }
    public Currency? Currency { get; private set; }

    /// <summary>سعر الصرف المعتمد وقت السداد (العملة مقابل العملة الأساسية).</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    /// <summary>الفرق المالي المسموح به (Write-off / Payment Difference).</summary>
    public decimal DifferenceAmount { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>الفواتير المُسندة لهذا السند.</summary>
    public ICollection<CustomerPaymentAllocation> Allocations { get; private set; } = [];

    protected CustomerPayment()
    {
    }

    private CustomerPayment(
        string number,
        Guid customerId,
        DateTime paymentDate,
        decimal amount,
        PaymentMethod paymentMethod,
        CustomerPaymentAllocationMode mode,
        Guid? cashierShiftId,
        string? notes,
        Guid? currencyId,
        decimal exchangeRate,
        decimal differenceAmount)
    {
        Number = number;
        CustomerId = customerId;
        PaymentDate = paymentDate;
        Amount = amount;
        PaymentMethod = paymentMethod;
        Mode = mode;
        CashierShiftId = cashierShiftId;
        Notes = notes;
        CurrencyId = currencyId;
        ExchangeRate = exchangeRate;
        DifferenceAmount = differenceAmount;
    }

    public static CustomerPayment Create(
        string number,
        Guid customerId,
        DateTime paymentDate,
        decimal amount,
        PaymentMethod paymentMethod = PaymentMethod.Cash,
        CustomerPaymentAllocationMode mode = CustomerPaymentAllocationMode.OnInvoice,
        Guid? cashierShiftId = null,
        string? notes = null,
        Guid? currencyId = null,
        decimal exchangeRate = 1m,
        decimal differenceAmount = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة السداد يجب أن تكون أكبر من صفر.");
        }

        if (exchangeRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "سعر الصرف يجب أن يكون أكبر من صفر.");
        }

        return new CustomerPayment(
            number,
            customerId,
            paymentDate,
            amount,
            paymentMethod,
            mode,
            cashierShiftId,
            notes,
            currencyId,
            exchangeRate,
            differenceAmount);
    }

    public void SetJournalEntry(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        Touch();
    }

    public void AddAllocation(CustomerPaymentAllocation allocation)
    {
        if (Mode != CustomerPaymentAllocationMode.OnInvoice)
        {
            throw new InvalidOperationException("لا يمكن تخصيص سند «على الحساب» على فواتير.");
        }

        Allocations.Add(allocation);
        Touch();
    }

    public void Post()
    {
        if (Status != PaymentStatus.Draft)
        {
            throw new InvalidOperationException("يمكن ترحيل السندات في حالة المسودة فقط.");
        }
        Status = PaymentStatus.Posted;
        
        // إطلاق حدث تحديث الرصيد (سند القبض يقلل مديونية العميل - مبلغ سالب)
        RaiseDomainEvent(new CustomerBalanceUpdatedDomainEvent(CustomerId, -Amount, $"ترحيل سند قبض {Number}"));
        
        Touch();
    }



    public void Cancel()
    {
        if (Allocations.Any())
        {
            throw new InvalidOperationException("لا يمكن إلغاء سند مرتبط بفواتير. قم بإلغاء التخصيصات أولاً.");
        }
        Status = PaymentStatus.Cancelled;
        Touch();
    }
}
