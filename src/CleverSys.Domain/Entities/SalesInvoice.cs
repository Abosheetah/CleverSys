using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// فاتورة البيع — كاش/آجل/تقسيط، مع بنود، دفع جزئي، ومخزن ووردية مرتبطة بها.
/// </summary>
public class SalesInvoice : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime InvoiceDate { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Customer? Customer { get; private set; }
    public Guid? WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }
    public PaymentType PaymentType { get; private set; } = PaymentType.Cash;
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Draft;
    public Guid? CashierShiftId { get; private set; }
    public CashierShift? CashierShift { get; private set; }
    public Guid? CreatedByUserId { get; private set; }

    public decimal SubTotal { get; private set; }

    /// <summary>إجمالي خصومات البنود (كل بند بيحمل خصمه).</summary>
    public decimal DiscountAmount { get; private set; }

    /// <summary>خصم على إجمالي الفاتورة — مش مربوط ببند معين.</summary>
    public decimal InvoiceDiscountAmount { get; private set; }

    public decimal Total { get; private set; }
    public decimal PaidAmount { get; private set; }

    /// <summary>عملة الفاتورة — خالية تعني العملة الأساسية للنظام.</summary>
    public Guid? CurrencyId { get; private set; }
    public Currency? Currency { get; private set; }

    /// <summary>سعر الصرف المعتمد وقت الإصدار (العملة مقابل العملة الأساسية).</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    /// <summary>إجمالي قيمة البضاعة المرتجعة من الفاتورة — يقلل رصيد المديونية على الفاتورة.</summary>
    public decimal ReturnedAmount { get; private set; }

    /// <summary>إجمالي إشعارات الدائن المرتبطة بالفاتورة — يقلل رصيد المديونية.</summary>
    public decimal CreditNoteAmount { get; private set; }

    /// <summary>إجمالي إشعارات المدين المرتبطة بالفاتورة — يزيد رصيد المديونية.</summary>
    public decimal DebitNoteAmount { get; private set; }

    public string? Notes { get; private set; }

    public decimal RemainingAmount => Total + DebitNoteAmount - PaidAmount - ReturnedAmount - CreditNoteAmount;

    /// <summary>حالة السداد المشتقة (مثل payment_state في Odoo).</summary>
    public InvoicePaymentState PaymentState
    {
        get
        {
            if (RemainingAmount <= 0)
            {
                return InvoicePaymentState.Paid;
            }

            return PaidAmount > 0 || ReturnedAmount > 0 || CreditNoteAmount > 0
                ? InvoicePaymentState.Partial
                : InvoicePaymentState.Unpaid;
        }
    }

    public ICollection<SalesInvoiceItem> Items { get; private set; } = [];
    public InstallmentPlan? InstallmentPlan { get; private set; }

    protected SalesInvoice()
    {
    }

    private SalesInvoice(
        string number,
        DateTime invoiceDate,
        Guid? customerId,
        Guid? warehouseId,
        PaymentType paymentType,
        Guid? cashierShiftId,
        Guid? createdByUserId,
        string? notes)
    {
        Number = number;
        InvoiceDate = invoiceDate;
        CustomerId = customerId;
        WarehouseId = warehouseId;
        PaymentType = paymentType;
        CashierShiftId = cashierShiftId;
        CreatedByUserId = createdByUserId;
        Notes = notes;
    }

    public static SalesInvoice Create(
        string number,
        DateTime invoiceDate,
        Guid? customerId,
        Guid? warehouseId = null,
        PaymentType paymentType = PaymentType.Cash,
        Guid? cashierShiftId = null,
        Guid? createdByUserId = null,
        string? notes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        if (paymentType != PaymentType.Cash && customerId is null)
        {
            throw new InvalidOperationException("الفاتورة الآجلة أو بالتقسيط تتطلب تحديد عميل.");
        }

        return new SalesInvoice(
            number,
            invoiceDate,
            customerId,
            warehouseId,
            paymentType,
            cashierShiftId,
            createdByUserId,
            notes);
    }

    public void SetCustomer(Guid? customerId)
    {
        if (customerId is null && PaymentType != PaymentType.Cash)
        {
            throw new InvalidOperationException("الفاتورة الآجلة أو بالتقسيط تتطلب تحديد عميل.");
        }

        CustomerId = customerId;
        Touch();
    }

    public void AddItem(
        Guid itemId,
        Guid itemUnitId,
        decimal quantity,
        decimal defaultPrice,
        decimal finalPrice,
        decimal discountAmount = 0,
        string? scannedBarcode = null,
        string? variantDescription = null)
    {
        EnsureIsDraft();

        var line = SalesInvoiceItem.Create(Id, itemId, itemUnitId, quantity, defaultPrice, finalPrice, discountAmount, scannedBarcode, variantDescription);
        Items.Add(line);
        RecalculateTotals();
        Touch();
    }

    public void RemoveItem(Guid itemId)
    {
        EnsureIsDraft();

        var line = Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new InvalidOperationException("البند غير موجود في الفاتورة.");
        Items.Remove(line);
        RecalculateTotals();
        Touch();
    }

    public void SetWarehouse(Guid? warehouseId)
    {
        EnsureIsDraft();
        WarehouseId = warehouseId;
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

    public InstallmentPlan AddInstallmentPlan(int installmentCount, decimal downPayment, DateTime startDate)
    {
        EnsureIsDraft();

        if (PaymentType != PaymentType.Installment)
        {
            throw new InvalidOperationException("الخطة التقسيطية مسموحة فقط لفاتورة البيع بالتقسيط.");
        }

        if (paidOrDownPaymentExceedsTotal(downPayment))
        {
            throw new InvalidOperationException("المقدم أكبر من إجمالي الفاتورة.");
        }

        var financedAmount = Total - downPayment;
        var plan = InstallmentPlan.Create(Id, installmentCount, downPayment, financedAmount, startDate);
        InstallmentPlan = plan;
        Touch();

        return plan;
    }

    public void RegisterReturn(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة المردود يجب أن تكون أكبر من صفر.");
        }

        if (ReturnedAmount + amount > Total + DebitNoteAmount - CreditNoteAmount)
        {
            throw new InvalidOperationException("إجمالي المردودات يتجاوز قيمة الفاتورة.");
        }

        ReturnedAmount += amount;
        Touch();
    }

    public void RegisterDebitNote(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة إشعار المدين يجب أن تكون أكبر من صفر.");
        }

        DebitNoteAmount += amount;
        Touch();
    }

    public void RegisterCreditNote(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة إشعار الدائن يجب أن تكون أكبر من صفر.");
        }

        if (CreditNoteAmount + amount > Total + DebitNoteAmount - PaidAmount - ReturnedAmount)
        {
            throw new InvalidOperationException("إجمالي إشعارات الدائن يتجاوز الرصيد المتبقي للفاتورة.");
        }

        CreditNoteAmount += amount;
        Touch();
    }

    /// <summary>تسجيل دفعة قادمة (سداد قسط/دفعة جزئية) — يزيد المدفوع ويقلل المتبقي.</summary>
    public void RecordPayment(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "الدفعة يجب أن تكون أكبر من صفر.");
        }

        if (PaidAmount + amount > Total + DebitNoteAmount - ReturnedAmount - CreditNoteAmount)
        {
            throw new InvalidOperationException("إجمالي الدفعات يتجاوز الرصيد المتبقي للفاتورة.");
        }

        PaidAmount += amount;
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
        RaiseDomainEvent(new InvoicePostedDomainEvent(Id, Number, InvoiceDate));
        Touch();
    }

    public void UpdatePaymentState(decimal totalPaidFromAllocations)
    {
        PaidAmount = totalPaidFromAllocations;
        Touch();
    }


    private void EnsureIsDraft()
    {
        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("لا يمكن تعديل فاتورة تم ترحيلها أو إلغاؤها.");
        }
    }

    private bool paidOrDownPaymentExceedsTotal(decimal downPayment) => downPayment > Total;

    /// <summary>
    /// خصم على إجمالي الفاتورة (مش على بند). بيتحسب بعد خصومات البنود،
    /// ومش بيقدر ينزّل الإجمالي تحت الصفر.
    /// </summary>
    public void ApplyInvoiceDiscount(decimal amount)
    {
        if (amount < 0m)
        {
            throw new InvalidOperationException("خصم الفاتورة لا يمكن يكون سالب.");
        }

        InvoiceDiscountAmount = amount;
        RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        SubTotal = Items.Sum(i => i.FinalPrice * i.Quantity);
        DiscountAmount = Items.Sum(i => i.DiscountAmount);

        // خصومات البنود زي ما هي (ممكن توصل لإجمالي سالب لو الخصم أكبر من البند — سلوك قديم مقصود).
        // خصم الفاتورة بس هو اللي بيتقصّر عشان ما ينزّلش الإجمالي تحت الصفر بنفسه.
        var netBeforeInvoiceDiscount = SubTotal - DiscountAmount;
        var invoiceDiscountLimit = netBeforeInvoiceDiscount < 0m ? 0m : netBeforeInvoiceDiscount;
        if (InvoiceDiscountAmount > invoiceDiscountLimit)
        {
            InvoiceDiscountAmount = invoiceDiscountLimit;
        }

        Total = netBeforeInvoiceDiscount - InvoiceDiscountAmount;

        if (PaidAmount > Total)
        {
            PaidAmount = Total;
        }
    }
}