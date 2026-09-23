using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using MediatR;

namespace CleverSys.Infrastructure.Persistence;

/// <summary>
/// غلاف يربط أحداث الدومين (IDomainEvent) بآلية MediatR دون ربط الـ Domain بنفس MediatR.
/// حالة واحدة تكفي — يُنفَّذ التوزيع على المعالجات المخصصة داخل الـ Handler.
/// </summary>
public sealed record DomainEventNotification(IDomainEvent DomainEvent) : INotification;

public sealed class DomainEventNotificationHandler(IServiceProvider serviceProvider)
    : INotificationHandler<DomainEventNotification>
{
    public async Task Handle(DomainEventNotification notification, CancellationToken ct)
    {
        var eventType = notification.DomainEvent.GetType();
        var closedHandlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);

        if (serviceProvider.GetService(closedHandlerType) is IDomainEventHandler handler)
        {
            await handler.HandleAsync(notification.DomainEvent, ct);
        }
    }
}