namespace CleverSys.Application.Abstractions;

/// <summary>
/// مصدر الوقت الحالي (UTC) في نقطة واحدة — حتى يمكن اختبار قواعد التجربة
/// (يوم ٩، يوم ١٠، رجوع الساعة) دون انتظار حقيقي ودون تغيير ساعة الجهاز.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
