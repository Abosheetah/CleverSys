using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.StockMovements;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.InventoryAdjustments;

public sealed record InventoryAdjustmentListItemDto(
    Guid Id,
    string Number,
    DateTime AdjustmentDate,
    StockMovementType AdjustmentType,
    string? TypeName,
    string? WarehouseName,
    decimal TotalValue,
    int ItemCount,
    string? Notes,
    string? CreatedBy);

public sealed record ListInventoryAdjustmentsQuery(int Take = 50) : IRequest<Result<List<InventoryAdjustmentListItemDto>>>;

public sealed class ListInventoryAdjustmentsQueryHandler(IRepository<InventoryAdjustment> adjustments)
    : IRequestHandler<ListInventoryAdjustmentsQuery, Result<List<InventoryAdjustmentListItemDto>>>
{
    public async Task<Result<List<InventoryAdjustmentListItemDto>>> Handle(ListInventoryAdjustmentsQuery request, CancellationToken ct)
    {
        var rows = await adjustments.Query()
            .Where(a => !a.IsDeleted)
            .OrderByDescending(a => a.AdjustmentDate)
            .ThenByDescending(a => a.CreatedAt)
            .Take(request.Take)
            .Select(a => new InventoryAdjustmentListItemDto(
                a.Id,
                a.Number,
                a.AdjustmentDate,
                a.Type,
                null,
                a.Warehouse!.Name,
                a.TotalValue,
                a.Items.Count,
                a.Notes,
                a.CreatedBy))
            .ToListAsync(ct);

        rows = rows.Select(r => r with { TypeName = StockMovementTypeNames.Name(r.AdjustmentType) }).ToList();

        return Result<List<InventoryAdjustmentListItemDto>>.Success(rows);
    }
}