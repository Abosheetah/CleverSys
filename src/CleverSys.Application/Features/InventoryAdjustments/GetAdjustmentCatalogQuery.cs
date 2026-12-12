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
    IRepository<ItemUnit> itemUnits,
    IRepository<ItemWarehouseStock> warehouseStocks)
    : IRequestHandler<GetAdjustmentCatalogQuery, Result<List<AdjustmentCatalogItemDto>>>
{
    public async Task<Result<List<AdjustmentCatalogItemDto>>> Handle(GetAdjustmentCatalogQuery request, CancellationToken ct)
    {
        if (!request.WarehouseId.HasValue)
        {
            return Result<List<AdjustmentCatalogItemDto>>.Success([]);
        }

        var warehouseId = request.WarehouseId.Value;

        // كل الأصناف النشطة بتظهر في التسوية — حتى اللي لسه مش متسجل في المخزن،
        // عشان تقدر تديها رصيد افتتاحي من غير أي خطوة زيادة.
        var itemRows = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive)
            .Select(i => new { i.Id, i.Code, i.Name, i.PurchaseUnitCost })
            .ToListAsync(ct);

        if (itemRows.Count == 0)
        {
            return Result<List<AdjustmentCatalogItemDto>>.Success([]);
        }

        var stockRows = await warehouseStocks.Query()
            .AsNoTracking()
            .Where(s => s.WarehouseId == warehouseId)
            .Select(s => new { s.ItemId, s.Quantity, s.AvailableQuantity, s.DangerQuantity })
            .ToListAsync(ct);
        var stockLookup = stockRows.ToDictionary(s => s.ItemId);

        var itemIds = itemRows.Select(r => r.Id).ToList();
        var unitCosts = await itemUnits.Query()
            .Where(u => itemIds.Contains(u.ItemId))
            .ToListAsync(ct);
        var baseUnitCost = unitCosts
            .GroupBy(u => u.ItemId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(u => u.ConversionFactor).First().PurchaseCost);

        var result = itemRows
            .Select(r =>
            {
                var stock = stockLookup.GetValueOrDefault(r.Id);
                var quantity = stock?.Quantity ?? 0m;
                var available = stock?.AvailableQuantity ?? 0m;
                var danger = stock?.DangerQuantity ?? 0m;

                return new AdjustmentCatalogItemDto(
                    r.Id,
                    r.Code,
                    r.Name,
                    quantity,
                    available,
                    baseUnitCost.GetValueOrDefault(r.Id, r.PurchaseUnitCost),
                    stock is not null && quantity <= danger,
                    true);
            })
            .OrderBy(x => x.Name)
            .ToList();

        return Result<List<AdjustmentCatalogItemDto>>.Success(result);
    }
}

