using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إعدادات إقفال الفترة المحاسبية — صف واحد يحدد آخر تاريخ مسموح بالترحيل.
/// لا يمكن ترحيل أي مستند بتاريخ أقل من أو يساوي تاريخ الإقفال.
/// </summary>
public class AccountingPeriodSetting : AuditableEntity
{
    public DateTime? ClosedThroughDate { get; private set; }

    protected AccountingPeriodSetting() { }

    private AccountingPeriodSetting(DateTime? closedThroughDate)
    {
        ClosedThroughDate = closedThroughDate;
    }

    public static AccountingPeriodSetting Create(DateTime? closedThroughDate = null)
    {
        return new AccountingPeriodSetting(closedThroughDate);
    }

    public void Update(DateTime? closedThroughDate)
    {
        ClosedThroughDate = closedThroughDate;
        Touch();
    }

    /// <summary>
    /// يتحقق من أن المعاملة لا تقع ضمن الفترة المُقفلة.
    /// </summary>
    public void EnsurePostingAllowed(DateTime postingDate)
    {
        if (ClosedThroughDate.HasValue && postingDate.Date <= ClosedThroughDate.Value.Date)
        {
            throw new InvalidOperationException($"الفترة المحاسبية مُقفلة حتى {ClosedThroughDate.Value:yyyy-MM-dd} — لا يمكن ترحيل مستند بتاريخ {postingDate:yyyy-MM-dd}.");
        }
    }
}
