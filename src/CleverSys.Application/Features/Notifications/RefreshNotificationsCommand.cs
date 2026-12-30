using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record RefreshNotificationsCommand : IRequest<Result<int>>;

public sealed class RefreshNotificationsCommandHandler(
    IRepository<InstallmentPlan> plans,
    IRepository<Notification> notifications,
    IRepository<NotificationSetting> settings,
    IRepository<DeviceToken> deviceTokens,
    IPushSender pushSender,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RefreshNotificationsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(RefreshNotificationsCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = NotificationSetting.Create(NotificationSetting.DefaultLeadDays);
            settings.Add(setting);
            await unitOfWork.SaveChangesAsync(ct);
        }

        // النوع ده متوقف من الإعدادات؟ مفيش إشعارات أقساط بتتولد.
        if (!setting.IsKindEnabled(NotificationKind.InstallmentDue))
        {
            return Result<int>.Success(0);
        }

        var today = DateTime.Today;
        var horizon = today.AddDays(setting.InstallmentLeadDays);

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
            .ToList();

        if (dueInstallments.Count == 0)
        {
            return Result<int>.Success(0);
        }

        var planIds = dueInstallments.Select(d => d.Plan.Id).Distinct().ToList();
        var existingKeys = await notifications.Query()
            .AsNoTracking()
            .Where(n => !n.IsDeleted
                        && n.Kind == NotificationKind.InstallmentDue
                        && n.InstallmentPlanId != null
                        && planIds.Contains(n.InstallmentPlanId.Value))
            .Select(n => new { n.InstallmentPlanId, n.InstallmentSequence })
            .ToListAsync(ct);

        var generated = 0;

        foreach (var due in dueInstallments)
        {
            var exists = existingKeys.Any(k =>
                k.InstallmentPlanId == due.Plan.Id && k.InstallmentSequence == due.Installment.Sequence);
            if (exists)
            {
                continue;
            }

            var reminder = BuildMessage(due, today);
            var notification = Notification.Create(
                NotificationKind.InstallmentDue,
                reminder,
                due.Installment.DueDate,
                customerId: due.Invoice.CustomerId,
                salesInvoiceId: due.Invoice.Id,
                installmentPlanId: due.Plan.Id,
                installmentSequence: due.Installment.Sequence);

            notifications.Add(notification);
            generated++;
        }

        if (generated > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);

            // Push للأجهزة المسجلة — لو مفاتيح Firebase مش متظبطة، الإرسال بيتخطى بهدوء.
            var tokens = await deviceTokens.Query()
                .AsNoTracking()
                .Where(t => !t.IsDeleted && t.IsActive)
                .Select(t => t.Token)
                .ToListAsync(ct);

            if (tokens.Count > 0 && pushSender.IsConfigured)
            {
                await pushSender.SendAsync(
                    tokens,
                    "إشعارات جديدة",
                    generated == 1 ? "فيه إشعار جديد في التطبيق." : $"فيه {generated} إشعارات جديدة في التطبيق.",
                    ct);
            }
        }

        return Result<int>.Success(generated);
    }

    private static string BuildMessage(
        (InstallmentPlan Plan, SalesInvoice Invoice, Installment Installment) due,
        DateTime today)
    {
        var customer = due.Invoice.Customer?.Name ?? "العميل";
        var invoiceNumber = due.Invoice.Number ?? string.Empty;
        var amount = due.Installment.Amount - due.Installment.PaidAmount;
        var dueDate = due.Installment.DueDate.Date;

        return dueDate == today
            ? $"العميل {customer} — اليوم تاريخ سداد قسط رقم {due.Installment.Sequence} من فاتورة {invoiceNumber} (المتبقي {amount:N2} ج.م.)."
            : dueDate == today.AddDays(1)
                ? $"العميل {customer} — غدًا تاريخ سداد قسط رقم {due.Installment.Sequence} من فاتورة {invoiceNumber} (المتبقي {amount:N2} ج.م.)."
                : dueDate < today
                    ? $"العميل {customer} — قسط رقم {due.Installment.Sequence} من فاتورة {invoiceNumber} متأخر — كان مستحقًا يوم {dueDate:dd/MM/yyyy} (المتبقي {amount:N2} ج.م.)."
                    : $"العميل {customer} — قسط رقم {due.Installment.Sequence} من فاتورة {invoiceNumber} مستحق يوم {dueDate:dd/MM/yyyy} (المتبقي {amount:N2} ج.م.).";
    }
}