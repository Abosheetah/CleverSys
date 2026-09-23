using CleverSys.Domain.Common;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// تخصيص سند قبض — ربط جزء من مبلغ السند بفاتورة محددة.
/// </summary>
public class CustomerPaymentAllocation : Entity
{
    public Guid CustomerPaymentId { get; private set; }
    public CustomerPayment? CustomerPayment { get; private set; }
    public Guid SalesInvoiceId { get; private set; }
    public SalesInvoice? SalesInvoice { get; private set; }

    /// <summary>المبلغ المخصص لهذه الفاتورة.</summary>
    public decimal AllocatedAmount { get; private set; }

    /// <summary>سعر الصرف المعتمد عند التخصيص.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    /// <summary>هل تم المطابقة/التسوية بنجاح.</summary>
    public bool IsReconciled { get; private set; }

    protected CustomerPaymentAllocation()
    {
    }

    private CustomerPaymentAllocation(
        Guid customerPaymentId,
        Guid salesInvoiceId,
        decimal allocatedAmount,
        decimal exchangeRate)
    {
        CustomerPaymentId = customerPaymentId;
        SalesInvoiceId = salesInvoiceId;
        AllocatedAmount = allocatedAmount;
        ExchangeRate = exchangeRate;
    }

    public static CustomerPaymentAllocation Create(
        Guid customerPaymentId,
        Guid salesInvoiceId,
        decimal allocatedAmount,
        decimal exchangeRate = 1m)
    {
        if (allocatedAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(allocatedAmount), "المبلغ المخصص يجب أن يكون أكبر من صفر.");
        }

        if (exchangeRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "سعر الصرف يجب أن يكون أكبر من صفر.");
        }

        return new CustomerPaymentAllocation(
            customerPaymentId,
            salesInvoiceId,
            allocatedAmount,
            exchangeRate);
    }

    public void MarkReconciled()
    {
        IsReconciled = true;
    }
}
