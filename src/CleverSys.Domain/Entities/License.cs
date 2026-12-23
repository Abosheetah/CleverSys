using System.Security.Cryptography;
using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// ترخيص المؤسسة — صف واحد في قاعدة بيانات العميل يحمل حالة التفعيل.
/// عند عدم التفعيل يُولَّد كود طلب (RequestCode) يُرسله العميل للموزع،
/// ويقوم الموزع بتوقيعه رقميةً وإرجاع كود تفعيل:
/// دائم (Perpetual) لا ينتهي، أو تجريبي (Trial) بعدد أيام محدود ومربوط بجهاز العميل.
/// </summary>
public class License : AuditableEntity
{
    public const int RequestCodeMaxLength = 32;
    public const int CompanyNameMaxLength = 200;
    public const int LicenseSerialMaxLength = 40;
    public const int ActivationCodeMaxLength = 2000;
    public const int DeviceIdMaxLength = 64;
    public const string LicenseTypePerpetual = "perpetual";
    public const string LicenseTypeTrial = "trial";

    /// <summary>مدة التجربة الافتراضية التي يوقّعها الموزع عند عدم تحديد غيرها.</summary>
    public const int DefaultTrialDays = 10;

    /// <summary>أقصى مدة تجربة يقبلها البرنامج — نفس حد الحمولة الموقّعة.</summary>
    public const int MaxTrialDays = 365;

    private License()
    {
    }

    private License(string requestCode)
    {
        RequestCode = requestCode;
        LicenseType = LicenseTypePerpetual;
    }

    /// <summary>كود الطلب الفريد لهذه القاعدة — يُعطى للموزع ليوقّعه إلكترونياً ثم يُفعَّل.</summary>
    public string RequestCode { get; private set; } = string.Empty;

    /// <summary>نوع الترخيص: دائم (perpetual) أو تجريبي (trial).</summary>
    public string LicenseType { get; private set; } = LicenseTypePerpetual;

    /// <summary>اسم المؤسسة المرخِّصة (كما دوّنه الموزع).</summary>
    public string? CompanyName { get; private set; }

    /// <summary>رقم الترخيص المرجعي من الموزع.</summary>
    public string? LicenseSerial { get; private set; }

    /// <summary>كود التفعيل الموقَّع كاملاً (للتدقيق/إعادة الفحص).</summary>
    public string? ActivationCode { get; private set; }

    public DateTime? ActivatedAt { get; private set; }

    /// <summary>كود الجهاز الذي رُبط به الترخيص التجريبي (فارغ في الترخيص الدائم).</summary>
    public string? DeviceId { get; private set; }

    /// <summary>عدد أيام التجربة كما وردت في الحمولة الموقّعة.</summary>
    public int TrialDays { get; private set; }

    /// <summary>لحظة بدء التجربة (UTC) — لا تُعاد للخلف أبداً بعد تسجيلها.</summary>
    public DateTime? TrialStartedAt { get; private set; }

    /// <summary>آخر وقت شوهد فيه البرنامج يعمل (UTC) — حاجز ضد إرجاع ساعة الجهاز للخلف.</summary>
    public DateTime? LastSeenUtc { get; private set; }

    /// <summary>عدد مرات اكتشاف رجوع ساعة الجهاز للخلف (سجل تدقيق).</summary>
    public int ClockRollbackCount { get; private set; }

    /// <summary>هل الترخيص الحالي ترخيص تجريبي مؤقت؟</summary>
    public bool IsTrial => string.Equals(LicenseType, LicenseTypeTrial, StringComparison.Ordinal);

    /// <summary>هل الترخيص الحالي دائم؟</summary>
    public bool IsPerpetual => !IsTrial;

    /// <summary>لحظة انتهاء التجربة (UTC)، أو null للترخيص الدائم.</summary>
    public DateTime? TrialEndsAt =>
        IsTrial && TrialStartedAt.HasValue ? TrialStartedAt.Value.AddDays(TrialDays) : null;

    /// <summary>هل سُجّل لهذه القاعدة كود تفعيل صالح؟</summary>
    public bool IsActive => ActivatedAt.HasValue && !IsDeleted;

    public static License Create()
    {
        return new License(GenerateRequestCode());
    }

    /// <summary>تفعيل ترخيص دائم (Perpetual) — يُلغي أي تجربة سابقة ويتركها في السجل للتدقيق.</summary>
    public void Activate(
        string companyName,
        string licenseSerial,
        string activationCode,
        DateTime? activatedAtUtc = null)
    {
        var now = DateTime.SpecifyKind(activatedAtUtc ?? DateTime.UtcNow, DateTimeKind.Utc);
        CompanyName = companyName;
        LicenseSerial = licenseSerial;
        ActivationCode = activationCode;
        LicenseType = LicenseTypePerpetual;
        ActivatedAt = now;
        LastSeenUtc = now;
        Touch();
    }

    /// <summary>
    /// تفعيل ترخيص تجريبي مربوط بالجهاز. <paramref name="startedAtUtc"/> هو بداية التجربة
    /// التي يحسبها التطبيق (أقدم تاريخ مسجَّل لهذه التجربة على هذا الجهاز)، وليس تاريخ التفعيل.
    /// </summary>
    public void ActivateTrial(
        string companyName,
        string licenseSerial,
        string activationCode,
        string deviceId,
        int trialDays,
        DateTime startedAtUtc,
        DateTime? activatedAtUtc = null)
    {
        if (trialDays < 1 || trialDays > MaxTrialDays)
        {
            throw new ArgumentOutOfRangeException(
                nameof(trialDays),
                trialDays,
                $"مدة التجربة لازم تكون بين يوم و{MaxTrialDays} يوم.");
        }

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            throw new ArgumentException("كود الجهاز مطلوب لترخيص تجريبي.", nameof(deviceId));
        }

        var start = DateTime.SpecifyKind(startedAtUtc, DateTimeKind.Utc);

        CompanyName = companyName;
        LicenseSerial = licenseSerial;
        ActivationCode = activationCode;
        LicenseType = LicenseTypeTrial;
        DeviceId = deviceId.Trim();
        TrialDays = trialDays;
        TrialStartedAt = start;
        ActivatedAt = DateTime.SpecifyKind(activatedAtUtc ?? DateTime.UtcNow, DateTimeKind.Utc);
        LastSeenUtc = start;
        Touch();
    }

    /// <summary>يسجّل أن البرنامج شوهد يعمل في هذا الوقت — لا يتراجع للخلف أبداً.</summary>
    public void NoteSeen(DateTime utcNow)
    {
        if (LastSeenUtc.HasValue && utcNow <= LastSeenUtc.Value)
        {
            return;
        }

        LastSeenUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Touch();
    }

    /// <summary>يسجّل محاولة إرجاع ساعة الجهاز للخلف (سجل تدقيق فقط، لا يغيّر حالة الترخيص).</summary>
    public void NoteClockRollback(int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        ClockRollbackCount += count;
        Touch();
    }

    private static string GenerateRequestCode()
    {
        // كود مكوّن من 24 خانة عشوائية سداسية عشرية — تفرد عشوائي كافٍ لقاعدة واحدة.
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
    }
}
