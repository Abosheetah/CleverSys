using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleverSys.Domain.Enums;

namespace CleverSys.Api.Security;

/// <summary>هوية مستخدم مصادَق عليها من التوكن — بترجع من كل طلب.</summary>
public sealed record ApiPrincipal(Guid UserId, string Username, UserRole Role, long PermissionFlags, DateTime ExpiresAtUtc, Guid SessionId);

/// <summary>محتوى التوكن قبل التوقيع.</summary>
public sealed record ApiTokenPayload(Guid Uid, string Un, UserRole Role, long Perm, long Exp, Guid Sid);

/// <summary>
/// توكن موقّع بـ HMAC-SHA256 — مفيش JWT ولا باكدج خارجية.
/// المفتاح بيتولد أول مرة وبيتخزن في ملف جانب التطبيق، فالتوكن بيفضل صالح بعد إعادة التشغيل.
/// </summary>
public sealed class ApiTokenService
{
    private readonly byte[] _key;
    private readonly TimeSpan _lifetime;

    public ApiTokenService(IConfiguration configuration, IHostEnvironment environment)
    {
        var hours = configuration.GetValue<int?>("CleverSysApi:TokenHours") ?? 12;
        _lifetime = TimeSpan.FromHours(hours <= 0 ? 12 : hours);

        var keyFile = configuration["CleverSysApi:SigningKeyFile"];
        if (string.IsNullOrWhiteSpace(keyFile))
        {
            keyFile = "api-signing.key";
        }

        if (!Path.IsPathRooted(keyFile))
        {
            keyFile = Path.Combine(environment.ContentRootPath, keyFile);
        }

        _key = LoadOrCreateKey(keyFile);
    }

    public (string Token, DateTime ExpiresAtUtc) Issue(
        Guid userId,
        string username,
        UserRole role,
        long permissionFlags,
        Guid sessionId)
    {
        var expiresAt = DateTime.UtcNow.Add(_lifetime);
        var payload = new ApiTokenPayload(
            userId,
            username,
            role,
            permissionFlags,
            new DateTimeOffset(expiresAt).ToUnixTimeSeconds(),
            sessionId);

        var body = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        return ($"{body}.{Sign(body)}", expiresAt);
    }

    public ApiPrincipal? Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var parts = token.Split('.');
        if (parts.Length != 2)
        {
            return null;
        }

        var expected = Sign(parts[0]);
        var provided = parts[1];
        if (expected.Length != provided.Length)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(provided)))
        {
            return null;
        }

        ApiTokenPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<ApiTokenPayload>(Base64UrlDecode(parts[0]));
        }
        catch (Exception)
        {
            return null;
        }

        // توكن بلا جلسة مرفوض: كل توكن لازم يكون مربوط بصف جلسة قابل للإلغاء.
        if (payload is null || string.IsNullOrWhiteSpace(payload.Un) || payload.Sid == Guid.Empty)
        {
            return null;
        }

        DateTime expiresAt;
        try
        {
            expiresAt = DateTimeOffset.FromUnixTimeSeconds(payload.Exp).UtcDateTime;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }

        if (expiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        return new ApiPrincipal(payload.Uid, payload.Un, payload.Role, payload.Perm, expiresAt, payload.Sid);
    }

    private string Sign(string body)
    {
        var hash = HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(body));
        return Base64UrlEncode(hash);
    }

    private static byte[] LoadOrCreateKey(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var existing = File.ReadAllBytes(path);
                if (existing.Length >= 32)
                {
                    return existing;
                }
            }

            var created = RandomNumberGenerator.GetBytes(32);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(path, created);
            return created;
        }
        catch (Exception)
        {
            // لو الملف مش قابل للكتابة، منعملش بلوك للسيرفر — توكن صالح للجلسة الحالية بس.
            return RandomNumberGenerator.GetBytes(32);
        }
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var text = value.Replace('-', '+').Replace('_', '/');
        switch (text.Length % 4)
        {
            case 2: text += "=="; break;
            case 3: text += "="; break;
            case 1: throw new FormatException("توكن غير صالح.");
        }

        return Convert.FromBase64String(text);
    }
}
