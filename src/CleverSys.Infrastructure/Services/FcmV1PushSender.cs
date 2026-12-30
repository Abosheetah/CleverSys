using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Notifications;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// إرسال إشعارات Firebase Cloud Messaging بالطريقة الحديثة (HTTP v1) بمفتاح حساب خدمة.
/// المفتاح بيتقرأ من متغير البيئة CLEVERSYS_FCM_SERVICE_ACCOUNT (مسار ملف JSON)
/// أو CLEVERSYS_FCM_SERVICE_ACCOUNT_JSON (نص JSON). لو مش موجود، الإرسال بيتخطى بهدوء
/// والتطبيق شغال عادي — المفاتيح بتتظبط وقت التسليم.
/// </summary>
public sealed class FcmV1PushSender : IPushSender
{
    private const string PathVariable = "CLEVERSYS_FCM_SERVICE_ACCOUNT";
    private const string JsonVariable = "CLEVERSYS_FCM_SERVICE_ACCOUNT_JSON";

    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(50);

    private readonly object _gate = new();
    private FcmServiceAccount? _account;
    private bool _resolved;
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public bool IsConfigured
    {
        get
        {
            EnsureAccount();
            return _account is not null;
        }
    }

    public async Task SendAsync(
        IReadOnlyCollection<string> tokens,
        string title,
        string body,
        CancellationToken ct = default)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        EnsureAccount();
        var account = _account;
        if (account is null)
        {
            // مفاتيح Firebase مش متظبطة: تخطي مسجل، مش استثناء.
            return;
        }

        var accessToken = await GetAccessTokenAsync(account, ct);
        if (accessToken is null)
        {
            return;
        }

        var endpoint = FcmPayloadBuilder.SendEndpoint(account);

        foreach (var token in tokens)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = JsonContent.Create(FcmPayloadBuilder.Message(token, title, body)),
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                using var response = await HttpClient.SendAsync(request, ct);

                // توكن ميت أو جهاز مش مسجل: مفيش داعي نعيد المحاولة عليه.
                if (response.StatusCode is System.Net.HttpStatusCode.NotFound
                    or System.Net.HttpStatusCode.BadRequest)
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                // الإشعار مش حرج: الفشل مايوقفش أي عملية في النظام.
                continue;
            }
        }
    }

    private void EnsureAccount()
    {
        lock (_gate)
        {
            if (_resolved)
            {
                return;
            }

            _resolved = true;

            var path = Environment.GetEnvironmentVariable(PathVariable);
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                _account = FcmPayloadBuilder.TryParseServiceAccount(File.ReadAllText(path));
            }

            if (_account is null)
            {
                var inline = Environment.GetEnvironmentVariable(JsonVariable);
                _account = FcmPayloadBuilder.TryParseServiceAccount(inline);
            }
        }
    }

    private async Task<string?> GetAccessTokenAsync(FcmServiceAccount account, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpiresAt)
            {
                return _accessToken;
            }
        }

        var assertion = BuildSignedJwt(account);
        if (assertion is null)
        {
            return null;
        }

        try
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = assertion,
            });

            using var response = await HttpClient.PostAsync(account.TokenUri, content, ct);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!document.RootElement.TryGetProperty("access_token", out var tokenElement))
            {
                return null;
            }

            var token = tokenElement.GetString();
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            lock (_gate)
            {
                _accessToken = token;
                _accessTokenExpiresAt = DateTimeOffset.UtcNow.Add(TokenLifetime);
            }

            return token;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>توقيع JWT بمفتاح حساب الخدمة (RS256).</summary>
    private static string? BuildSignedJwt(FcmServiceAccount account)
    {
        try
        {
            var header = FcmPayloadBuilder.Base64UrlJson("{\"alg\":\"RS256\",\"typ\":\"JWT\"}");
            var claims = FcmPayloadBuilder.JwtClaims(account, DateTimeOffset.UtcNow, TimeSpan.FromHours(1));
            var payload = FcmPayloadBuilder.Base64UrlJson(JsonSerializer.Serialize(claims));
            var signingInput = $"{header}.{payload}";

            using var rsa = RSA.Create();
            rsa.ImportFromPem(account.PrivateKeyPem);

            var signature = rsa.SignData(
                Encoding.UTF8.GetBytes(signingInput),
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);

            return $"{signingInput}.{FcmPayloadBuilder.Base64Url(signature)}";
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return null;
        }
    }
}
