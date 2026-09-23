using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// حركة خزينة/بنك — تسجل كل عملية دخول أو خروج للمال من حساب مالي محدد.
/// </summary>
[Obsolete("تصميم قديم تجريبي لم يرتقِ لجدول في قاعدة البيانات (غير مُعرّف في AppDbContext) — " +
    "حركات النقد تُنجز الآن حصرياً عبر القيود المحاسبية (JournalEntry) ولا تُسجَّل هنا. أُبقي للتوثيق فقط ولا يُستخدم.")]
public class CashTransaction : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public Account? Account { get; private set; }

    public DateTime TransactionDate { get; private set; }
    public decimal Amount { get; private set; }
    public TransactionType Type { get; private set; }
    
    public string Reference { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;

    public Guid? SourceId { get; private set; } // Id of the payment/invoice/transfer
    public string? SourceType { get; private set; } // "CustomerPayment", "SupplierPayment", "Transfer"

    protected CashTransaction() { }

    private CashTransaction(
        Guid accountId,
        DateTime transactionDate,
        decimal amount,
        TransactionType type,
        string reference,
        string description,
        Guid? sourceId,
        string? sourceType)
    {
        AccountId = accountId;
        TransactionDate = transactionDate;
        Amount = amount;
        Type = type;
        Reference = reference;
        Description = description;
        SourceId = sourceId;
        SourceType = sourceType;
    }

    public static CashTransaction Create(
        Guid accountId,
        DateTime transactionDate,
        decimal amount,
        TransactionType type,
        string reference,
        string description,
        Guid? sourceId = null,
        string? sourceType = null)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        return new CashTransaction(accountId, transactionDate, amount, type, reference, description, sourceId, sourceType);
    }
}

public enum TransactionType
{
    In = 1,  // قبض / إيداع
    Out = 2  // صرف / سحب
}
