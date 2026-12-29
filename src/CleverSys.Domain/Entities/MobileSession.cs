using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// جلسة جهاز موبايل: كل دخول ناجح بيفتح صف هنا، والتوكن بيحمل رقمه (Sid).
/// السيرفر بيراجع الجلسة مع كل طلب — إلغاء الجلسة من صاحب المحل بيقطع الجهاز فورًا
/// من غير ما نستنى انتهاء صلاحية التوكن.
/// </summary>
public class MobileSession : AuditableEntity
{
    public const int DeviceIdMaxLength = 64;
    public const int DeviceNameMaxLength = 120;
    public const int PlatformMaxLength = 40;

    public Guid UserId { get; private set; }

    /// <summary>معرّف ثابت للجهاز (بيتحفظ على الموبايل) — بيمنع تكرار نفس الجهاز في القايمة.</summary>
    public string DeviceId { get; private set; } = string.Empty;

    /// <summary>وصف مقروء: الموديل ونظام التشغيل.</summary>
    public string DeviceName { get; private set; } = string.Empty;

    public string Platform { get; private set; } = string.Empty;

    public DateTime LastSeenAtUtc { get; private set; } = DateTime.UtcNow;

    public DateTime? RevokedAtUtc { get; private set; }

    public string? RevokedBy { get; private set; }

    public bool IsRevoked => RevokedAtUtc.HasValue;

    protected MobileSession()
    {
    }

    private MobileSession(Guid userId, string deviceId, string deviceName, string platform)
    {
        UserId = userId;
        DeviceId = deviceId;
        DeviceName = deviceName;
        Platform = platform;
    }

    public static MobileSession Create(Guid userId, string? deviceId, string? deviceName, string? platform)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("الجلسة لازم تكون لمستخدم.", nameof(userId));
        }

        var id = Truncate(deviceId, DeviceIdMaxLength);
        var name = Truncate(deviceName, DeviceNameMaxLength);

        return new MobileSession(
            userId,
            id.Length == 0 ? "unknown" : id,
            name.Length == 0 ? "جهاز غير معروف" : name,
            Truncate(platform, PlatformMaxLength));
    }

    /// <summary>آخر ظهور للجهاز — بيتحدّث مع الطلبات على فترات عشان ما نكتبش في كل طلب.</summary>
    public void MarkSeen(DateTime utcNow)
    {
        LastSeenAtUtc = utcNow;
    }

    public void Revoke(string? by = null, DateTime? utcNow = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = utcNow ?? DateTime.UtcNow;
        RevokedBy = by;
        base.Touch(by);
    }

    private static string Truncate(string? value, int maxLength)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
