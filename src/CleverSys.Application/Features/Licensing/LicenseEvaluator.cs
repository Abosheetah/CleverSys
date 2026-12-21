using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;

namespace CleverSys.Application.Features.Licensing;

/// <summary>
/// حالة الترخيص كما يراها المستخدم الآن.
/// </summary>
/// <param name="IsUsable">هل يُسمح بالكتابة الآن (قراءة وطباعة دائماً متاحتان).</param>
/// <param name="IsTrial">هل الترخيص الحالي تجريبي؟</param>
/// <param name="TrialEndsAt">لحظة انتهاء التجربة (UTC).</param>
/// <param name="DaysRemaining">الأيام المتبقية في التجربة (مقرّبة لأعلى).</param>
/// <param name="ClockTampered">هل رجعت ساعة الجهاز للخلف عن آخر تشغيل مسجَّل؟</param>
/// <param name="BlockReason">سبب منع الكتابة بالعربي، أو null لو كان مسموحاً.</param>
public sealed record LicenseState(
    bool IsUsable,
    bool IsTrial,
    DateTime? TrialEndsAt,
    int? DaysRemaining,
    bool ClockTampered,
    string? BlockReason);

/// <summary>
/// قواعد التجربة في مكان واحد، يستخدمها سؤال شاشة الترخيص وبوابة الكتابة معاً
/// حتى لا تختلف النتيجة بين الشاشة وما يُطبَّق فعلاً على الأوامر.
///
/// الحماية من تغيير ساعة الجهاز:
/// ١) يُسجَّل آخر وقت شوهد فيه البرنامج (في القاعدة وفي سجل خارجي)، والزمن الفعّال
///    هو الأكبر بين ساعة الجهاز وهذا الحاجز — فإرجاع الساعة للخلف لا يمدّد التجربة.
/// ٢) أي رجوع أكبر من <see cref="ClockRollbackTolerance"/> يُعتبر محاولة غش فتتحول
///    النسخة للقراءة والطباعة فقط، وتعود تعمل وحدها بمجرد ضبط ساعة الجهاز من جديد.
/// </summary>
public static class LicenseEvaluator
{
    /// <summary>سماحية رجوع الساعة (تصحيح توقيت، مزامنة وقت) قبل اعتبارها محاولة غش.</summary>
    public static readonly TimeSpan ClockRollbackTolerance = TimeSpan.FromHours(1);

    public const string ReasonNotActivated =
        "النسخة غير مفعّلة — البرنامج يعمل الآن للقراءة والطباعة فقط، ولا يمكن إضافة أو تعديل أو بيع. " +
        "أدخل كود التفعيل من شاشة الترخيص للمتابعة.";

    public const string ReasonOtherDevice =
        "كود التفعيل هذا مُصدَر لجهاز آخر — الترخيص التجريبي مربوط بجهاز العميل الذي طُبع له الكود. " +
        "اطلب كوداً جديداً لجهازك من الموزع.";

    public const string ReasonClockRollback =
        "ساعة الجهاز رجعت للخلف عن آخر تشغيل مسجَّل، فاعتُبر ذلك محاولة لتغيير وقت التجربة — " +
        "البرنامج يعمل الآن للقراءة والطباعة فقط. اضبط تاريخ وساعة الجهاز بشكل صحيح، " +
        "أو أدخل كود التفعيل من شاشة الترخيص للمتابعة.";

    /// <summary>تقييم حالة الترخيص في لحظة <paramref name="utcNow"/>.</summary>
    public static LicenseState Evaluate(
        License? license,
        TrialLedger? ledger,
        DateTime utcNow,
        string? deviceId)
    {
        var now = Normalize(utcNow);
        var isTrial = license?.IsTrial ?? false;

        if (license is null || !license.IsActive)
        {
            return new LicenseState(false, isTrial, null, null, false, ReasonNotActivated);
        }

        // ترخيص تجريبي نُسخ إلى جهاز آخر: كود الجهاز المسجَّل لا يطابق هذا الجهاز.
        if (isTrial
            && !string.IsNullOrWhiteSpace(license.DeviceId)
            && !string.Equals(license.DeviceId, deviceId, StringComparison.Ordinal))
        {
            return new LicenseState(false, true, license.TrialEndsAt, 0, false, ReasonOtherDevice);
        }

        var watermark = Later(license.LastSeenUtc, ledger?.LastSeenUtc);
        var effectiveNow = watermark.HasValue && watermark.Value > now ? watermark.Value : now;
        var tampered = isTrial
                       && watermark.HasValue
                       && now < watermark.Value - ClockRollbackTolerance;

        // الترخيص الدائم لا يتأثر بساعة الجهاز: لا تاريخ انتهاء أصلاً.
        if (!isTrial)
        {
            return new LicenseState(true, false, null, null, false, null);
        }

        var trialStart = license.TrialStartedAt ?? license.ActivatedAt ?? now;
        if (ledger is not null
            && string.Equals(ledger.TrialSerial, license.LicenseSerial, StringComparison.Ordinal)
            && ledger.FirstSeenUtc < trialStart)
        {
            // بداية التجربة المسجَّلة خارج القاعدة أقدم — لا تُعاد للخلف أبداً.
            trialStart = Normalize(ledger.FirstSeenUtc);
        }

        var endsAt = trialStart.AddDays(license.TrialDays);

        if (tampered)
        {
            return new LicenseState(false, true, endsAt, Remaining(endsAt, effectiveNow), true, ReasonClockRollback);
        }

        if (effectiveNow >= endsAt)
        {
            return new LicenseState(
                false,
                true,
                endsAt,
                0,
                false,
                $"انتهت فترة التجربة ({license.TrialDays} يوم) في {endsAt.ToLocalTime():yyyy-MM-dd} — " +
                "البرنامج يعمل الآن للقراءة والطباعة فقط، ولا يمكن إضافة أو تعديل أو بيع. " +
                "أدخل كود التفعيل من شاشة الترخيص للمتابعة.");
        }

        return new LicenseState(true, true, endsAt, Remaining(endsAt, effectiveNow), false, null);
    }

    private static int Remaining(DateTime endsAt, DateTime effectiveNow)
    {
        var days = (endsAt - effectiveNow).TotalDays;
        return days <= 0 ? 0 : (int)Math.Ceiling(days);
    }

    private static DateTime? Later(DateTime? a, DateTime? b)
    {
        if (a is null)
        {
            return b is null ? null : Normalize(b.Value);
        }

        if (b is null)
        {
            return Normalize(a.Value);
        }

        return Normalize(a.Value) >= Normalize(b.Value) ? Normalize(a.Value) : Normalize(b.Value);
    }

    private static DateTime Normalize(DateTime value) => value.Kind == DateTimeKind.Utc
        ? value
        : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
