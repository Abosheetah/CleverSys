using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// وردية الكاشير — تُفتح برصيد بداية وتُغلق بجرد النقود في الدرج (المتوقعة مقابل الفعلية).
/// </summary>
public class CashierShift : AuditableEntity
{
    public Guid UserId { get; private set; }
    public User? Cashier { get; private set; }
    public DateTime OpenedAt { get; private set; }
    public decimal OpeningBalance { get; private set; }
    public DateTime? ClosedAt { get; private set; }

    /// <summary>النقود المتوقعة في الدرج عند الإغلاق (بداية + مبيعات كاش + سندات - مصروفات - مسحوبات).</summary>
    public decimal ExpectedCash { get; private set; }

    /// <summary>النقود الفعلية بعد عدّ الدرج.</summary>
    public decimal? CountedCash { get; private set; }

    public ShiftStatus Status { get; private set; } = ShiftStatus.Open;
    public string? Notes { get; private set; }

    public decimal? Difference => CountedCash is null ? null : CountedCash.Value - ExpectedCash;

    protected CashierShift()
    {
    }

    private CashierShift(Guid userId, DateTime openedAt, decimal openingBalance)
    {
        UserId = userId;
        OpenedAt = openedAt;
        OpeningBalance = openingBalance;
    }

    public static CashierShift Open(Guid userId, decimal openingBalance, DateTime? openedAt = null)
    {
        if (openingBalance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(openingBalance), "رصيد البداية لا يمكن أن يكون سالباً.");
        }

        return new CashierShift(userId, openedAt ?? DateTime.Now, openingBalance);
    }

    public void Close(decimal expectedCash, decimal countedCash, string? notes = null)
    {
        if (Status == ShiftStatus.Closed)
        {
            throw new InvalidOperationException("الوردية مغلقة بالفعل.");
        }

        if (countedCash < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(countedCash), "النقود المعدودة لا يمكن أن تكون سالبة.");
        }

        ExpectedCash = expectedCash;
        CountedCash = countedCash;
        Notes = notes;
        ClosedAt = DateTime.Now;
        Status = ShiftStatus.Closed;
        Touch();
    }
}