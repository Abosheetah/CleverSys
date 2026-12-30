using CleverSys.Api.Security;
using CleverSys.Application.Features.Notifications;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// إشعارات التطبيق من الموبايل: قايمة الإشعارات، تعليم كمقروء، حذف،
/// وإعدادات كل نوع إشعار على حدة.
/// </summary>
public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var notifications = app.MapGroup("/api/notifications")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Notifications, SystemPermission.Reports));

        notifications.MapGet("/", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetNotificationsQuery(), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        notifications.MapPost("/{id:guid}/read", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new MarkNotificationReadCommand(id), ct);
            return result.IsSuccess ? Results.Ok(new { ok = true }) : ApiResponses.Failure(result.Error);
        });

        notifications.MapDelete("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new DeleteNotificationCommand(id), ct);
            return result.IsSuccess ? Results.Ok(new { ok = true }) : ApiResponses.Failure(result.Error);
        });

        notifications.MapGet("/settings", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetNotificationSettingsQuery(), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // تعديل الإعدادات: الأيام قبل الاستحقاق + تفعيل/إيقاف كل نوع إشعار.
        notifications.MapPost("/settings", async (
            NotificationSettingsRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var current = await mediator.Send(new GetNotificationSettingsQuery(), ct);
            if (!current.IsSuccess || current.Value is null)
            {
                return ApiResponses.Failure(current.Error);
            }

            var existing = current.Value;
            var result = await mediator.Send(
                new UpdateNotificationSettingsCommand(
                    body.InstallmentLeadDays ?? existing.InstallmentLeadDays,
                    existing.WhatsAppEnabled,
                    existing.AdminWhatsAppNumber,
                    existing.WhatsAppMessageTemplate,
                    existing.WhatsAppDirectEnabled,
                    existing.WhatsAppProvider,
                    existing.WhatsAppInstanceId,
                    existing.WhatsAppApiToken,
                    existing.WhatsAppCountryCode,
                    body.InstallmentDueEnabled ?? existing.InstallmentDueEnabled,
                    body.VoucherOverReferenceEnabled ?? existing.VoucherOverReferenceEnabled),
                ct);

            return result.IsSuccess
                ? Results.Ok(new { ok = true })
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }
}

/// <summary>إعدادات الإشعارات من الموبايل — أي حقل فاضي معناه «سيب اللي موجود».</summary>
public sealed record NotificationSettingsRequest(
    int? InstallmentLeadDays,
    bool? InstallmentDueEnabled,
    bool? VoucherOverReferenceEnabled);
