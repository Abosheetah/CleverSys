using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Notifications;

public sealed record MarkNotificationReadCommand(Guid Id) : IRequest<Result<Unit>>;

public sealed record DeleteNotificationCommand(Guid Id) : IRequest<Result<Unit>>;

public sealed class MarkNotificationReadCommandHandler(
    IRepository<Notification> notifications,
    IUnitOfWork unitOfWork)
    : IRequestHandler<MarkNotificationReadCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(MarkNotificationReadCommand request, CancellationToken ct)
    {
        var notification = await notifications.Query()
            .Where(n => n.Id == request.Id && !n.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (notification is null)
        {
            return Result<Unit>.Failure("الإشعار غير موجود.");
        }

        notification.MarkRead();
        await unitOfWork.SaveChangesAsync(ct);

        return Result<Unit>.Success(Unit.Value);
    }
}

public sealed class DeleteNotificationCommandHandler(
    IRepository<Notification> notifications,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteNotificationCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(DeleteNotificationCommand request, CancellationToken ct)
    {
        var notification = await notifications.Query()
            .Where(n => n.Id == request.Id && !n.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (notification is null)
        {
            return Result<Unit>.Failure("الإشعار غير موجود.");
        }

        notification.SoftDelete();
        await unitOfWork.SaveChangesAsync(ct);

        return Result<Unit>.Success(Unit.Value);
    }
}