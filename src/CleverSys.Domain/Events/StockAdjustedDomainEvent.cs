using CleverSys.Domain.Common;

namespace CleverSys.Domain.Events;

public sealed record StockAdjustedDomainEvent(
    Guid ItemId,
    Guid WarehouseId,
    decimal QuantityDelta,
    string MovementType,
    string? Reference,
    DateTime OccurredAt) : IDomainEvent;