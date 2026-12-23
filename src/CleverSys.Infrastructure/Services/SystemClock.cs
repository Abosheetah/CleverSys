using CleverSys.Application.Abstractions;

namespace CleverSys.Infrastructure.Services;

/// <summary>الساعة الحقيقية — تُستخدم في التشغيل، وتُستبدل في الاختبارات بساعة مضبوطة.</summary>
public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
