using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record GetWhatsAppMessagesQuery : IRequest<Result<WhatsAppMessagesResult>>;

public sealed record WhatsAppMessagesResult(
    List<WhatsAppMessageDto> Items,
    bool WhatsAppEnabled,
    bool HasAdminNumber,
    bool DirectSendEnabled,
    bool DirectSendConfigured);

public sealed class GetWhatsAppMessagesQueryHandler(
    IRepository<InstallmentPlan> plans,
    IRepository<NotificationSetting> settings,
    IUnitOfWork unitOfWork)
    : IRequestHandler<GetWhatsAppMessagesQuery, Result<WhatsAppMessagesResult>>
{
    public async Task<Result<WhatsAppMessagesResult>> Handle(GetWhatsAppMessagesQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = NotificationSetting.Create(NotificationSetting.DefaultLeadDays);
            settings.Add(setting);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var today = DateTime.Today;
        var horizon = today.AddDays(setting.InstallmentLeadDays);
        var template = string.IsNullOrWhiteSpace(setting.WhatsAppMessageTemplate)
            ? NotificationSetting.DefaultWhatsAppMessageTemplate
            : setting.WhatsAppMessageTemplate;

        var countryCode = setting.WhatsAppCountryCode;

        var activePlans = await plans.Query()
            .AsNoTracking()
            .Where(p => !p.IsDeleted && !p.IsCompleted)
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .ToListAsync(ct);

        var dueInstallments = activePlans
            .Where(p => p.SalesInvoice != null)
            .SelectMany(p => p.Installments
                .Where(i => !i.IsPaid && i.DueDate.Date <= horizon)
                .Select(i => (Plan: p, Invoice: p.SalesInvoice!, Installment: i)))
            .OrderBy(x => x.Installment.DueDate)
            .ToList();

        var items = dueInstallments
            .Select(x => BuildMessage(x, template, countryCode))
            .ToList();

        return Result<WhatsAppMessagesResult>.Success(new WhatsAppMessagesResult(
            items,
            setting.WhatsAppEnabled,
            !string.IsNullOrWhiteSpace(setting.AdminWhatsAppNumber),
            setting.WhatsAppDirectEnabled,
            setting.WhatsAppDirectEnabled
                && !string.IsNullOrWhiteSpace(setting.WhatsAppInstanceId)
                && !string.IsNullOrWhiteSpace(setting.WhatsAppApiToken)));
    }

    private static WhatsAppMessageDto BuildMessage(
        (InstallmentPlan Plan, Domain.Entities.SalesInvoice Invoice, Installment Installment) due,
        string template,
        string? countryCode)
    {
        var customer = due.Invoice.Customer?.Name ?? "العميل";
        var invoiceNumber = due.Invoice.Number ?? string.Empty;
        var remaining = due.Installment.Amount - due.Installment.PaidAmount;
        var dueDate = due.Installment.DueDate.Date;

        var message = template
            .Replace("{customer}", customer)
            .Replace("{invoice}", invoiceNumber)
            .Replace("{amount}", $"{remaining:N2}")
            .Replace("{dueDate}", dueDate.ToString("dd/MM/yyyy"))
            .Replace("{sequence}", due.Installment.Sequence.ToString());

        var mobile = due.Invoice.Customer?.Contact?.Mobile;
        var waLink = BuildWaLink(mobile, message, countryCode);

        return new WhatsAppMessageDto(
            due.Plan.Id,
            due.Invoice.Id,
            invoiceNumber,
            customer,
            mobile,
            waLink,
            due.Installment.Sequence,
            dueDate,
            remaining,
            message);
    }

    private static string? BuildWaLink(string? mobile, string message, string? countryCode)
    {
        var digits = WhatsAppDirectSend.NormalizeMobile(mobile, countryCode);
        if (digits is null)
        {
            return null;
        }

        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }
}