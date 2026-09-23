using CleverSys.Application.Abstractions;
using CleverSys.Infrastructure.Services.Licensing;
using CleverSys.Shared.Licensing;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// التحقق من كود التفعيل بالمفتاح العام المضمَّن في نسخة البرنامج.
/// </summary>
public sealed class RsaLicenseVerifier : ILicenseVerifier
{
    public bool TryVerify(string activationCode, out LicenseClaim claim)
    {
        return LicenseRsa.TryVerifyActivationCode(activationCode, EmbeddedLicenseKey.PublicKey, out claim);
    }
}