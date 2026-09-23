using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;
using MediatR;

namespace CleverSys.Application.Events;

/// <summary>
/// يستمع لأحداث تعديل المخزون وينشئ سجل حركة المخزون (StockMovement) لكل دخول/خروج.
/// يُنفَّذ بعد حفظ التغييرات مباشرة عبر ناشر أحداث الدومين.
/// </summary>
public sealed class StockAdjustedDomainEventHandler(
    IRepository<StockMovement> stockMovements,
    IUnitOfWork unitOfWork)
    : IDomainEventHandler<StockAdjustedDomainEvent>
{
    public async Task Handle(StockAdjustedDomainEvent notification, CancellationToken cancellationToken)
    {
        var movementType = Enum.TryParse<StockMovementType>(notification.MovementType, out var parsed)
            ? parsed
            : StockMovementType.PositiveAdjustment;

        var movement = StockMovement.Create(
            notification.ItemId,
            notification.WarehouseId,
            notification.QuantityDelta,
            movementType,
            notification.Reference);

        stockMovements.Add(movement);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}