using System.Security.Cryptography;

namespace CleverSys.Shared.Licensing;

/// <summary>
/// عمليات RSA لتوقيع/التحقق من حمول الترخيص. الموزع يوقّع بـ RSA-SHA256-PKCS1
/// والمفتاح الخاص يُحفظ في ملف خارج المستودع، بينما المفتاح العام يُضمَّن نصياً
/// في نسخة البرنامج. المفاتيح تُتبادَل بصيغة PEM.
/// </summary>
public static class LicenseRsa
{
    public const int KeySize = 2048;

    public static (string PrivatePem, string PublicPem) GenerateKeyPairPem()
    {
        using var rsa = RSA.Create(KeySize);
        return (rsa.ExportRSAPrivateKeyPem(), rsa.ExportSubjectPublicKeyInfoPem());
    }

    public static byte[] Sign(byte[] payloadJson, string privateKeyPem)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        return rsa.SignData(payloadJson, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    public static bool Verify(byte[] payloadJson, byte[] signature, string publicKeyPem)
    {
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
            return rsa.VerifyData(payloadJson, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>يولّد كود تفعيل كاملاً (دالة مساعدة تستخدمها الأداة والاختبارات).</summary>
    public static string SignActivationCode(
        string serial,
        string company,
        string requestCode,
        string privateKeyPem)
    {
        var claim = LicenseClaim.PerpetualLicense(serial, company, requestCode);
        var payloadJson = claim.ToPayloadJson();
        var signature = Sign(payloadJson, privateKeyPem);
        return LicenseActivationCodec.Compose(payloadJson, signature);
    }

    /// <summary>
    /// يولّد كود تفعيل تجريبي موقّعاً: مدة التجربة وكود الجهاز داخل الحمولة الموقّعة،
    /// فلا يمكن للعميل تغيير عدد الأيام ولا نقل التجربة إلى جهاز آخر.
    /// </summary>
    public static string SignTrialActivationCode(
        string serial,
        string company,
        string requestCode,
        string deviceId,
        int trialDays,
        string privateKeyPem)
    {
        var claim = LicenseClaim.TrialLicense(serial, company, requestCode, deviceId, trialDays);
        var payloadJson = claim.ToPayloadJson();
        var signature = Sign(payloadJson, privateKeyPem);
        return LicenseActivationCodec.Compose(payloadJson, signature);
    }

    /// <summary>يتحقق من كود التفعيل ويعيد الحمولة الأصلية في حالة النجاح.</summary>
    public static bool TryVerifyActivationCode(string activationCode, string publicKeyPem, out LicenseClaim claim)
    {
        claim = null!;
        if (!LicenseActivationCodec.TryDecompose(activationCode, out var payloadJson, out var signature))
        {
            return false;
        }

        if (!Verify(payloadJson, signature, publicKeyPem))
        {
            return false;
        }

        try
        {
            var parsed = LicenseClaim.Parse(payloadJson);
            if (parsed.Version != LicenseClaim.CurrentVersion)
            {
                return false;
            }

            // ترخيص تجريبي بلا كود جهاز أو بمدة خارج الحدود = حمولة غير صالحة.
            if (parsed.IsTrial
                && (string.IsNullOrWhiteSpace(parsed.DeviceId)
                    || parsed.TrialDays < 1
                    || parsed.TrialDays > LicenseClaim.MaxTrialDays))
            {
                return false;
            }

            claim = parsed;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}