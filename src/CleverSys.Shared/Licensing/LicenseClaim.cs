using System.Text.Json;

namespace CleverSys.Shared.Licensing;

/// <summary>
/// محتوى الترخيص الموقَّع من الموزع (Vendor) — يُنقل داخل كود التفعيل:
/// رقم الترخيص، اسم المؤسسة، كود الطلب الخاص بقاعدة البيانات هذه، ونوع الترخيص.
/// التوقيع يكون فوق البايتات الفعلية لـ ToPayloadJson بحيث يتحقق التطبيق
/// من نفس البايتات الواردة في الكود دون إعادة تحويل.
///
/// الحقلان الإضافيان <see cref="DeviceId"/> و<see cref="TrialDays"/> يخصّان
/// الترخيص التجريبي فقط: التجربة مربوطة بجهاز واحد، وعدد أيامها يحدّده الموزع
/// داخل الحمولة الموقّعة فلا يمكن تعديله من جهاز العميل.
/// </summary>
public sealed record LicenseClaim(
    int Version,
    string Serial,
    string Company,
    string RequestCode,
    string Type,
    string? DeviceId = null,
    int TrialDays = 0)
{
    public const int CurrentVersion = 1;

    /// <summary>ترخيص دائم (Perpetual) — بلا تاريخ انتهاء.</summary>
    public const string Perpetual = "perpetual";

    /// <summary>ترخيص تجريبي محدود المدة ومربوط بجهاز واحد.</summary>
    public const string Trial = "trial";

    /// <summary>أقصى مدة تجربة يقبلها البرنامج — حماية من كود تجريبي مفتوح المدة بالخطأ.</summary>
    public const int MaxTrialDays = 365;

    public static LicenseClaim PerpetualLicense(string serial, string company, string requestCode)
        => new(CurrentVersion, serial, company, requestCode, Perpetual);

    /// <summary>يبني حمولة ترخيص تجريبي مربوطة بجهاز العميل.</summary>
    public static LicenseClaim TrialLicense(
        string serial,
        string company,
        string requestCode,
        string deviceId,
        int trialDays)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            throw new ArgumentException("كود الجهاز مطلوب لترخيص تجريبي.", nameof(deviceId));
        }

        if (trialDays < 1 || trialDays > MaxTrialDays)
        {
            throw new ArgumentOutOfRangeException(
                nameof(trialDays),
                trialDays,
                $"مدة التجربة لازم تكون بين يوم و{MaxTrialDays} يوم.");
        }

        return new LicenseClaim(CurrentVersion, serial, company, requestCode, Trial, deviceId.Trim(), trialDays);
    }

    public bool IsTrial => string.Equals(Type, Trial, StringComparison.OrdinalIgnoreCase);

    public bool IsPerpetual => string.Equals(Type, Perpetual, StringComparison.OrdinalIgnoreCase);

    public byte[] ToPayloadJson() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static LicenseClaim Parse(byte[] payloadJson)
        => JsonSerializer.Deserialize<LicenseClaim>(payloadJson)
           ?? throw new FormatException("حِمل الترخيص فارغ.");
}
