using CleverSys.Domain.Common;

namespace CleverSys.Domain.Events;

/// <summary>
/// حدث يتم إطلاقه عند تغير رصيد العميل نتيجة عملية مالية.
/// </summary>
public record CustomerBalanceUpdatedDomainEvent(
    Guid CustomerId, 
    decimal AmountChange, 
    string Reason) : IDomainEvent;
