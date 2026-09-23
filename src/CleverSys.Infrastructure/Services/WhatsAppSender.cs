using System.Net.Http.Json;
using System.Text.Json;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// إرسال رسائل واتساب مباشرة عبر مزوّد وسيط:
/// UltraMsg (https://api.ultramsg.com) أو Green API (https://api.green-api.com).
/// </summary>
public sealed class WhatsAppSender : IWhatsAppSender
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    public async Task<WhatsAppSendResult> SendAsync(WhatsAppSendRequest request, CancellationToken ct = default)
    {
        try
        {
            return request.Provider switch
            {
                WhatsAppProvider.UltraMsg => await SendUltraMsgAsync(request, ct),
                WhatsAppProvider.GreenApi => await SendGreenApiAsync(request, ct),
                _ => WhatsAppSendResult.Fail("مزوّد واتساب غير مدعوم."),
            };
        }
        catch (TaskCanceledException)
        {
            return WhatsAppSendResult.Fail("انتهت مهلة الاتصال بمزوّد واتساب.");
        }
        catch (HttpRequestException ex)
        {
            return WhatsAppSendResult.Fail($"تعذّر الاتصال بمزوّد واتساب: {ex.Message}");
        }
        catch (Exception ex)
        {
            return WhatsAppSendResult.Fail($"خطأ غير متوقع أثناء الإرسال: {ex.Message}");
        }
    }

    private static async Task<WhatsAppSendResult> SendUltraMsgAsync(WhatsAppSendRequest request, CancellationToken ct)
    {
        var url = $"https://api.ultramsg.com/{Uri.EscapeDataString(request.InstanceId)}/messages/chat";

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = request.ApiToken,
            ["to"] = request.Mobile,
            ["body"] = request.Message,
        });

        using var response = await Http.PostAsync(url, content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            return WhatsAppSendResult.Fail(ExtractError(body) ?? $"فشل الإرسال ({(int)response.StatusCode}).");
        }

        using var doc = TryParse(body);
        if (doc is not null)
        {
            if (doc.RootElement.TryGetProperty("sent", out var sent) &&
                sent.ValueKind == JsonValueKind.String &&
                !string.Equals(sent.GetString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return WhatsAppSendResult.Fail(ExtractError(body) ?? "رفض مزوّد UltraMsg إرسال الرسالة.");
            }
        }

        return WhatsAppSendResult.Ok();
    }

    private static async Task<WhatsAppSendResult> SendGreenApiAsync(WhatsAppSendRequest request, CancellationToken ct)
    {
        var url =
            $"https://api.green-api.com/waInstance{Uri.EscapeDataString(request.InstanceId)}/sendMessage/{Uri.EscapeDataString(request.ApiToken)}";

        var payload = new { chatId = $"{request.Mobile}@c.us", message = request.Message };

        using var response = await Http.PostAsJsonAsync(url, payload, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            return WhatsAppSendResult.Fail(ExtractError(body) ?? $"فشل الإرسال ({(int)response.StatusCode}).");
        }

        using var doc = TryParse(body);
        if (doc is not null && doc.RootElement.TryGetProperty("idMessage", out _))
        {
            return WhatsAppSendResult.Ok();
        }

        return WhatsAppSendResult.Fail(ExtractError(body) ?? "رفض مزوّد Green API إرسال الرسالة.");
    }

    private static JsonDocument? TryParse(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ExtractError(string body)
    {
        using var doc = TryParse(body);
        if (doc is null)
        {
            return string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        }

        if (doc.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
        {
            return message.GetString();
        }

        if (doc.RootElement.TryGetProperty("error", out var error))
        {
            return error.ValueKind == JsonValueKind.String ? error.GetString() : error.ToString();
        }

        return null;
    }
}