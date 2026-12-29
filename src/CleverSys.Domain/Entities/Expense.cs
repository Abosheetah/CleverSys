using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// مصروف فعلي — تسجيل المبلغ المصروف مع نوع المصروف والتاريخ ومصدر الدفع.
/// </summary>
public class Expense : AuditableEntity
{
    public Guid ExpenseTypeId { get; private set; }
    public ExpenseType? ExpenseType { get; private set; }
    public DateTime ExpenseDate { get; private set; }
    public decimal Amount { get; private set; }
    public string? Description { get; private set; }
    public string? ReceiptNumber { get; private set; }
    public Guid? CashierShiftId { get; private set; }
    public CashierShift? CashierShift { get; private set; }
    public Guid? CreatedByUserId { get; private set; }

    /// <summary>مسار صورة إيصال المصروف على جهاز الخدمة (لو اترفعت).</summary>
    public string? ReceiptImagePath { get; private set; }

    /// <summary>نوع صورة الإيصال (image/jpeg أو image/png).</summary>
    public string? ReceiptImageContentType { get; private set; }

    protected Expense()
    {
    }

    private Expense(
        Guid expenseTypeId,
        DateTime expenseDate,
        decimal amount,
        string? description,
        string? receiptNumber,
        Guid? cashierShiftId,
        Guid? createdByUserId)
    {
        ExpenseTypeId = expenseTypeId;
        ExpenseDate = expenseDate;
        Amount = amount;
        Description = description;
        ReceiptNumber = receiptNumber;
        CashierShiftId = cashierShiftId;
        CreatedByUserId = createdByUserId;
    }

    public static Expense Create(
        Guid expenseTypeId,
        DateTime expenseDate,
        decimal amount,
        string? description = null,
        string? receiptNumber = null,
        Guid? cashierShiftId = null,
        Guid? createdByUserId = null)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة المصروف يجب أن تكون أكبر من صفر.");
        }

        return new Expense(expenseTypeId, expenseDate, amount, description, receiptNumber, cashierShiftId, createdByUserId);
    }

    /// <summary>ربط صورة إيصال بالمصروف بعد رفعها.</summary>
    public void AttachReceipt(string path, string contentType)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("مسار صورة الإيصال مطلوب.", nameof(path));
        }

        ReceiptImagePath = path;
        ReceiptImageContentType = string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType;
        Touch();
    }

    public void UpdateAmount(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة المصروف يجب أن تكون أكبر من صفر.");
        }

        Amount = amount;
        Touch();
    }
}