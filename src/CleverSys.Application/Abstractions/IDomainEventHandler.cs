using CleverSys.Domain.Common;

namespace CleverSys.Application.Abstractions;

public interface IDomainEventHandler
{
    Task HandleAsync(IDomainEvent domainEvent, CancellationToken ct);
}

public interface IDomainEventHandler<in TEvent> : IDomainEventHandler
    where TEvent : IDomainEvent
{
    Task Handle(TEvent domainEvent, CancellationToken ct);

    Task IDomainEventHandler.HandleAsync(IDomainEvent domainEvent, CancellationToken ct) =>
        Handle((TEvent)domainEvent, ct);
}