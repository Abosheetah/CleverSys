using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

/// <summary>
/// أقدم دفعة متاحة للصنف في المخزن — اللي البيع هيمسكها أولاً (وارد أولاً صادر أولاً).
/// </summary>
public sealed record GetItemBatchQuery(Guid ItemId, Guid WarehouseId) : IRequest<Result<ItemBatchInfoDto?>>;

public sealed record ItemBatchInfoDto(
    DateTime ReceivedAt,
    decimal UnitCost,
    decimal RemainingQuantity,
    DateOnly? ExpiryDate = null,
    string? LotNumber = null);

public sealed class GetItemBatchQueryHandler(IRepository<InventoryCostLayer> layers)
    : IRequestHandler<GetItemBatchQuery, Result<ItemBatchInfoDto?>>
{
    public async Task<Result<ItemBatchInfoDto?>> Handle(GetItemBatchQuery request, CancellationToken ct)
    {
        var layer = await layers.Query()
            .AsNoTracking()
            .Where(l => l.ItemId == request.ItemId
                && l.WarehouseId == request.WarehouseId
                && l.RemainingQuantity > 0m)
            // نفس ترتيب الاستهلاك: الأقرب انتهاءً أولاً (FEFO).
            .OrderBy(l => l.ExpiryDate == null)
            .ThenBy(l => l.ExpiryDate)
            .ThenBy(l => l.ReceivedAt)
            .ThenBy(l => l.Id)
            .FirstOrDefaultAsync(ct);

        if (layer is null)
        {
            return Result<ItemBatchInfoDto?>.Success(null);
        }

        return Result<ItemBatchInfoDto?>.Success(new ItemBatchInfoDto(
            layer.ReceivedAt,
            layer.UnitCost,
            layer.RemainingQuantity,
            layer.ExpiryDate,
            layer.LotNumber));
    }
}
