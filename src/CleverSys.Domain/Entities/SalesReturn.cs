using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// مردود بيع — استرجاع أصناف من فاتورة بيع مرحلة إلى المخزن، مع ملاحظة اختيارية.
/// </summary>
public class SalesReturn : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime ReturnDate { get; private set; }

    public Guid SalesInvoiceId { get; private set; }
    public SalesInvoice? SalesInvoice { get; private set; }

    public Guid? WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    public Guid? CustomerId { get; private set; }
    public Customer? Customer { get; private set; }

    public PaymentType PaymentType { get; private set; } = PaymentType.Cash;
    public decimal Total { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>سبب المرتجع — إلزامي (قرار الخطة: مفيش مرتجع من غير سبب مكتوب).</summary>
    public string? ReturnReason { get; private set; }

    public ICollection<SalesReturnItem> Items { get; private set; } = [];

    protected SalesReturn() { }

    private SalesReturn(
        string number,
        Guid salesInvoiceId,
        Guid? warehouseId,
        Guid? customerId,
        PaymentType paymentType,
        string? notes,
        DateTime? returnDate)
    {
        Number = number;
        SalesInvoiceId = salesInvoiceId;
        WarehouseId = warehouseId;
        CustomerId = customerId;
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

    public static SalesReturn Create(
        string number,
        Guid salesInvoiceId,
        Guid? warehouseId,
        Guid? customerId,
        PaymentType paymentType,
        string? notes = null,
        DateTime? returnDate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        return new SalesReturn(number, salesInvoiceId, warehouseId, customerId, paymentType, notes, returnDate);
    }

    /// <summary>تسجيل سبب المرتجع.</summary>
    public void SetReason(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        ReturnReason = reason.Trim();
        Touch();
    }

    public void AddItem(
        Guid salesInvoiceItemId,
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal unitPrice)
    {
        var line = SalesReturnItem.Create(Id, salesInvoiceItemId, itemId, itemUnitId, quantity, unitPrice);
        Items.Add(line);
        RecalculateTotal();
        Touch();
    }

    public void PostReturn()
    {
        if (CustomerId.HasValue)
        {
            var totalReturned = Total;
            RaiseDomainEvent(new CustomerBalanceUpdatedDomainEvent(CustomerId.Value, -totalReturned, $"مرتجع مبيعات {Number}"));
        }
        Touch();
    }

    private void RecalculateTotal()
    {
        Total = Items.Sum(i => i.LineTotal);
    }
}

