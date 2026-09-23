using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record SendWhatsAppMessageCommand(string Mobile, string Message) : IRequest<Result<string>>;

public sealed record SendAllWhatsAppMessagesCommand : IRequest<Result<WhatsAppSendBatchResult>>;

public sealed record WhatsAppSendBatchResult(int Sent, int Failed, int Skipped, List<string> Errors);

public sealed class SendWhatsAppMessageCommandHandler(
    IRepository<NotificationSetting> settings,
    IWhatsAppSender sender)
    : IRequestHandler<SendWhatsAppMessageCommand, Result<string>>
{
    public async Task<Result<string>> Handle(SendWhatsAppMessageCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var readiness = WhatsAppDirectSend.Validate(setting);
        if (readiness is not null)
        {
            return Result<string>.Failure(readiness);
        }

        var digits = WhatsAppDirectSend.NormalizeMobile(request.Mobile, setting!.WhatsAppCountryCode);
        if (digits is null)
        {
            return Result<string>.Failure("رقم الموبايل غير صالح.");
        }

        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return Result<string>.Failure("نص الرسالة فارغ.");
        }

        var result = await sender.SendAsync(
            new WhatsAppSendRequest(
                setting!.WhatsAppProvider,
                setting.WhatsAppInstanceId!,
                setting.WhatsAppApiToken!,
                digits,
                request.Message),
            ct);

        return result.Success
            ? Result<string>.Success("تم إرسال الرسالة مباشرة إلى العميل.")
            : Result<string>.Failure(result.Error ?? "فشل إرسال الرسالة عبر مزوّد واتساب.");
    }
}

public sealed class SendAllWhatsAppMessagesCommandHandler(
    IRepository<NotificationSetting> settings,
    IWhatsAppSender sender,
    ISender mediator)
    : IRequestHandler<SendAllWhatsAppMessagesCommand, Result<WhatsAppSendBatchResult>>
{
    public async Task<Result<WhatsAppSendBatchResult>> Handle(SendAllWhatsAppMessagesCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        var readiness = WhatsAppDirectSend.Validate(setting);
        if (readiness is not null)
        {
            return Result<WhatsAppSendBatchResult>.Failure(readiness);
        }

        var messages = await mediator.Send(new GetWhatsAppMessagesQuery(), ct);
        if (!messages.IsSuccess)
        {
            return Result<WhatsAppSendBatchResult>.Failure(messages.Error);
        }

        var sent = 0;
        var failed = 0;
        var skipped = 0;
        var errors = new List<string>();

        foreach (var item in messages.Value.Items)
        {
            var digits = WhatsAppDirectSend.NormalizeMobile(item.CustomerMobile, setting!.WhatsAppCountryCode);
            if (digits is null || string.IsNullOrWhiteSpace(item.Message))
            {
                skipped++;
                errors.Add($"{item.CustomerName ?? "عميل"}: لا يوجد رقم موبايل صالح.");
                continue;
            }

            var result = await sender.SendAsync(
                new WhatsAppSendRequest(
                    setting!.WhatsAppProvider,
                    setting.WhatsAppInstanceId!,
                    setting.WhatsAppApiToken!,
                    digits,
                    item.Message),
                ct);

            if (result.Success)
            {
                sent++;
            }
            else
            {
                failed++;
                errors.Add($"{item.CustomerName ?? "عميل"}: {result.Error ?? "فشل الإرسال"}");
            }
        }

        return Result<WhatsAppSendBatchResult>.Success(new WhatsAppSendBatchResult(sent, failed, skipped, errors));
    }
}

internal static class WhatsAppDirectSend
{
    /// <summary>
    /// يعيد رسالة خطأ إذا لم يكن الإرسال المباشر جاهزًا، أو null إذا كان جاهزًا.
    /// </summary>
    public static string? Validate(NotificationSetting? setting)
    {
        if (setting is null || !setting.WhatsAppEnabled)
        {
            return "رسائل واتساب غير مفعّلة. فعّلها من صفحة الإعدادات.";
        }

        if (!setting.WhatsAppDirectEnabled)
        {
            return "الإرسال المباشر غير مفعّل. فعّله من إعدادات واتساب مع بيانات المزوّد.";
        }

        if (string.IsNullOrWhiteSpace(setting.WhatsAppInstanceId) || string.IsNullOrWhiteSpace(setting.WhatsAppApiToken))
        {
            return "بيانات مزوّد واتساب (Instance ID / Token) غير مكتملة. أكملها من صفحة الإعدادات.";
        }

        return null;
    }

    public static string? NormalizeMobile(string? mobile, string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(mobile))
        {
            return null;
        }

        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var cc = new string(countryCode.Where(char.IsDigit).ToArray());
            if (cc.Length > 0)
            {
                if (digits.StartsWith(cc, StringComparison.Ordinal))
                {
                    return digits;
                }

                if (digits.StartsWith('0'))
                {
                    return cc + digits.TrimStart('0');
                }
            }
        }

        return digits;
    }
}