using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record GetNotificationsQuery : IRequest<Result<NotificationsResult>>;

public sealed class GetNotificationsQueryHandler(IRepository<Notification> notifications)
    : IRequestHandler<GetNotificationsQuery, Result<NotificationsResult>>
{
    public async Task<Result<NotificationsResult>> Handle(GetNotificationsQuery request, CancellationToken ct)
    {
        var items = await notifications.Query()
            .AsNoTracking()
            .Include(n => n.Customer)
            .Include(n => n.SalesInvoice)
            .Where(n => !n.IsDeleted)
            .OrderByDescending(n => n.IsRead)
            .ThenByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        return Result<NotificationsResult>.Success(new NotificationsResult(
            items.Select(n => new NotificationDto(
                n.Id,
                n.Kind,
                n.Message ?? string.Empty,
                n.DueDate,
                n.IsRead,
                n.ReadAt,
                n.CreatedAt,
                n.CustomerId,
                n.Customer?.Name,
                n.SalesInvoiceId,
                n.SalesInvoice?.Number,
                n.InstallmentPlanId,
                n.InstallmentSequence,
                null)).ToList(),
            items.Count(n => !n.IsRead)));
    }
}