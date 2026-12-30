using System.Net.Http.Json;
using CleverSys.Application.Abstractions;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// إرسال إشعارات Firebase Cloud Messaging (HTTP legacy).
/// المفتاح بيتقرأ من متغير البيئة CLEVERSYS_FCM_SERVER_KEY. لو مش موجود،
/// الإرسال بيتخطى بهدوء والتطبيق بيشتغل عادي — مفاتيح Firebase بتتظبط وقت التسليم.
/// </summary>
public sealed class FcmPushSender : IPushSender
{
    private const string FcmEndpoint = "https://fcm.googleapis.com/fcm/send";
    private const string ServerKeyVariable = "CLEVERSYS_FCM_SERVER_KEY";

    /// <summary>عميل HTTP واحد مشترك — الإرسال خفيف ومش محتاج إعدادات لكل طلب.</summary>
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ServerKey);

    private static string? ServerKey => Environment.GetEnvironmentVariable(ServerKeyVariable);

    public async Task SendAsync(
        IReadOnlyCollection<string> tokens,
        string title,
        string body,
        CancellationToken ct = default)
    {
        if (tokens.Count == 0 || !IsConfigured)
        {
            // مش متظبط = تخطي مسجل، مش استثناء: الإشعار مش حرج للبيعة.
            return;
        }

        var payload = new
        {
            registration_ids = tokens,
            notification = new { title, body },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, FcmEndpoint)
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.TryAddWithoutValidation("Authorization", $"key={ServerKey}");

        try
        {
            using var response = await HttpClient.SendAsync(request, ct);
            _ = response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // الفشل في الإشعار مايوقفش أي عملية — الأرقام في التطبيق هي المصدر.
        }
    }
}
