using System.Security.Cryptography;
using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// ترخيص المؤسسة — صف واحد في قاعدة بيانات العميل يحمل حالة التفعيل.
/// عند عدم التفعيل يُولَّد كود طلب (RequestCode) يُرسله العميل للموزع،
/// ويقوم الموزع بتوقيعه رقميةً وإرجاع كود تفعيل دائم (Perpetual) لا ينتهي.
/// </summary>
public class License : AuditableEntity
{
    public const int RequestCodeMaxLength = 32;
    public const int CompanyNameMaxLength = 200;
    public const int LicenseSerialMaxLength = 40;
    public const int ActivationCodeMaxLength = 2000;
    public const string LicenseTypePerpetual = "perpetual";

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

    /// <summary>نوع الترخيص (دائم حاليًا — بلا انتهاء).</summary>
    public string LicenseType { get; private set; } = LicenseTypePerpetual;

    /// <summary>اسم المؤسسة المرخِّصة (كما دوّنه الموزع).</summary>
    public string? CompanyName { get; private set; }

    /// <summary>رقم الترخيص المرجعي من الموزع.</summary>
    public string? LicenseSerial { get; private set; }

    /// <summary>كود التفعيل الموقَّع كاملاً (للتدقيق/إعادة الفحص).</summary>
    public string? ActivationCode { get; private set; }

    public DateTime? ActivatedAt { get; private set; }

    public bool IsActive => ActivatedAt.HasValue && !IsDeleted;

    public static License Create()
    {
        return new License(GenerateRequestCode());
    }

    public void Activate(string companyName, string licenseSerial, string activationCode)
    {
        CompanyName = companyName;
        LicenseSerial = licenseSerial;
        ActivationCode = activationCode;
        ActivatedAt = DateTime.UtcNow;
    }

    private static string GenerateRequestCode()
    {
        // كود مكوّن من 24 خانة عشوائية سداسية عشرية — تفرد عشوائي كافٍ لقاعدة واحدة.
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
    }
}