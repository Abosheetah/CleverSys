using CleverSys.Shared.Licensing;

namespace CleverSys.Licensing.Tests;

/// <summary>
/// الحمولة الموقّعة للتجربة: المدة وكود الجهاز داخل التوقيع، فلا يمكن تعديلهما من جهاز العميل.
/// </summary>
public sealed class TrialClaimTests
{
    [Fact]
    public void TrialClaim_SignAndVerify_RoundTripsDeviceAndDays()
    {
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();

        var code = LicenseRsa.SignTrialActivationCode("CSL-TRY-0001", "مؤسسة الهدى", "REQ-123", "DEV-ABC", 10, privatePem);

        Assert.True(LicenseRsa.TryVerifyActivationCode(code, publicPem, out var claim));
        Assert.True(claim.IsTrial);
        Assert.False(claim.IsPerpetual);
        Assert.Equal("DEV-ABC", claim.DeviceId);
        Assert.Equal(10, claim.TrialDays);
        Assert.Equal("REQ-123", claim.RequestCode);
    }

    [Fact]
    public void TrialClaim_WithTamperedDays_FailsVerification()
    {
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();
        var code = LicenseRsa.SignTrialActivationCode("CSL-TRY-0001", "مؤسسة الهدى", "REQ-123", "DEV-ABC", 10, privatePem);

        Assert.True(LicenseActivationCodec.TryDecompose(code, out var payload, out var signature));

        // العميل يغيّر «10» إلى «365» في الحمولة ويترك التوقيع كما هو.
        var text = System.Text.Encoding.UTF8.GetString(payload);
        var forged = text.Replace("\"TrialDays\":10", "\"TrialDays\":365");
        Assert.NotEqual(text, forged);

        var forgedCode = LicenseActivationCodec.Compose(System.Text.Encoding.UTF8.GetBytes(forged), signature);

        Assert.False(LicenseRsa.TryVerifyActivationCode(forgedCode, publicPem, out _));
    }

    [Fact]
    public void TrialClaim_WithoutDeviceId_IsRejected()
    {
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();

        // حمولة موقّعة صحيحة لكن بلا كود جهاز — تُرفض لأن التجربة بلا جهاز لا معنى لها.
        var claim = new LicenseClaim(
            LicenseClaim.CurrentVersion,
            "CSL-TRY-0001",
            "مؤسسة الهدى",
            "REQ-123",
            LicenseClaim.Trial,
            DeviceId: null,
            TrialDays: 10);
        var payload = claim.ToPayloadJson();
        var code = LicenseActivationCodec.Compose(payload, LicenseRsa.Sign(payload, privatePem));

        Assert.False(LicenseRsa.TryVerifyActivationCode(code, publicPem, out _));
    }

    [Fact]
    public void TrialClaim_WithZeroDays_IsRejected()
    {
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();

        var claim = new LicenseClaim(
            LicenseClaim.CurrentVersion,
            "CSL-TRY-0001",
            "مؤسسة الهدى",
            "REQ-123",
            LicenseClaim.Trial,
            DeviceId: "DEV-ABC",
            TrialDays: 0);
        var payload = claim.ToPayloadJson();
        var code = LicenseActivationCodec.Compose(payload, LicenseRsa.Sign(payload, privatePem));

        Assert.False(LicenseRsa.TryVerifyActivationCode(code, publicPem, out _));
    }

    [Fact]
    public void PerpetualClaim_StillVerifies_WithoutTrialFields()
    {
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();
        var code = LicenseRsa.SignActivationCode("CSL-0001", "مؤسسة الهدى", "REQ-123", privatePem);

        Assert.True(LicenseRsa.TryVerifyActivationCode(code, publicPem, out var claim));
        Assert.True(claim.IsPerpetual);
        Assert.Null(claim.DeviceId);
        Assert.Equal(0, claim.TrialDays);
    }
}
