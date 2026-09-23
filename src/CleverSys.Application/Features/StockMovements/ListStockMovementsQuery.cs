using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockMovements;

public sealed record StockMovementRowDto(
    Guid Id,
    DateTime OccurredAt,
    Guid ItemId,
    string? ItemCode,
    string? ItemName,
    string? WarehouseName,
    StockMovementType MovementType,
    string? TypeName,
    decimal QuantityDelta,
    string? Reference,
    string? Notes,
    string? CreatedBy);

public sealed record StockMovementsResult(
    List<StockMovementRowDto> Rows,
    decimal InTotal,
    decimal OutTotal,
    decimal NetDelta);

public sealed record ListStockMovementsQuery(
    Guid? WarehouseId = null,
    Guid? ItemId = null,
    string? ItemKeyword = null,
    StockMovementType? MovementType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Reference = null)
    : IRequest<Result<StockMovementsResult>>;

public sealed class ListStockMovementsQueryHandler(IRepository<StockMovement> movements)
    : IRequestHandler<ListStockMovementsQuery, Result<StockMovementsResult>>
{
    public async Task<Result<StockMovementsResult>> Handle(ListStockMovementsQuery request, CancellationToken ct)
    {
        var query = movements.Query()
            .Include(m => m.Item)
            .Include(m => m.Warehouse)
            .Where(m => !m.IsDeleted);

        if (request.WarehouseId.HasValue)
        {
            query = query.Where(m => m.WarehouseId == request.WarehouseId.Value);
        }

        if (request.ItemId.HasValue)
        {
            query = query.Where(m => m.ItemId == request.ItemId.Value);
        }

        if (request.MovementType.HasValue)
        {
            query = query.Where(m => m.MovementType == request.MovementType.Value);
        }

        if (request.DateFrom.HasValue)
        {
            query = query.Where(m => m.OccurredAt >= request.DateFrom.Value);
        }

        if (request.DateTo.HasValue)
        {
            query = query.Where(m => m.OccurredAt <= request.DateTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Reference))
        {
            var reference = request.Reference.Trim();
            query = query.Where(m => m.Reference != null && m.Reference.Contains(reference));
        }

        if (!string.IsNullOrWhiteSpace(request.ItemKeyword))
        {
            var keyword = request.ItemKeyword.Trim();
            query = query.Where(m => m.Item != null && (m.Item.Name.Contains(keyword) || m.Item.Code.Contains(keyword)));
        }

        var rows = await query
            .OrderByDescending(m => m.OccurredAt)
            .Take(500)
            .Select(m => new StockMovementRowDto(
                m.Id,
                m.OccurredAt,
                m.ItemId,
                m.Item!.Code,
                m.Item.Name,
                m.Warehouse!.Name,
                m.MovementType,
                null,
                m.QuantityDelta,
                m.Reference,
                m.Notes,
                m.CreatedBy))
            .ToListAsync(ct);

        rows = rows.Select(r => r with { TypeName = StockMovementTypeNames.Name(r.MovementType) }).ToList();

        var inTotal = rows.Where(r => r.QuantityDelta > 0).Sum(r => r.QuantityDelta);
        var outTotal = rows.Where(r => r.QuantityDelta < 0).Sum(r => -r.QuantityDelta);

        return Result<StockMovementsResult>.Success(new StockMovementsResult(
            rows,
            inTotal,
            outTotal,
            inTotal - outTotal));
    }
}