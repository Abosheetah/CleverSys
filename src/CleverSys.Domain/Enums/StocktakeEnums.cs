namespace CleverSys.Domain.Enums;

/// <summary>
/// حالة جلسة الجرد: العد شغال → مستني اعتماد المالك → معتمد (أو ملغي).
/// الجرد مايلمسش المخزون غير بعد اعتماد المالك.
/// </summary>
public enum StocktakeStatus
{
    Counting = 0,
    PendingApproval = 1,
    Approved = 2,
    Cancelled = 3,
}
