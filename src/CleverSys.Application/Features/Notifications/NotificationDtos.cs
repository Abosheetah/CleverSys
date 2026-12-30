using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Notifications;

public sealed record NotificationDto(
    Guid Id,
    NotificationKind Kind,
    string Message,
    DateTime DueDate,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt,
    Guid? CustomerId,
    string? CustomerName,
    Guid? SalesInvoiceId,
    string? InvoiceNumber,
    Guid? InstallmentPlanId,
    int? InstallmentSequence,
    decimal? RemainingAmount);

public sealed record NotificationsResult(List<NotificationDto> Items, int UnreadCount);

public sealed record NotificationSettingDto(
    int InstallmentLeadDays,
    bool WhatsAppEnabled,
    string? AdminWhatsAppNumber,
    string? WhatsAppMessageTemplate,
    bool WhatsAppDirectEnabled,
    WhatsAppProvider WhatsAppProvider,
    string? WhatsAppInstanceId,
    string? WhatsAppApiToken,
    string? WhatsAppCountryCode,
    bool InstallmentDueEnabled = true,
    bool VoucherOverReferenceEnabled = true);

public sealed record WhatsAppMessageDto(
    Guid PlanId,
    Guid SalesInvoiceId,
    string InvoiceNumber,
    string? CustomerName,
    string? CustomerMobile,
    string? WaLink,
    int Sequence,
    DateTime DueDate,
    decimal Remaining,
    string Message);