using CleverSys.Domain.Common;

namespace CleverSys.Domain.Events;

/// <summary>
/// حدث يتم إطلاقه عند تغير رصيد المورد نتيجة عملية مالية.
/// </summary>
public record SupplierBalanceUpdatedDomainEvent(
    Guid SupplierId, 
    decimal AmountChange, 
    string Reason) : IDomainEvent;
