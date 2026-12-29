using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Application.Features.StockMovements;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// حركة المخزون للقراءة من الموبايل: صاحب المحل يتابع إيه اللي دخل وطلع
/// من غير ما يقعد على الكمبيوتر. قراءة بس — أي تعديل بيمر على مستنداته.
/// </summary>
public static class StockEndpoints
{
    public static IEndpointRouteBuilder MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var stock = app.MapGroup("/api/stock")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items, SystemPermission.Reports));

        // حركة المخزون: بفلتر صنف/مخزن/نوع الحركة، وملخص داخل/خارج.
        stock.MapGet("/movements", async (
            Guid? itemId,
            Guid? warehouseId,
            string? type,
            DateTime? from,
            DateTime? to,
            IMediator mediator,
            CancellationToken ct) =>
        {
            StockMovementType? movementType = null;
            if (!string.IsNullOrWhiteSpace(type) &&
                Enum.TryParse<StockMovementType>(type.Trim(), ignoreCase: true, out var parsed) &&
                Enum.IsDefined(parsed))
            {
                movementType = parsed;
            }

            var result = await mediator.Send(
                new ListStockMovementsQuery(
                    WarehouseId: warehouseId,
                    ItemId: itemId,
                    MovementType: movementType,
                    DateFrom: from,
                    DateTo: to),
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(new ApiStockMovementsDto(
                result.Value.InTotal,
                result.Value.OutTotal,
                result.Value.NetDelta,
                result.Value.Rows
                    .Select(r => new ApiStockMovementDto(
                        r.Id,
                        r.OccurredAt,
                        r.ItemId,
                        r.ItemCode ?? string.Empty,
                        r.ItemName ?? string.Empty,
                        r.WarehouseName ?? string.Empty,
                        r.MovementType.ToString(),
                        r.TypeName ?? string.Empty,
                        r.QuantityDelta,
                        r.Reference,
                        r.CreatedBy))
                    .ToList()));
        });

        // مستند تالف: تسجيل البضاعة التالفة بسببه — البند ده خسارة بتظهر في تقرير لوحدها.
        stock.MapPost("/damage", async (
            ApiDamageRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var reason = DamageIntake.NormalizeReason(body.Reason);
            if (!DamageIntake.IsReasonAcceptable(reason))
            {
                return ApiResponses.Failure($"سبب التلف إلزامي ({DamageIntake.MinimumReasonLength} حروف على الأقل).");
            }

            if (body.Items is null || body.Items.Count == 0)
            {
                return ApiResponses.Failure("أضف صنف واحد على الأقل للتالف.");
            }

            if (body.Items.Any(i => i.Quantity <= 0m))
            {
                return ApiResponses.Failure("كمية التالف لازم تكون أكبر من صفر.");
            }

            var notes = string.IsNullOrWhiteSpace(body.Notes)
                ? $"تالف: {reason}"
                : $"تالف: {reason} — {body.Notes.Trim()}";

            var result = await mediator.Send(
                new CreateInventoryAdjustmentCommand(
                    body.WarehouseId,
                    body.DamageDate ?? DateTime.Now,
                    StockMovementType.Wastage,
                    notes,
                    body.Items
                        .Select(i => new InventoryAdjustmentLineRequest(i.ItemId, i.Quantity, i.UnitCost))
                        .ToList()),
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            var document = result.Value;
            return Results.Ok(new ApiDamageDocumentDto(
                document.Id,
                document.Number,
                document.AdjustmentDate,
                document.WarehouseName ?? string.Empty,
                document.TotalValue,
                reason,
                document.Items.Count));
        });

        // قايمة مستندات التالف — التالف ليه قايمته لوحده مش مخلوط بالتسويات.
        stock.MapGet("/damage", async (
            int? take,
            IRepository<InventoryAdjustment> adjustments,
            CancellationToken ct) =>
        {
            var size = take is > 0 and <= 200 ? take.Value : 50;

            var rows = await adjustments.Query()
                .AsNoTracking()
                .Where(a => !a.IsDeleted && a.Type == StockMovementType.Wastage)
                .OrderByDescending(a => a.AdjustmentDate)
                .ThenByDescending(a => a.CreatedAt)
                .Take(size)
                .Select(a => new ApiDamageDocumentDto(
                    a.Id,
                    a.Number,
                    a.AdjustmentDate,
                    a.Warehouse != null ? a.Warehouse.Name : string.Empty,
                    a.TotalValue,
                    a.Notes,
                    a.Items.Count))
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        return app;
    }
}
