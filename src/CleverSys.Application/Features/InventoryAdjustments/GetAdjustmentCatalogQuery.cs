using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.InventoryAdjustments;

public sealed record AdjustmentCatalogItemDto(
    Guid ItemId,
    string Code,
    string Name,
    decimal Quantity,
    decimal AvailableQuantity,
    decimal PurchaseCost,
    bool IsLow,
    bool IsActive = true);

public sealed record GetAdjustmentCatalogQuery(Guid? WarehouseId) : IRequest<Result<List<AdjustmentCatalogItemDto>>>;

public sealed class GetAdjustmentCatalogQueryHandler(
    IRepository<Item> items,
    IRepository<ItemUnit> itemUnits)
    : IRequestHandler<GetAdjustmentCatalogQuery, Result<List<AdjustmentCatalogItemDto>>>
{
    public async Task<Result<List<AdjustmentCatalogItemDto>>> Handle(GetAdjustmentCatalogQuery request, CancellationToken ct)
    {
        if (!request.WarehouseId.HasValue)
        {
            return Result<List<AdjustmentCatalogItemDto>>.Success([]);
        }

        var warehouseId = request.WarehouseId.Value;

        var stockRows = await items.Query()
            .Where(i => !i.IsDeleted)
            .SelectMany(i => i.Stocks.Where(s => s.WarehouseId == warehouseId), (i, s) => new
            {
                i.Id,
                i.Code,
                i.Name,
                i.PurchaseUnitCost,
                i.IsActive,
                s.Quantity,
                s.AvailableQuantity,
                s.DangerQuantity,
            })
            .ToListAsync(ct);

        if (stockRows.Count == 0)
        {
            return Result<List<AdjustmentCatalogItemDto>>.Success([]);
        }

        var itemIds = stockRows.Select(r => r.Id).ToList();
        var unitCosts = await itemUnits.Query()
            .Where(u => itemIds.Contains(u.ItemId))
            .ToListAsync(ct);
        var baseUnitCost = unitCosts
            .GroupBy(u => u.ItemId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(u => u.ConversionFactor).First().PurchaseCost);

        var result = stockRows
            .Select(r => new AdjustmentCatalogItemDto(
                r.Id,
                r.Code,
                r.Name,
                r.Quantity,
                r.AvailableQuantity,
                baseUnitCost.GetValueOrDefault(r.Id, r.PurchaseUnitCost),
                r.Quantity <= r.DangerQuantity,
                r.IsActive))
            .OrderBy(x => x.Name)
            .ToList();

        return Result<List<AdjustmentCatalogItemDto>>.Success(result);
    }
}
