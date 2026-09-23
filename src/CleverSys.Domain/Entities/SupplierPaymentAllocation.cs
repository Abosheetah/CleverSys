using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Entities;

/// <summary>
/// تخصيص سند صرف مورد — ربط جزء من مبلغ السند بفاتورة شراء محددة.
/// </summary>
public class SupplierPaymentAllocation : Entity
{
    public Guid SupplierPaymentId { get; private set; }
    public SupplierPayment? SupplierPayment { get; private set; }
    public Guid PurchaseInvoiceId { get; private set; }
    public PurchaseInvoice? PurchaseInvoice { get; private set; }

    public decimal AllocatedAmount { get; private set; }
    public decimal ExchangeRate { get; private set; } = 1m;

    protected SupplierPaymentAllocation() { }

    private SupplierPaymentAllocation(
        Guid supplierPaymentId,
        Guid purchaseInvoiceId,
        decimal allocatedAmount,
        decimal exchangeRate)
    {
        SupplierPaymentId = supplierPaymentId;
        PurchaseInvoiceId = purchaseInvoiceId;
        AllocatedAmount = allocatedAmount;
        ExchangeRate = exchangeRate;
    }

    public static SupplierPaymentAllocation Create(
        Guid supplierPaymentId,
        Guid purchaseInvoiceId,
        decimal allocatedAmount,
        decimal exchangeRate = 1m)
    {
        if (allocatedAmount <= 0) throw new ArgumentOutOfRangeException(nameof(allocatedAmount));
        return new SupplierPaymentAllocation(supplierPaymentId, purchaseInvoiceId, allocatedAmount, exchangeRate);
    }
}
