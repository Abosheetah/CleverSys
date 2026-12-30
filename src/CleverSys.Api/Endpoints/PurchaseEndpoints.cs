using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Features.Purchases;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// استلام مشتريات من الموبايل: البضاعة بتوصل غير اللي اتطلب، فالكاشير بيعدّل
/// الكميات والأسعار قبل الحفظ — والسيرفر بيعمل فاتورة شراء بنفس أمر البرنامج.
/// </summary>
public static class PurchaseEndpoints
{
    public static IEndpointRouteBuilder MapPurchaseEndpoints(this IEndpointRouteBuilder app)
    {
        var purchases = app.MapGroup("/api/purchases")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Purchases));

        // آخر فواتير الشراء — للمتابعة ومراجعة اللي وصل.
        purchases.MapGet("/", async (
            Guid? supplierId,
            int? take,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var pageSize = take is > 0 and <= 100 ? take.Value : 20;
            var result = await mediator.Send(
                new ListPurchaseInvoicesQuery(SupplierId: supplierId, PageSize: pageSize),
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Items
                .Select(i => new ApiPurchaseInvoiceDto(
                    i.Id,
                    i.Number,
                    i.InvoiceDate,
                    i.SupplierName ?? string.Empty,
                    i.WarehouseName ?? string.Empty,
                    i.PaymentType.ToString(),
                    i.Total,
                    i.PaidAmount,
                    i.RemainingAmount,
                    []))
                .ToList());
        });

        // استلام مشتريات: الكميات والأسعار اللي وصلت فعلاً.
        purchases.MapPost("/receive", async (
            ApiPurchaseReceiveRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (body.Items is null || body.Items.Count == 0)
            {
                return ApiResponses.Failure("أضف صنف واحد على الأقل وصل من المورد.");
            }

            if (body.Items.Any(i => i.Quantity <= 0m))
            {
                return ApiResponses.Failure("الكمية المستلمة لازم تكون أكبر من صفر.");
            }

            if (body.Items.Any(i => i.UnitCost < 0m))
            {
                return ApiResponses.Failure("سعر الشراء لا يمكن يكون بالسالب.");
            }

            var paymentType = PurchaseReceiveIntake.ParsePaymentType(body.PaymentType);

            var result = await mediator.Send(
                new CreatePurchaseInvoiceCommand(
                    body.InvoiceDate ?? DateTime.Now,
                    body.SupplierId,
                    body.WarehouseId,
                    paymentType,
                    CreatedByUserId: null,
                    body.PaidAmount,
                    body.Notes,
                    body.Items
                        .Select(i => new PurchaseLineRequest(
                            i.ItemId,
                            i.ItemUnitId,
                            i.Quantity,
                            i.UnitCost,
                            i.DiscountAmount))
                        .ToList()),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(PurchaseApiMapper.ToApi(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }
}
