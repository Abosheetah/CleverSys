using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

public sealed record ItemStockRowDto(
    Guid WarehouseId,
    string WarehouseName,
    decimal Quantity,
    decimal AvailableQuantity,
    decimal DangerQuantity);

/// <summary>شاشة تفاصيل صنف — السعر والرصيد في كل مخزن (بدون تكلفة أو هامش).</summary>
public sealed record ItemDetailsDto(
    Guid ItemId,
    string Code,
    string Name,
    string UnitName,
    decimal SellingPrice,
    decimal? FinalSellingPrice,
    decimal Quantity,
    decimal DangerQuantity,
    bool IsActive,
    DateOnly? ExpiryDate,
    List<ItemStockRowDto> Stocks);

public sealed record GetItemDetailsQuery(Guid ItemId) : IRequest<Result<ItemDetailsDto>>;

public sealed class GetItemDetailsQueryHandler(IRepository<Item> items)
    : IRequestHandler<GetItemDetailsQuery, Result<ItemDetailsDto>>
{
    public async Task<Result<ItemDetailsDto>> Handle(GetItemDetailsQuery request, CancellationToken ct)
    {
        var item = await items.Query()
            .AsNoTracking()
            .Include(i => i.Stocks).ThenInclude(s => s.Warehouse)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .FirstOrDefaultAsync(i => i.Id == request.ItemId && !i.IsDeleted, ct);

        if (item is null)
        {
            return Result<ItemDetailsDto>.Failure("الصنف غير موجود.");
        }

        var stocks = item.Stocks
            .Select(s => new ItemStockRowDto(
                s.WarehouseId,
                s.Warehouse?.Name ?? string.Empty,
                s.Quantity,
                s.AvailableQuantity,
                s.DangerQuantity))
            .OrderByDescending(s => s.Quantity)
            .ToList();

        var dto = new ItemDetailsDto(
            item.Id,
            item.Code,
            item.Name,
            item.Units.FirstOrDefault(u => u.ConversionFactor == 1m)?.UnitOfMeasure?.Name ?? string.Empty,
            item.DefaultSellingPrice,
            item.FinalSellingPrice,
            item.Stocks.Sum(s => s.Quantity),
            item.Stocks.Sum(s => s.DangerQuantity),
            item.IsActive,
            item.ExpiryDate,
            stocks);

        return Result<ItemDetailsDto>.Success(dto);
    }
}
