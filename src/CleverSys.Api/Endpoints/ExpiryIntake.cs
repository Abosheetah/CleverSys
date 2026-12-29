namespace CleverSys.Api.Endpoints;

/// <summary>
/// حساب حالة الصلاحية اللي الشاشة بتعرضها: منتهي / قرب ينتهي / سليم،
/// وعدد الأيام الباقية. القاعدة واحدة على السيرفر والموبايل.
/// </summary>
public static class ExpiryIntake
{
    /// <summary>أقل مدة افتراضية للنظر للأمام (يوم) لما الشاشة تفتح.</summary>
    public const int DefaultWindowDays = 30;

    /// <summary>أقصى نافذة يسمح بها السيرفر — سنة كفاية لأي متابعة صلاحية.</summary>
    public const int MaxWindowDays = 365;

    /// <summary>نافذة الأيام بعد التنظيف (بين ١ و MaxWindowDays).</summary>
    public static int NormalizeWindow(int? days) =>
        days is null or < 1 ? DefaultWindowDays : Math.Min(days.Value, MaxWindowDays);

    /// <summary>عدد الأيام الباقية: سالب معناه فات، صفر معناه بينتهي النهاردة.</summary>
    public static int DaysLeft(DateOnly? expiryDate, DateOnly today) =>
        expiryDate is null ? int.MaxValue : expiryDate.Value.DayNumber - today.DayNumber;

    /// <summary>حالة الصلاحية: expired / soon / ok / none.</summary>
    public static string Status(DateOnly? expiryDate, DateOnly today, int windowDays)
    {
        if (expiryDate is null)
        {
            return "none";
        }

        var left = DaysLeft(expiryDate, today);
        if (left < 0)
        {
            return "expired";
        }

        return left <= windowDays ? "soon" : "ok";
    }

    /// <summary>
    /// التحقق من التواريخ اللي جاية من الموبايل: الانتهاء مايسبقش الإنتاج،
    /// ومفيش تاريخ انتهاء في الماضي البعيد (خطأ إدخال واضح).
    /// </summary>
    public static string? Validate(DateOnly? productionDate, DateOnly? expiryDate, DateOnly today)
    {
        if (productionDate.HasValue && expiryDate.HasValue && expiryDate.Value < productionDate.Value)
        {
            return "تاريخ الانتهاء لا يمكن أن يسبق تاريخ الإنتاج.";
        }

        if (expiryDate.HasValue && expiryDate.Value < today.AddYears(-5))
        {
            return "تاريخ الانتهاء أقدم من خمس سنين — راجع التاريخ.";
        }

        return null;
    }
}
