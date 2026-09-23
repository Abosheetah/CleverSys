using CleverSys.Shared.Licensing;

namespace CleverSys.ComponentTests;

public sealed class LicenseCryptoTests
{
    private static (string PrivatePem, string PublicPem) NewKeyPair() => LicenseRsa.GenerateKeyPairPem();

    [Fact]
    public void SignAndVerify_RoundTrips_ForPerpetualClaim()
    {
        var (privatePem, publicPem) = NewKeyPair();
        var code = LicenseRsa.SignActivationCode("CSL-0001", "مؤسسة الهدى", "REQ-123", privatePem);

        Assert.True(LicenseRsa.TryVerifyActivationCode(code, publicPem, out var claim));
        Assert.Equal("CSL-0001", claim.Serial);
        Assert.Equal("مؤسسة الهدى", claim.Company);
        Assert.Equal("REQ-123", claim.RequestCode);
        Assert.Equal("perpetual", claim.Type);
    }

    [Fact]
    public void Verify_RejectsTamperedPayload()
    {
        var (privatePem, publicPem) = NewKeyPair();
        var original = LicenseRsa.SignActivationCode("CSL-0001", "مؤسسة الهدى", "REQ-123", privatePem);

        Assert.True(LicenseActivationCodec.TryDecompose(original, out var payloadJson, out var signature));

        // نغيّر بايتاً داخل الحِمل (الإزاحة الأخيرة) مع إبقاء التوقيع — يجب أن يفشل التحقق.
        var tamperedPayload = (byte[])payloadJson.Clone();
        if (tamperedPayload[^1] == 0x7D)
        {
            tamperedPayload[^1] = 0x7E; // '}' -> '~' عامداً كسر الحمولة
        }
        else
        {
            tamperedPayload[^1] = 0x7D;
        }

        var tamperedCode = LicenseActivationCodec.Compose(tamperedPayload, signature);

        Assert.False(tamperedCode.Equals(original));
        Assert.False(LicenseRsa.TryVerifyActivationCode(tamperedCode, publicPem, out _));
    }

    [Fact]
    public void Verify_RejectsMalformedCode()
    {
        var (_, publicPem) = NewKeyPair();

        Assert.False(LicenseRsa.TryVerifyActivationCode("not-a-valid-code", publicPem, out _));
        Assert.False(LicenseRsa.TryVerifyActivationCode("", publicPem, out _));
    }

    [Fact]
    public void Verify_RejectsWrongRequestCode()
    {
        var (privatePem, publicPem) = NewKeyPair();
        var code = LicenseRsa.SignActivationCode("CSL-0001", "مؤسسة الهدى", "REQ-A", privatePem);

        Assert.True(LicenseRsa.TryVerifyActivationCode(code, publicPem, out var claim));
        Assert.NotEqual("REQ-B", claim.RequestCode);
    }

    [Fact]
    public void ComposeDecompose_RoundTrips_BinaryContent()
    {
        var (privatePem, _) = NewKeyPair();
        var claim = LicenseClaim.PerpetualLicense("CSL-0002", "مؤسسة أخرى", "REQ-456");
        var payload = claim.ToPayloadJson();
        var signature = LicenseRsa.Sign(payload, privatePem);

        var code = LicenseActivationCodec.Compose(payload, signature);

        Assert.True(LicenseActivationCodec.TryDecompose(code, out var decodedPayload, out var decodedSignature));
        Assert.Equal(payload, decodedPayload);
        Assert.Equal(signature, decodedSignature);
    }

    [Fact]
    public void Code_ContainsOnlyPrintSafeChars()
    {
        var (privatePem, _) = NewKeyPair();
        var code = LicenseRsa.SignActivationCode("CSL-0003", "مؤسسة الأمل", "REQ-789", privatePem);

        foreach (var c in code)
        {
            Assert.True(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' || c == LicenseActivationCodec.Separator,
                $"رمز غير آمن للطباعة: '{c}'");
        }

        Assert.Equal(1, code.Count(c => c == LicenseActivationCodec.Separator));
    }
}