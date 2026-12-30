using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// توكن جهاز للتطبيق (Firebase Cloud Messaging): لكل جهاز يسجّل دخول،
/// والتوكن بيتحدّث لما يتجدد. الإشعار اللي مش بيوصل مش إشعار.
/// </summary>
public class DeviceToken : AuditableEntity
{
    /// <summary>أقصى طول لتوكن Firebase — التوكنات الفعلية حوالي ٢٠٠ حرف، و٥١٢ سقف آمن.</summary>
    public const int MaxTokenLength = 512;

    public Guid UserId { get; private set; }
    public User? User { get; private set; }
    public string Token { get; private set; } = string.Empty;
    public string Platform { get; private set; } = "android";
    public DateTime LastSeenAt { get; private set; }
    public bool IsActive { get; private set; } = true;

    protected DeviceToken()
    {
    }

    private DeviceToken(Guid userId, string token, string platform)
    {
        UserId = userId;
        Token = token;
        Platform = platform;
        LastSeenAt = DateTime.UtcNow;
        IsActive = true;
    }

    public static DeviceToken Create(Guid userId, string token, string? platform)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("المستخدم مطلوب.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var normalized = token.Trim();
        if (normalized.Length < 20 || normalized.Length > MaxTokenLength)
        {
            throw new ArgumentOutOfRangeException(nameof(token), "توكن الجهاز غير صالح.");
        }

        return new DeviceToken(userId, normalized, NormalizePlatform(platform));
    }

    /// <summary>الجهاز ظهر تاني بنفس التوكن — بنحدّث آخر ظهور ونرجّعه نشط.</summary>
    public void TouchDevice(string? platform)
    {
        Platform = NormalizePlatform(platform);
        LastSeenAt = DateTime.UtcNow;
        IsActive = true;
        Touch();
    }

    /// <summary>الجهاز اتشال أو خرج من الحساب — التوكن مبقى بيتبعت له.</summary>
    public void Deactivate()
    {
        IsActive = false;
        Touch();
    }

    public static string NormalizePlatform(string? platform)
    {
        var value = (platform ?? string.Empty).Trim().ToLowerInvariant();
        return value switch
        {
            "android" or "ios" or "windows" or "web" => value,
            _ => "android",
        };
    }
}
