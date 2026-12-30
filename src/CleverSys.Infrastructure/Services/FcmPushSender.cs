using System.Net.Http.Json;
using System.Text.Json;
using CleverSys.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// إرسال إشعارات Firebase Cloud Messaging (HTTP v1).
/// المفتاح بيتقرأ من الإعدادات Push:ServerKey. لو مش موجود، الإرسال بيتخطى
/// ويسجل في اللوج — عشان التطبيق يشتغل عادي قبل ما مفاتيح Firebase تتظبط.
/// </summary>
public sealed class FcmPushSender(
    IConfiguration configuration,
    ILogger<FcmPushSender> logger) : IPushSender
{
    private const string FcmEndpoint = "https://fcm.googleapis.com/fcm/send";

    /// <summary>عميل HTTP واحد مشترك — الإرسال خفيف ومش محتاج إعدادات لكل طلب.</summary>
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ServerKey);

    private string? ServerKey => configuration["Push:ServerKey"];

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

        if (!IsConfigured)
        {
            logger.LogInformation(
                "Push skipped: مفاتيح Firebase مش متظبطة (Push:ServerKey). عدد الأجهزة المستهدفة {Count}.",
                tokens.Count);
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
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Push failed with status {Status}.", (int)response.StatusCode);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // الإشعار مش حرج: الفشل بيتسجل ومحدش بيقع بسببه.
            logger.LogWarning(ex, "Push request failed.");
        }
    }
}
