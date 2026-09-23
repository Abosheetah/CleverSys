using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// دفتر أستاذ العميل — السجل التاريخي لكافة الحركات المالية (فواتير، سندات، تسويات).
/// يُستخدم هذا الجدول لاستخراج كشف الحساب والتحقق من الرصيد التراكمي.
/// </summary>
[Obsolete("جدول قديم لا يُكتَب من معالجة النظام (لا توجد أوامر تُنشئ صفوفاً فيه) — " +
    "كشف حساب العميل وأرصدته تُشتق مباشرة من القيود المحاسبية (JournalEntry) دون تخزين. محفوظ للتوثيق فقط ويُحافظ على مخططه لعدم الحاجة لمهاجرة.")]
public class CustomerLedger : AuditableEntity
{
    public Guid CustomerId { get; private set; }
    public Customer? Customer { get; private set; }
    
    public DateTime TransactionDate { get; private set; }
    public string ReferenceNumber { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    
    public LedgerEntryType EntryType { get; private set; }
    
    /// <summary>المبالغ التي تزيد مديونية العميل (مثل الفواتير).</summary>
    public decimal Debit { get; private set; }
    
    /// <summary>المبالغ التي تخفض مديونية العميل (مثل سندات القبض).</summary>
    public decimal Credit { get; private set; }
    
    /// <summary>الرصيد التراكمي للعميل لحظة هذه الحركة.</summary>
    public decimal RunningBalance { get; private set; }
    
    public bool IsReconciled { get; private set; }

    protected CustomerLedger() { }

    private CustomerLedger(
        Guid customerId, 
        DateTime transactionDate, 
        string referenceNumber, 
        string description, 
        LedgerEntryType entryType, 
        decimal debit, 
        decimal credit, 
        decimal runningBalance,
        bool isReconciled = false)
    {
        CustomerId = customerId;
        TransactionDate = transactionDate;
        ReferenceNumber = referenceNumber;
        Description = description;
        EntryType = entryType;
        Debit = debit;
        Credit = credit;
        RunningBalance = runningBalance;
        IsReconciled = isReconciled;
    }

    public static CustomerLedger Create(
        Guid customerId, 
        DateTime transactionDate, 
        string referenceNumber, 
        string description, 
        LedgerEntryType entryType, 
        decimal debit, 
        decimal credit, 
        decimal runningBalance,
        bool isReconciled = false)
    {
        return new CustomerLedger(customerId, transactionDate, referenceNumber, description, entryType, debit, credit, runningBalance, isReconciled);
    }

    public void MarkAsReconciled()
    {
        IsReconciled = true;
        Touch();
    }
}
