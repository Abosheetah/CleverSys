using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Stocktakes;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// الجرد الأعمى من الموبايل: العامل بيبدأ جلسة، بيعدّ بالباركود من غير ما يشوف رصيد النظام،
/// وبيسلّمها للمالك — والمالك بس هو اللي بيعتمد الفروق بسبب مكتوب.
/// </summary>
public static class StocktakeEndpoints
{
    public static IEndpointRouteBuilder MapStocktakeEndpoints(this IEndpointRouteBuilder app)
    {
        var stocktakes = app.MapGroup("/api/stock/stocktakes")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.InventoryAdjustments, SystemPermission.Items));

        // قايمة الجلسات — المالك يشوف اللي مستني اعتماد.
        stocktakes.MapGet("/", async (int? take, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListStocktakesQuery(take ?? 30), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value.Select(StocktakeApiMapper.ToApi).ToList())
                : ApiResponses.Failure(result.Error);
        });

        stocktakes.MapGet("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetStocktakeQuery(id), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(StocktakeApiMapper.ToApi(result.Value))
                : ApiResponses.NotFound(result.Error ?? "جلسة الجرد غير موجودة.");
        });

        // بدء جلسة جرد على مخزن.
        stocktakes.MapPost("/", async (
            ApiStocktakeStartRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new StartStocktakeCommand(body.WarehouseId, body.Notes), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(StocktakeApiMapper.ToApi(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // عدّ صنف: بالباركود أو بالمعرف — الكمية اللي العامل شافها.
        stocktakes.MapPost("/{id:guid}/count", async (
            Guid id,
            ApiStocktakeCountRequest body,
            string? barcode,
            IMediator mediator,
            IRepository<Item> items,
            CancellationToken ct) =>
        {
            var itemId = body.ItemId;
            if (itemId == Guid.Empty && !string.IsNullOrWhiteSpace(barcode))
            {
                var code = barcode.Trim();
                var found = await items.Query()
                    .AsNoTracking()
                    .Where(i => !i.IsDeleted && (i.Code == code || i.Barcodes.Any(b => b.Barcode == code)))
                    .Select(i => (Guid?)i.Id)
                    .FirstOrDefaultAsync(ct);

                if (found is null)
                {
                    return ApiResponses.NotFound("مفيش صنف بالباركود ده.");
                }

                itemId = found.Value;
            }

            if (itemId == Guid.Empty)
            {
                return ApiResponses.Failure("حدد الصنف أو امسح الباركود.");
            }

            var result = await mediator.Send(
                new RecordStocktakeCountCommand(id, itemId, body.CountedQuantity),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(StocktakeApiMapper.ToApi(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // تسليم الجلسة للمالك.
        stocktakes.MapPost("/{id:guid}/submit", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new SubmitStocktakeCommand(id), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(StocktakeApiMapper.ToApi(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // اعتماد المالك — السبب إلزامي لو فيه فرق.
        stocktakes.MapPost("/{id:guid}/approve", async (
            Guid id,
            ApiStocktakeApproveRequest? body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ApproveStocktakeCommand(id, body?.Reason), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(StocktakeApiMapper.ToApi(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }
}
