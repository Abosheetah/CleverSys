using CleverSys.Shared.Licensing;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// منهجية التحقق من كود التفعيل: توقيع رقمي يُفحص بالمفتاح العام المضمَّن في النسخة.
/// </summary>
public interface ILicenseVerifier
{
    bool TryVerify(string activationCode, out LicenseClaim claim);
}