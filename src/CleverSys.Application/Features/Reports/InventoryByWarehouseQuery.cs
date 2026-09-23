using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

/// <summary>
/// رصيد صنف داخل مخزن واحد — كمية فعلية ومتاحة ومخصّصة وحدّ الخطر.
/// </summary>
public sealed record InventoryItemWarehouseDto(
    Guid WarehouseId,
    decimal Quantity,
    decimal AvailableQuantity,
    decimal AllocatedQuantity,
    decimal DangerQuantity);

/// <summary>
/// صف في تقرير الجرد — صنف واحد مع أرصدته في كل المخازن وإجمالياته.
/// </summary>
public sealed record InventoryItemRowDto(
    Guid ItemId,
    string Code,
    string Name,
    string UnitName,
    decimal TotalQuantity,
    decimal TotalAvailable,
    List<InventoryItemWarehouseDto> Stocks);

/// <summary>
/// عمود/مخزن في التقرير مع إجمالي كل المخازن.
/// </summary>
public sealed record InventoryWarehouseDto(
    Guid WarehouseId,
    string Name,
    decimal TotalQuantity,
    decimal TotalAvailable);

/// <summary>
/// جرد الأصناف على مستوى المخازن — كل صنف وكميته في كل مخزن.
/// </summary>
public sealed record InventoryByWarehouseDto(
    DateTime GeneratedOn,
    List<InventoryWarehouseDto> Warehouses,
    List<InventoryItemRowDto> Items);

public sealed record GetInventoryByWarehouseQuery : IRequest<Result<InventoryByWarehouseDto>>;

public sealed class GetInventoryByWarehouseQueryHandler(
    IRepository<Item> items,
    IRepository<Warehouse> warehouses)
    : IRequestHandler<GetInventoryByWarehouseQuery, Result<InventoryByWarehouseDto>>
{
    public async Task<Result<InventoryByWarehouseDto>> Handle(GetInventoryByWarehouseQuery request, CancellationToken ct)
    {
        var warehouseList = await warehouses.Query()
            .AsNoTracking()
            .Where(w => !w.IsDeleted)
            .OrderBy(w => w.Code)
            .ToListAsync(ct);

        var itemList = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted)
            .Include(i => i.Stocks)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .OrderBy(i => i.Code)
            .ToListAsync(ct);

        var warehouseRows = warehouseList
            .Select(w => new InventoryWarehouseDto(w.Id, w.Name, 0m, 0m))
            .ToList();
        var warehouseIndex = warehouseRows
            .Select((w, i) => (w.WarehouseId, i))
            .ToDictionary(x => x.WarehouseId, x => x.i);

        var itemRows = itemList
            .Select(i => new InventoryItemRowDto(
                i.Id,
                i.Code,
                i.Name,
                i.Units.FirstOrDefault(u => u.ConversionFactor == 1m)?.UnitOfMeasure?.Name ?? string.Empty,
                i.Stocks.Sum(s => s.Quantity),
                i.Stocks.Sum(s => s.AvailableQuantity),
                i.Stocks
                    .Select(s => new InventoryItemWarehouseDto(
                        s.WarehouseId,
                        s.Quantity,
                        s.AvailableQuantity,
                        s.AllocatedQuantity,
                        s.DangerQuantity))
                    .ToList()))
            .ToList();

        foreach (var row in itemRows)
        {
            foreach (var stock in row.Stocks)
            {
                if (warehouseIndex.TryGetValue(stock.WarehouseId, out var idx))
                {
                    var current = warehouseRows[idx];
                    warehouseRows[idx] = new InventoryWarehouseDto(
                        current.WarehouseId,
                        current.Name,
                        current.TotalQuantity + stock.Quantity,
                        current.TotalAvailable + stock.AvailableQuantity);
                }
            }
        }

        return Result<InventoryByWarehouseDto>.Success(new InventoryByWarehouseDto(
            DateTime.Now,
            warehouseRows,
            itemRows));
    }
}