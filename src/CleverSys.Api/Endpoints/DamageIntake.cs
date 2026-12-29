namespace CleverSys.Api.Endpoints;

/// <summary>
/// قواعد مستند التالف اللي الكاشير أو أمين المخزن بيسجله من الموبايل:
/// السبب إلزامي — التالف خسارة لازم تتشرح، مش رقم بيتشال من المخزن بالسكوت.
/// </summary>
public static class DamageIntake
{
    /// <summary>أقل طول لسبب التلف — «تلف» لوحدها مش سبب، محتاجين يعرفوا إيه وإزاي.</summary>
    public const int MinimumReasonLength = 5;

    /// <summary>تنظيف السبب: مسافات زيادة بتتشال، والفاضي بيرجع فاضي.</summary>
    public static string NormalizeReason(string? reason) => (reason ?? string.Empty).Trim();

    /// <summary>هل السبب مقبول؟ (الطول بعد التنظيف).</summary>
    public static bool IsReasonAcceptable(string? reason) =>
        NormalizeReason(reason).Length >= MinimumReasonLength;
}
