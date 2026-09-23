using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// تخصيص دفعات — يربط مبلغ معين من سند قبض بفاتورة محددة.
/// </summary>
[Obsolete("جزء من نموذج السندات القديم — حلّ محلّه CustomerPaymentAllocation (المطابقة على الفواتير) " +
    "دون كتابة أي صفوف هنا. محفوظ للتوثيق فقط ولا يُستخدم.")]
public class PaymentAllocation : Entity
{
    public Guid PaymentId { get; private set; }
    public CustomerPayment? Payment { get; private set; }
    
    public Guid InvoiceId { get; private set; }
    public SalesInvoice? Invoice { get; private set; }
    
    public decimal Amount { get; private set; }
    public DateTime AllocatedAt { get; private set; }

    protected PaymentAllocation() { }

    private PaymentAllocation(Guid paymentId, Guid invoiceId, decimal amount)
    {
        PaymentId = paymentId;
        InvoiceId = invoiceId;
        Amount = amount;
        AllocatedAt = DateTime.UtcNow;
    }

    public static PaymentAllocation Create(Guid paymentId, Guid invoiceId, decimal amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "مبلغ التخصيص يجب أن يكون أكبر من صفر.");
        
        return new PaymentAllocation(paymentId, invoiceId, amount);
    }
}
