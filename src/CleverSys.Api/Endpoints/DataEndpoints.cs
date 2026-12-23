using CleverSys.Api.Security;
using CleverSys.Application.Features.Mobile;
using CleverSys.Application.Features.Reports;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

public static class DataEndpoints
{
    public static IEndpointRouteBuilder MapDataEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<ApiAuthFilter>();

        // كل نقطة بتعلن صلاحيتها. الصلاحية بتتقرأ من نفس سياسة صلاحيات البرنامج،
        // فالكاشير بياخد اللي ليه واللي مش ليه بياخد 403 برسالة مفهومة.
        // ولا نقطة هنا بترجّع تكلفة أو هامش — دي للأدمن بس في البرنامج نفسه.

        // ١) النهاردة — أرقام مبيعات ومصاريف الشهر: تقارير
        api.MapGet("/dashboard", async (IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetDashboardQuery(), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Reports));

        // ٢) قرب يخلص — أصناف ومخزون
        api.MapGet("/items/low-stock", async (int? limit, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetLowStockItemsQuery(limit ?? 50), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items));

        // ٣) الأكثر رواجًا — تقرير
        api.MapGet("/items/top-selling", async (int? days, int? limit, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetTopSellingItemsQuery(days ?? 30, limit ?? 10), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Reports));

        // ٤) مديونيات العملاء — كشف حساب
        api.MapGet("/customers/debts", async (int? limit, decimal? minBalance, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetCustomerDebtsQuery(limit ?? 100, minBalance ?? 0.01m), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.CustomerLedger));

        // ٥) تفاصيل عميل — كشف حساب
        api.MapGet("/customers/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendOrNotFoundAsync(mediator, new GetCustomerSummaryQuery(id), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.CustomerLedger));

        // ٦) تفاصيل صنف — السعر والرصيد (بدون تكلفة أو هامش)
        api.MapGet("/items/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendOrNotFoundAsync(mediator, new GetItemDetailsQuery(id), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items));

        // ٧) المزامنة — الأصناف والعملاء اللي اتغيروا بعد وقت معين (أوفلاين)
        api.MapGet("/sync/pull", async (string? since, int? limit, IMediator mediator, CancellationToken ct) =>
        {
            DateTime? sinceUtc = null;
            if (!string.IsNullOrWhiteSpace(since))
            {
                if (!DateTimeOffset.TryParse(since, out var parsed))
                {
                    return ApiResponses.Failure("صيغة وقت المزامنة غير صحيحة. استخدم ISO 8601 مثل 2026-12-20T00:00:00Z.");
                }

                sinceUtc = parsed.UtcDateTime;
            }

            return await ApiResponses.SendAsync(mediator, new GetMobileSyncSnapshotQuery(sinceUtc, limit ?? 300), ct);
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Items));

        return app;
    }
}
