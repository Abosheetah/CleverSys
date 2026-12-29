using CleverSys.Api.Security;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Suppliers;
using CleverSys.Application.Features.Treasury;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// شاشات المالك على الموبايل: الموردون وأرصدتهم، كشف حساب المورد، والخزنة وحركة النقدية.
/// كلها بتقرأ من نفس استعلامات البرنامج — مفيش نسخة تانية من الأرقام ولا حساب تاني.
/// </summary>
public static class SupplierEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<ApiAuthFilter>();

        // ١) الموردون وأرصدتهم — «أنا دافع للمورد ده كام»
        // (المسار /api/suppliers محجوز لقوائم اختيار السندات، فالقايمة الكاملة هنا باسم واضح.)
        api.MapGet("/suppliers/balances", async (string? q, int? page, int? pageSize, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(
                    mediator,
                    new ListSuppliersQuery(q, Math.Max(1, page ?? 1), ClampPageSize(pageSize)),
                    ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Suppliers));

        // ٢) كشف حساب مورد — حركات ومدين/دائن ورصيد جاري
        api.MapGet("/suppliers/{id:guid}/statement", async (
            Guid id,
            DateTime? from,
            DateTime? to,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                var statement = await mediator.Send(
                    new GetSupplierStatementQuery { Request = new SupplierStatementRequest(id, from, to) },
                    ct);

                return Results.Ok(statement);
            }
            catch (Exception ex)
            {
                // الاستعلام بيرمي استثناء لو المورد مش موجود — الموبايل محتاج رسالة مش 500.
                return ApiResponses.Failure(ex.Message);
            }
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Suppliers));

        // ٣) الخزنة وحركة النقدية — «معايا كام في الدرج دلوقتي»
        api.MapGet("/treasury", async (DateTime? from, DateTime? to, IMediator mediator, CancellationToken ct) =>
                await ApiResponses.SendAsync(mediator, new GetTreasuryReportQuery(null, from, to), ct))
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Reports));

        return app;
    }

    private static int ClampPageSize(int? pageSize) => Math.Clamp(pageSize ?? 50, 1, MaxPageSize);
}
