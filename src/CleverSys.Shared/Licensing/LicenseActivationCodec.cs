using System.Text;

namespace CleverSys.Shared.Licensing;

/// <summary>
/// تنسيق كود التفعيل: نسخة مخففة قابلة للطباعة/النسخ عبر أي قناة (واتساب/هاتف).
/// بنية الكود: [Base64Url(حِمل JSON)] . [Base64Url(التوقيع)] بفاصل نقطة.
/// الحِمل هو البايتات نفسها التي وُقِّع عليها، لذا يتحقق المتلقي من البايتات الواردة حرفياً.
/// </summary>
public static class LicenseActivationCodec
{
    public const char Separator = '.';

    public static string Compose(byte[] payloadJson, byte[] signature)
    {
        if (payloadJson.Length == 0 || signature.Length == 0)
        {
            throw new ArgumentException("حِمل التفعيل أو التوقيع فارغ.");
        }

        return Base64UrlEncode(payloadJson) + Separator + Base64UrlEncode(signature);
    }

    public static bool TryDecompose(string code, out byte[] payloadJson, out byte[] signature)
    {
        payloadJson = [];
        signature = [];

        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var idx = code.IndexOf(Separator);
        if (idx <= 0 || idx == code.Length - 1)
        {
            return false;
        }

        return TryBase64UrlDecode(code[..idx], out payloadJson)
               && TryBase64UrlDecode(code[(idx + 1)..], out signature);
    }

    private static string Base64UrlEncode(byte[] data)
    {
        var b64 = Convert.ToBase64String(data).TrimEnd('=');
        return b64.Replace('+', '-').Replace('/', '_');
    }

    private static bool TryBase64UrlDecode(string input, out byte[] data)
    {
        data = [];
        if (input.Length == 0 || input.IndexOf('=') >= 0)
        {
            return false;
        }

        var b64 = input.Replace('-', '+').Replace('_', '/');
        switch (b64.Length % 4)
        {
            case 2:
                b64 += "==";
                break;
            case 3:
                b64 += "=";
                break;
            case 1:
                return false;
        }

        try
        {
            data = Convert.FromBase64String(b64);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string ToBase64Url(string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}