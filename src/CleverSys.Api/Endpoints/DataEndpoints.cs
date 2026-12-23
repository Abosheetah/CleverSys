using CleverSys.Api.Security;
using CleverSys.Application.Features.Mobile;
using CleverSys.Application.Features.Reports;
using MediatR;

namespace CleverSys.Api.Endpoints;

public static class DataEndpoints
{
    public static IEndpointRouteBuilder MapDataEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<ApiAuthFilter>();

        // ١) النهاردة — نفس أرقام لوحة التحكم في البرنامج
        api.MapGet("/dashboard", async (IMediator mediator, CancellationToken ct) =>
            await ApiResponses.SendAsync(mediator, new GetDashboardQuery(), ct));

        // ٢) قرب يخلص — الأصناف اللي كميتها صفر أو تحت حد الخطر
        api.MapGet("/items/low-stock", async (int? limit, IMediator mediator, CancellationToken ct) =>
            await ApiResponses.SendAsync(mediator, new GetLowStockItemsQuery(limit ?? 50), ct));

        // ٣) الأكثر رواجًا
        api.MapGet("/items/top-selling", async (int? days, int? limit, IMediator mediator, CancellationToken ct) =>
            await ApiResponses.SendAsync(mediator, new GetTopSellingItemsQuery(days ?? 30, limit ?? 10), ct));

        // ٤) مديونيات العملاء
        // مديونيات العملاء — للأدمن بس (قاعدة التطبيق: غير الأدمن مايشوفش مديونيات)
        api.MapGet("/customers/debts", async (int? limit, decimal? minBalance, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetCustomerDebtsQuery(limit ?? 100, minBalance ?? 0.01m), ct))
            .AddEndpointFilter<RequireAdminFilter>();

        // ٥) تفاصيل عميل
        // كشف حساب العميل — للأدمن بس
        api.MapGet("/customers/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendOrNotFoundAsync(mediator, new GetCustomerSummaryQuery(id), ct))
            .AddEndpointFilter<RequireAdminFilter>();

        // ٦) تفاصيل صنف
        api.MapGet("/items/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
            await ApiResponses.SendOrNotFoundAsync(mediator, new GetItemDetailsQuery(id), ct));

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
        });

        return app;
    }
}
