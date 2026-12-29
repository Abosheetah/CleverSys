using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Features.StockMovements;
using CleverSys.Domain.Enums;
using MediatR;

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

        return app;
    }
}
