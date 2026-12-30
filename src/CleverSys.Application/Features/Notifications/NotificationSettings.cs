using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record GetNotificationSettingsQuery : IRequest<Result<NotificationSettingDto>>;

public sealed record UpdateNotificationSettingsCommand(
    int InstallmentLeadDays,
    bool WhatsAppEnabled,
    string? AdminWhatsAppNumber,
    string? WhatsAppMessageTemplate,
    bool WhatsAppDirectEnabled = false,
    WhatsAppProvider WhatsAppProvider = WhatsAppProvider.UltraMsg,
    string? WhatsAppInstanceId = null,
    string? WhatsAppApiToken = null,
    string? WhatsAppCountryCode = "20",
    bool InstallmentDueEnabled = true,
    bool VoucherOverReferenceEnabled = true) : IRequest<Result<Unit>>;

public sealed class UpdateNotificationSettingsCommandValidator : AbstractValidator<UpdateNotificationSettingsCommand>
{
    public UpdateNotificationSettingsCommandValidator()
    {
        RuleFor(x => x.InstallmentLeadDays)
            .InclusiveBetween(0, 365)
            .WithMessage("عدد الأيام قبل الاستحقاق يجب أن يكون بين 0 و365.");

        When(x => x.WhatsAppEnabled, () =>
        {
            RuleFor(x => x.AdminWhatsAppNumber)
                .NotEmpty()
                .WithMessage("أدخل رقم واتساب الأدمن عند تفعيل رسائل الواتساب.");

            RuleFor(x => x.WhatsAppMessageTemplate)
                .NotEmpty()
                .WithMessage("أدخل نص الرسالة عند تفعيل رسائل الواتساب.");
        });

        When(x => x.WhatsAppEnabled && x.WhatsAppDirectEnabled, () =>
        {
            RuleFor(x => x.WhatsAppInstanceId)
                .NotEmpty()
                .WithMessage("أدخل معرّف النسخة (Instance ID) عند تفعيل الإرسال المباشر.");

            RuleFor(x => x.WhatsAppApiToken)
                .NotEmpty()
                .WithMessage("أدخل رمز API (Token) عند تفعيل الإرسال المباشر.");
        });
    }
}

public sealed class GetNotificationSettingsQueryHandler(
    IRepository<NotificationSetting> settings,
    IUnitOfWork unitOfWork)
    : IRequestHandler<GetNotificationSettingsQuery, Result<NotificationSettingDto>>
{
    public async Task<Result<NotificationSettingDto>> Handle(GetNotificationSettingsQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = NotificationSetting.Create(NotificationSetting.DefaultLeadDays);
            settings.Add(setting);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result<NotificationSettingDto>.Success(NotificationSettingMapper.ToDto(setting));
    }
}

public sealed class UpdateNotificationSettingsCommandHandler(
    IRepository<NotificationSetting> settings,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateNotificationSettingsCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(UpdateNotificationSettingsCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = NotificationSetting.Create(
                request.InstallmentLeadDays,
                request.WhatsAppEnabled,
                request.AdminWhatsAppNumber,
                request.WhatsAppMessageTemplate,
                request.WhatsAppDirectEnabled,
                request.WhatsAppProvider,
                request.WhatsAppInstanceId,
                request.WhatsAppApiToken,
                request.WhatsAppCountryCode);
            settings.Add(setting);
        }
        else
        {
            setting.SetInstallmentLeadDays(request.InstallmentLeadDays);
            setting.SetWhatsAppSettings(
                request.WhatsAppEnabled,
                request.AdminWhatsAppNumber,
                request.WhatsAppMessageTemplate);
            setting.SetWhatsAppDirectSettings(
                request.WhatsAppDirectEnabled,
                request.WhatsAppProvider,
                request.WhatsAppInstanceId,
                request.WhatsAppApiToken,
                request.WhatsAppCountryCode);
            setting.SetKindEnabled(NotificationKind.InstallmentDue, request.InstallmentDueEnabled);
            setting.SetKindEnabled(NotificationKind.VoucherOverReference, request.VoucherOverReferenceEnabled);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<Unit>.Success(Unit.Value);
    }
}

internal static class NotificationSettingMapper
{
    public static NotificationSettingDto ToDto(NotificationSetting setting) => new(
        setting.InstallmentLeadDays,
        setting.WhatsAppEnabled,
        setting.AdminWhatsAppNumber,
        setting.WhatsAppMessageTemplate,
        setting.WhatsAppDirectEnabled,
        setting.WhatsAppProvider,
        setting.WhatsAppInstanceId,
        setting.WhatsAppApiToken,
        setting.WhatsAppCountryCode,
        setting.InstallmentDueEnabled,
        setting.VoucherOverReferenceEnabled);
}