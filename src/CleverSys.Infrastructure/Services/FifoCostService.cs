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
            .ToListAsync(ct);

        // الأقرب انتهاءً أولاً (FEFO)، وبعدين الأقدم استلاماً للطبقات اللي بلا صلاحية.
        var ordered = layers
            .OrderBy(l => l.ExpiryDate == null)
            .ThenBy(l => l.ExpiryDate)
            .ThenBy(l => l.ReceivedAt)
            .ThenBy(l => l.Id)
            .ToList();

        return Result<decimal>.Success(ConsumeLayers(
            ordered, itemId, warehouseId, quantity, fallbackUnitCost, sourceType, occurredAt, sourceId, sourceLineId));
    }

    public async Task<Result<decimal>> ConsumeFromPurchaseAsync(
        Guid itemId,
        Guid warehouseId,
        Guid purchaseInvoiceId,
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
            .ToListAsync(ct);

        // مرتجع الشراء بيسحب من طبقات الفاتورة نفسها بس (الأقدم استلاماً)،
        // عشان الكمية اللي بترجع للمورد تخرج من الدفعة اللي دخلت بيها.
        // لو الفاتورة نفسها ماعندهاش رصيد كفاية (اتبيع جزء منها) الجزء الناقص
        // بيتحسب بسعر الفاتورة (fallbackUnitCost) من غير ما نلمس طبقات دفعات تانية —
        // خلط تكلفة دفعة بدفعة قرار محاسبي مش بناخده تلقائياً.
        var ordered = layers
            .Where(l => l.SourceId == purchaseInvoiceId)
            .OrderBy(l => l.ReceivedAt)
            .ThenBy(l => l.Id)
            .ToList();

        return Result<decimal>.Success(ConsumeLayers(
            ordered, itemId, warehouseId, quantity, fallbackUnitCost, sourceType, occurredAt, sourceId, sourceLineId));
    }

    public async Task<Result<decimal>> RestoreAsync(
        Guid itemId,
        Guid warehouseId,
        Guid sourceLineId,
        decimal quantity,
        decimal fallbackUnitCost,
        string sourceType,
        DateTime occurredAt,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
        {
            return Result<decimal>.Success(0m);
        }

        // كل حركات السطر: استهلاك البيع بالموجب، والمرتجعات اللي قبله بالسالب.
        // صافي كل طبقة هو اللي لسه ممكن يترجع، وده اللي بيخلي المرتجع الجزئي
        // المتكرر على نفس البند صح: كل مرة بيرجّع المتبقي بس.
        var movements = await context.InventoryCostConsumptions
            .Where(c => c.SourceLineId == sourceLineId)
            .ToListAsync(ct);

        var layers = movements
            .GroupBy(m => m.LayerId)
            .Select(g =>
            {
                var net = g.Sum(m => m.Quantity);

                // سطور قديمة اتعلّمت «مرجّعة» بالطريقة القديمة (بدون حركات عكسية)
                // بتتعامل كمسددة، عشان ما نرجّعش كمية اتعلّمت مرجّعة قبل كده.
                var legacyClosed = net > 0m && g.All(m => m.IsRestored) && !g.Any(m => m.Quantity < 0m);
                if (legacyClosed)
                {
                    net = 0m;
                }

                return new
                {
                    LayerId = g.Key,
                    Net = net,
                    UnitCost = g.First().UnitCost,
                    FirstAt = g.Min(m => m.ConsumedAt),
                    Rows = g.ToList()
                };
            })
            .ToList();

        // طبقات اترجعت بالكامل: بنعلّم سطورها كمرجّعة.
        foreach (var closed in layers.Where(x => x.Net <= 0m))
        {
            foreach (var row in closed.Rows.Where(r => !r.IsRestored))
            {
                row.MarkRestored();
            }
        }

        var remaining = quantity;
        var total = 0m;

        // بنرجّع بنفس ترتيب الصرف (الأقرب انتهاءً ثم الأقدم استلاماً) عشان
        // المرتجع الجزئي يرجع للدفعة اللي البيع خد منها فعلاً.
        var open = new List<(decimal Net, InventoryCostLayer Layer, List<InventoryCostConsumption> Rows, decimal UnitCost)>();
        foreach (var entry in layers.Where(x => x.Net > 0m))
        {
            var layer = await context.InventoryCostLayers.FirstOrDefaultAsync(l => l.Id == entry.LayerId, ct);
            if (layer is null)
            {
                continue;
            }

            open.Add((entry.Net, layer, entry.Rows, entry.UnitCost));
        }

        foreach (var entry in open
                     .OrderBy(x => x.Layer.ExpiryDate == null)
                     .ThenBy(x => x.Layer.ExpiryDate)
                     .ThenBy(x => x.Layer.ReceivedAt)
                     .ThenBy(x => x.Layer.Id))
        {
            if (remaining <= 0m)
            {
                break;
            }

            var layer = entry.Layer;
            var restore = Math.Min(remaining, entry.Net);
            if (restore <= 0m)
            {
                continue;
            }

            layer.Restore(restore);

            // حركة إرجاع عكسية على نفس الطبقة بنفس تكلفتها الأصلية.
            context.InventoryCostConsumptions.Add(InventoryCostConsumption.CreateReversal(
                layer.Id, itemId, warehouseId, restore, entry.UnitCost, sourceType, occurredAt, null, sourceLineId));

            total += restore * entry.UnitCost;
            remaining -= restore;

            if (restore >= entry.Net)
            {
                foreach (var row in entry.Rows.Where(r => !r.IsRestored))
                {
                    row.MarkRestored();
                }
            }
        }

        if (remaining > 0m)
        {
            total += remaining * fallbackUnitCost;
        }

        return Result<decimal>.Success(Math.Round(total, 4, MidpointRounding.AwayFromZero));
    }

    private decimal ConsumeLayers(
        IReadOnlyList<InventoryCostLayer> layers,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal fallbackUnitCost,
        string sourceType,
        DateTime occurredAt,
        Guid? sourceId,
        Guid? sourceLineId)
    {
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

        return Math.Round(total, 4, MidpointRounding.AwayFromZero);
    }
}
