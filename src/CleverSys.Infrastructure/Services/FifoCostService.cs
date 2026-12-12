using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Infrastructure.Services;

public sealed class FifoCostService(AppDbContext context) : IFifoCostService
{
    public void AddLayer(
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        DateTime receivedAt,
        string sourceType,
        Guid? sourceId = null,
        string? reference = null,
        string? lotNumber = null,
        DateOnly? productionDate = null,
        DateOnly? expiryDate = null)
    {
        if (quantity <= 0m)
        {
            return;
        }

        context.InventoryCostLayers.Add(InventoryCostLayer.Create(
            itemId,
            warehouseId,
            receivedAt,
            quantity,
            unitCost,
            sourceType,
            sourceId,
            reference,
            lotNumber,
            productionDate,
            expiryDate));
    }

    public async Task<Result<decimal>> ConsumeAsync(
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal fallbackUnitCost,
        string sourceType,
        DateTime occurredAt,
        Guid? sourceId = null,
        Guid? sourceLineId = null,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
        {
            return Result<decimal>.Success(0m);
        }

        var layers = await context.InventoryCostLayers
            .Where(l => l.ItemId == itemId && l.WarehouseId == warehouseId && l.RemainingQuantity > 0m)
            // الأقرب انتهاءً أولاً (FEFO)، وبعدين الأقدم استلاماً للطبقات اللي بلا صلاحية.
            .OrderBy(l => l.ExpiryDate == null)
            .ThenBy(l => l.ExpiryDate)
            .ThenBy(l => l.ReceivedAt)
            .ThenBy(l => l.Id)
            .ToListAsync(ct);

        var remaining = quantity;
        var total = 0m;

        foreach (var layer in layers)
        {
            if (remaining <= 0m)
            {
                break;
            }

            var consumed = layer.Consume(remaining);
            if (consumed <= 0m)
            {
                continue;
            }

            context.InventoryCostConsumptions.Add(InventoryCostConsumption.Create(
                layer.Id, itemId, warehouseId, consumed, layer.UnitCost, sourceType, occurredAt, sourceId, sourceLineId));

            total += consumed * layer.UnitCost;
            remaining -= consumed;
        }

        // مخزون قديم مالوش طبقات (اتشرى قبل الميزة): بنكمّل بمتوسط تكلفة الصنف
        // عشان قيد التكلفة ما يطلعش ناقص.
        if (remaining > 0m)
        {
            total += remaining * fallbackUnitCost;
        }

        return Result<decimal>.Success(Math.Round(total, 4, MidpointRounding.AwayFromZero));
    }

    public async Task<Result<decimal>> RestoreAsync(
        Guid itemId,
        Guid warehouseId,
        Guid sourceLineId,
        decimal quantity,
        decimal fallbackUnitCost,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
        {
            return Result<decimal>.Success(0m);
        }

        var consumptions = await context.InventoryCostConsumptions
            .Where(c => c.SourceLineId == sourceLineId && !c.IsRestored)
            .OrderBy(c => c.ConsumedAt)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);

        var remaining = quantity;
        var total = 0m;

        foreach (var consumption in consumptions)
        {
            if (remaining <= 0m)
            {
                break;
            }

            var layer = await context.InventoryCostLayers.FirstOrDefaultAsync(l => l.Id == consumption.LayerId, ct);
            if (layer is null)
            {
                continue;
            }

            var restore = Math.Min(remaining, consumption.Quantity);
            if (restore <= 0m)
            {
                continue;
            }

            layer.Restore(restore);
            consumption.MarkRestored();
            total += restore * consumption.UnitCost;
            remaining -= restore;
        }

        if (remaining > 0m)
        {
            total += remaining * fallbackUnitCost;
        }

        return Result<decimal>.Success(Math.Round(total, 4, MidpointRounding.AwayFromZero));
    }
}
