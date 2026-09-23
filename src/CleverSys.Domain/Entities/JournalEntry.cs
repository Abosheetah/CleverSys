using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// قيد محاسبي — مجموعة من الأطراف المدينة والدائنة، يجب أن يكون متزناً قبل الترحيل.
/// تُنشأ تلقائياً من الحركات (بيع، شراء، مصروف، سداد...).
/// </summary>
public class JournalEntry : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime PostingDate { get; private set; }
    public string? Description { get; private set; }
    public bool IsPosted { get; private set; }
    public DateTime? PostedAt { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public bool IsReversed { get; private set; }
    public Guid? ReversalEntryId { get; private set; }

    /// <summary>نوع اليومية (مبيعات، مشتريات، مقبوضات، مصروفات، افتتاحي...).</summary>
    public JournalType JournalType { get; private set; } = JournalType.General;

    /// <summary>نوع المستند المصدر للقيد (فاتورة بيع، سند قبض، مصروف...).</summary>
    public PostingSourceType? SourceType { get; private set; }

    /// <summary>معرّف العملية المصدر — يمنع الترحيل المزدوج ويمكن من التراجع المحكم.</summary>
    public Guid? SourceId { get; private set; }

    /// <summary>رقم المستند المصدر (مثال: S-00001) لعرضه في التقارير.</summary>
    public string? SourceNumber { get; private set; }

    public ICollection<JournalEntryLine> Lines { get; private set; } = [];

    public decimal DebitTotal => Lines.Sum(l => l.Debit);
    public decimal CreditTotal => Lines.Sum(l => l.Credit);
    public bool IsBalanced => DebitTotal == CreditTotal;

    protected JournalEntry()
    {
    }

    private JournalEntry(
        string number,
        DateTime postingDate,
        string? description,
        Guid? createdByUserId,
        JournalType journalType,
        PostingSourceType? sourceType,
        Guid? sourceId,
        string? sourceNumber)
    {
        Number = number;
        PostingDate = postingDate;
        Description = description;
        CreatedByUserId = createdByUserId;
        JournalType = journalType;
        SourceType = sourceType;
        SourceId = sourceId;
        SourceNumber = sourceNumber;
    }

    public static JournalEntry Create(
        string number,
        DateTime postingDate,
        string? description = null,
        Guid? createdByUserId = null,
        JournalType journalType = JournalType.General,
        PostingSourceType? sourceType = null,
        Guid? sourceId = null,
        string? sourceNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        return new JournalEntry(number, postingDate, description, createdByUserId, journalType, sourceType, sourceId, sourceNumber);
    }

    public void AddLine(Guid accountId, decimal debit, decimal credit, string? description = null, Guid? customerId = null, Guid? supplierId = null)
    {
        if (IsPosted)
        {
            throw new InvalidOperationException("لا يمكن تعديل قيد تم ترحيله.");
        }

        Lines.Add(JournalEntryLine.Create(Id, accountId, debit, credit, description, customerId, supplierId));
    }

    public void Post()
    {
        if (Lines.Count < 2)
        {
            throw new InvalidOperationException("القيد يجب أن يحتوي على طرفين على الأقل.");
        }

        if (!IsBalanced)
        {
            throw new InvalidOperationException("القيد غير متزن — يجب تساوي المدين مع الدائن.");
        }

        IsPosted = true;
        PostedAt = DateTime.UtcNow;
        Touch();
    }

    public void Unpost()
    {
        IsPosted = false;
        PostedAt = null;
        Touch();
    }

    public void MarkReversed(Guid reversalEntryId)
    {
        if (!IsPosted)
        {
            throw new InvalidOperationException("لا يمكن عكس قيد غير مرحّل.");
        }

        if (IsReversed)
        {
            throw new InvalidOperationException("القيد معكوس بالفعل.");
        }

        ReversalEntryId = reversalEntryId;
        IsReversed = true;
        Touch();
    }
}