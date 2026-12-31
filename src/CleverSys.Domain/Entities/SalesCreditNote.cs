using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إشعار دائن — يخفض مديونية العميل (إرجاع مالي، تصحيح فرط التسعير، مسموحات).
/// يُرحّل قيداً مالياً: Dr إيرادات المردودات + Cr ذمم العملاء.
/// </summary>
public class SalesCreditNote : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime NoteDate { get; private set; }

    public Guid? SalesInvoiceId { get; private set; }
    public SalesInvoice? SalesInvoice { get; private set; }

    public Guid? SalesReturnId { get; private set; }
    public SalesReturn? SalesReturn { get; private set; }

    public Guid CustomerId { get; private set; }
    public Customer? Customer { get; private set; }

    public string ReasonForIssue { get; private set; } = string.Empty;

    public decimal SubTotal { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }

    public NoteStatus Status { get; private set; } = NoteStatus.Draft;
    public NoteSettlementState SettlementState { get; private set; } = NoteSettlementState.Open;

    public Guid? PostedByUserId { get; private set; }
    public DateTime? PostedAt { get; private set; }

    public Guid? ReversalNoteId { get; private set; }
    public Guid? SettlementJournalEntryId { get; private set; }
    public string? SettledByUserId { get; private set; }

    public ICollection<SalesCreditNoteItem> Items { get; private set; } = [];

    protected SalesCreditNote() { }

    private SalesCreditNote(
        string number,
        DateTime noteDate,
        Guid? salesInvoiceId,
        Guid? salesReturnId,
        Guid customerId,
        string reasonForIssue,
        decimal subTotal,
        decimal taxRate,
        decimal taxAmount,
        decimal total,
        bool standaloneAllowed)
    {
        if (salesInvoiceId is null && salesReturnId is null && !standaloneAllowed)
        {
            throw new InvalidOperationException("يجب ربط إشعار الدائن بفاتورة بيع أو مردود بيع — الإصدار المستقل مسموح للأدمن فقط.");
        }

        Number = number;
        NoteDate = noteDate;
        SalesInvoiceId = salesInvoiceId;
        SalesReturnId = salesReturnId;
        CustomerId = customerId;
        ReasonForIssue = reasonForIssue;
        SubTotal = subTotal;
        TaxRate = taxRate;
        TaxAmount = taxAmount;
        Total = total;
    }

    /// <summary>
    /// الوردية اللي اتحركت فيها النقدية — بتتحدد وقت الدفع لو الحركة كاش وفيه وردية مفتوحة.
    /// من غيرها الحركة بتغيّر الدرج من غير ما الوردية تعرف، فالإقفال بيطلع زيادة وهمية.
    /// </summary>
    public Guid? CashierShiftId { get; private set; }

    /// <summary>ربط الحركة بالوردية المفتوحة وقت الدفع (بتتنده من الـcommand بعد الإنشاء).</summary>
    public void AttachToShift(Guid? cashierShiftId) => CashierShiftId = cashierShiftId;

    public static SalesCreditNote Create(
        string number,
        DateTime noteDate,
        Guid? salesInvoiceId,
        Guid? salesReturnId,
        Guid customerId,
        string reasonForIssue,
        decimal subTotal,
        decimal taxRate,
        decimal taxAmount,
        decimal total,
        bool standaloneAllowed = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        if (subTotal < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(subTotal), "القيمة الأساسية لا يمكن أن تكون سالبة.");
        }

        if (taxRate < 0 || taxRate > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(taxRate), "نسبة الضريبة يجب أن بين صفر وواحد.");
        }

        if (taxAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(taxAmount), "قيمة الضريبة لا يمكن أن تكون سالبة.");
        }

        if (Math.Abs(subTotal + taxAmount - total) > 0.01m)
        {
            throw new InvalidOperationException("المبلغ الإجمالي يجب أن يساوي القيمة الأساسية مضافاً لها الضريبة.");
        }

        return new SalesCreditNote(number, noteDate, salesInvoiceId, salesReturnId, customerId, reasonForIssue, subTotal, taxRate, taxAmount, total, standaloneAllowed);
    }

    public void AddItem(Guid? salesInvoiceItemId, Guid itemId, Guid itemUnitId, decimal quantity, decimal unitPrice)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن أكبر من صفر.");
        }

        if (unitPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "السعر لا يمكن أن يكون سالباً.");
        }

        var line = SalesCreditNoteItem.Create(Id, salesInvoiceItemId, itemId, itemUnitId, quantity, unitPrice);
        Items.Add(line);
        Touch();
    }

    public void Post(Guid postedByUserId)
    {
        if (Status != NoteStatus.Draft)
        {
            throw new InvalidOperationException("يمكن ترحيل الإشعار في حالة المسودة فقط.");
        }

        Status = NoteStatus.Posted;
        PostedByUserId = postedByUserId;
        PostedAt = DateTime.UtcNow;
        Touch();
    }

    public void MarkSettled(Guid journalEntryId, string? settledByUserId)
    {
        if (Status != NoteStatus.Posted)
        {
            throw new InvalidOperationException("لا يمكن تسجيل السداد على إشعار غير مرحّل.");
        }

        if (SettlementState == NoteSettlementState.Settled)
        {
            throw new InvalidOperationException("الإشعار مسدد بالفعل.");
        }

        SettlementState = NoteSettlementState.Settled;
        SettlementJournalEntryId = journalEntryId;
        SettledByUserId = settledByUserId;
        Touch();
    }

    public void MarkReversed(Guid reversalNoteId)
    {
        if (Status != NoteStatus.Posted)
        {
            throw new InvalidOperationException("لا يمكن عكس إشعار غير مرحّل.");
        }

        ReversalNoteId = reversalNoteId;
        Status = NoteStatus.Reversed;
        Touch();
    }
}

