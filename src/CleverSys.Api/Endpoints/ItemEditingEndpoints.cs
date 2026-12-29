using CleverSys.Api.Security;
using CleverSys.Application.Features.Items;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// تعديل المنتج من الموبايل: سعر البيع (بلا سقف، مع سجل تغييرات)، إيقاف/تفعيل صنف،
/// حد الخطر، وإضافة باركود لصنف موجود.
/// </summary>
public static class ItemEditingEndpoints
{
    public static IEndpointRouteBuilder MapItemEditingEndpoints(this IEndpointRouteBuilder app)
    {
        var items = app.MapGroup("/api/items")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items));

        // ١) تغيير سعر البيع — بلا سقف، وكل تغيير بيتسجل
        items.MapPost("/{id:guid}/price", async (
            Guid id,
            ChangeItemPriceRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ChangeItemSellingPriceCommand(id, body.NewPrice, body.Reason), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // ٢) سجل تغييرات الأسعار لصنف
        items.MapGet("/{id:guid}/price-history", async (
            Guid id,
            int? limit,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListItemPriceChangesQuery(id, limit ?? 50), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // ٣) إيقاف/تفعيل صنف
        items.MapPost("/{id:guid}/active", async (
            Guid id,
            SetItemActiveRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new SetItemActiveCommand(id, body.IsActive), ct);
            return result.IsSuccess
                ? Results.Ok(new { itemId = id, isActive = result.Value })
                : ApiResponses.Failure(result.Error);
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.DeactivateItems));

        // ٤) حد الخطر في مخزن
        items.MapPost("/{id:guid}/danger-level", async (
            Guid id,
            SetItemDangerLevelRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new SetItemDangerQuantityCommand(id, body.WarehouseId, body.DangerQuantity), ct);

            return result.IsSuccess
                ? Results.Ok(new { itemId = id, warehouseId = body.WarehouseId, dangerQuantity = result.Value })
                : ApiResponses.Failure(result.Error);
        });

        // ٥) إضافة باركود لصنف موجود
        items.MapPost("/{id:guid}/barcodes", async (
            Guid id,
            AddItemBarcodeRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new AddItemBarcodeCommand(id, body.Barcode, body.Description), ct);
            return result.IsSuccess
                ? Results.Ok(new { itemId = id, barcodeId = result.Value })
                : ApiResponses.Failure(result.Error);
        });

        // ٦) سعر الجملة لوحدة صنف (سعرين: تجزئة وجملة)
        items.MapPost("/units/{unitId:guid}/wholesale-price", async (
            Guid unitId,
            SetWholesalePriceRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new SetItemUnitWholesalePriceCommand(unitId, body.WholesalePrice), ct);
            return result.IsSuccess
                ? Results.Ok(new { itemUnitId = unitId, wholesalePrice = result.Value })
                : ApiResponses.Failure(result.Error);
        });

        // ٧) سعرين الوحدة مع بعض — شاشة البيع بتختار حسب نوع العميل
        items.MapGet("/units/{unitId:guid}/prices", async (
            Guid unitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetItemUnitPricesQuery(unitId), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }
}

/// <summary>تغيير سعر البيع من الموبايل.</summary>
public sealed record ChangeItemPriceRequest(decimal NewPrice, string? Reason = null);

/// <summary>إيقاف/تفعيل صنف.</summary>
public sealed record SetItemActiveRequest(bool IsActive);

/// <summary>حد الخطر لصنف في مخزن.</summary>
public sealed record SetItemDangerLevelRequest(Guid WarehouseId, decimal DangerQuantity);

/// <summary>باركود جديد لصنف موجود.</summary>
public sealed record AddItemBarcodeRequest(string Barcode, string? Description = null);

/// <summary>سعر الجملة لوحدة صنف — null معناه الجملة بترجع للتجزئة.</summary>
public sealed record SetWholesalePriceRequest(decimal? WholesalePrice);
