using System.Text.Json;

namespace CleverSys.Shared.Licensing;

/// <summary>
/// محتوى الترخيص الموقَّع من الموزع (Vendor) — يُنقل داخل كود التفعيل:
/// رقم الترخيص، اسم المؤسسة، كود الطلب الخاص بقاعدة البيانات هذه، ونوع الترخيص.
/// التوقيع يكون فوق البايتات الفعلية لـ ToPayloadJson بحيث يتحقق التطبيق
/// من نفس البايتات الواردة في الكود دون إعادة تحويل.
/// </summary>
public sealed record LicenseClaim(
    int Version,
    string Serial,
    string Company,
    string RequestCode,
    string Type)
{
    public const int CurrentVersion = 1;

    /// <summary>ترخيص دائم (Perpetual) — بلا تاريخ انتهاء.</summary>
    public const string Perpetual = "perpetual";

    public static LicenseClaim PerpetualLicense(string serial, string company, string requestCode)
        => new(CurrentVersion, serial, company, requestCode, Perpetual);

    public byte[] ToPayloadJson() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static LicenseClaim Parse(byte[] payloadJson)
        => JsonSerializer.Deserialize<LicenseClaim>(payloadJson)
           ?? throw new FormatException("حِمل الترخيص فارغ.");
}