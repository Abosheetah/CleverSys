using System.Text;
using System.Text.Json;

namespace CleverSys.Application.Features.Notifications;

/// <summary>
/// حساب خدمة Firebase اللي بنوقّع بيه طلب التوكن (FCM HTTP v1).
/// </summary>
public sealed record FcmServiceAccount(
    string ProjectId,
    string ClientEmail,
    string PrivateKeyPem,
    string TokenUri);

/// <summary>
/// بناء طلبات FCM HTTP v1 من غير أي اتصال شبكة: قراءة ملف حساب الخدمة،
/// والـJWT claims، وشكل رسالة الإشعار. كل ده بيتختبر لوحده.
/// </summary>
public static class FcmPayloadBuilder
{
    public const string MessagingScope = "https://www.googleapis.com/auth/firebase.messaging";
    public const string DefaultTokenUri = "https://oauth2.googleapis.com/token";

    /// <summary>قراءة ملف حساب الخدمة (JSON). بيرجع null لو النص مش JSON كامل أو ناقص حقول.</summary>
    public static FcmServiceAccount? TryParseServiceAccount(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            var projectId = ReadString(root, "project_id");
            var clientEmail = ReadString(root, "client_email");
            var privateKey = ReadString(root, "private_key");
            var tokenUri = ReadString(root, "token_uri") ?? DefaultTokenUri;

            if (projectId is null || clientEmail is null || privateKey is null)
            {
                return null;
            }

            // المفتاح لازم يبقى PEM بأسطر حقيقية، وإلا التوقيع بيفشل.
            return new FcmServiceAccount(projectId, clientEmail, privateKey.Replace("\\n", "\n"), tokenUri);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>الـclaims اللي بتتحول لـJWT موقّع ويتبدل بتوكن وصول.</summary>
    public static IReadOnlyDictionary<string, object> JwtClaims(
        FcmServiceAccount account,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        return new Dictionary<string, object>
        {
            ["iss"] = account.ClientEmail,
            ["scope"] = MessagingScope,
            ["aud"] = account.TokenUri,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.Add(lifetime).ToUnixTimeSeconds(),
        };
    }

    /// <summary>عنوان إرسال رسالة واحدة لجهاز واحد في FCM v1.</summary>
    public static string SendEndpoint(FcmServiceAccount account) =>
        $"https://fcm.googleapis.com/v1/projects/{account.ProjectId}/messages:send";

    /// <summary>جسم الرسالة: التوكن + الإشعار (عنوان ونص).</summary>
    public static object Message(string deviceToken, string title, string body) => new
    {
        message = new
        {
            token = deviceToken,
            notification = new { title, body },
        },
    };

    /// <summary>ترميز Base64 بصيغة URL (بدون padding) زي ما JWT بيطلب.</summary>
    public static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>ترميز JSON نصي بصيغة Base64Url — جزء من الـJWT.</summary>
    public static string Base64UrlJson(string json) =>
        Base64Url(Encoding.UTF8.GetBytes(json));

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
