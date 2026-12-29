namespace CleverSys.Domain.Rules;

/// <summary>
/// حد مصروف الكاشير من الموبايل: ٥٠٠ جنيه للسجل الواحد (قرار الخطة ٢٩/١٢).
/// صاحب المحل والمدير من غير حد. الحد ده حد منع للكاشير — مش تنبيه.
/// </summary>
public static class ExpenseLimitRules
{
    public const decimal CashierExpenseLimit = 500m;

    public static bool IsOverCashierLimit(decimal amount) => amount > CashierExpenseLimit;

    public static string CashierLimitMessage(decimal amount) =>
        $"حد مصروف الكاشير {CashierExpenseLimit:N0} جنيه للسجل الواحد — المبلغ {amount:N2} جنيه أكبر من كده. سجّله من الكمبيوتر أو راجع صاحب المحل.";
}
