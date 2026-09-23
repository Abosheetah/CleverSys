using CleverSys.Domain.Enums;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// إرسال رسائل واتساب مباشرة عبر مزوّد وسيط (UltraMsg / Green API).
/// </summary>
public interface IWhatsAppSender
{
    Task<WhatsAppSendResult> SendAsync(WhatsAppSendRequest request, CancellationToken ct = default);
}

public sealed record WhatsAppSendRequest(
    WhatsAppProvider Provider,
    string InstanceId,
    string ApiToken,
    string Mobile,
    string Message);

public sealed record WhatsAppSendResult(bool Success, string? Error)
{
    public static WhatsAppSendResult Ok() => new(true, null);

    public static WhatsAppSendResult Fail(string error) => new(false, error);
}