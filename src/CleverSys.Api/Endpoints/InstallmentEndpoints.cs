using CleverSys.Api.Security;
using CleverSys.Application.Features.Installments;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// التقسيط من الموبايل: قايمة الخطط، خطة بكل أقساطها، وتسجيل دفعة قسط.
/// كل ده على نفس استعلامات وأوامر البرنامج — مفيش حساب تاني للأقساط.
/// </summary>
public static class InstallmentEndpoints
{
    public static IEndpointRouteBuilder MapInstallmentEndpoints(this IEndpointRouteBuilder app)
    {
        var plans = app.MapGroup("/api/installments")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Installments));

        // ١) خطط التقسيط — الافتراضي غير المكتملة بس
        plans.MapGet("/plans", async (
            bool? includeCompleted,
            string? q,
            int? page,
            int? pageSize,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new ListInstallmentPlansQuery(
                    includeCompleted ?? false,
                    q,
                    Math.Max(1, page ?? 1),
                    pageSize is null or <= 0 ? 50 : Math.Min(pageSize.Value, 100)),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // ٢) خطة واحدة بكل أقساطها
        plans.MapGet("/plans/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetInstallmentPlanQuery(PlanId: id), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // ٣) تسجيل دفعة قسط
        plans.MapPost("/plans/{id:guid}/payments", async (
            Guid id,
            RecordInstallmentPaymentRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new RecordInstallmentPaymentCommand(
                    id,
                    body.Sequence,
                    decimal.Round(body.Amount, 2),
                    body.PaymentMethod ?? PaymentMethod.Cash,
                    body.Notes),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        // ٤) الأقساط المستحقة في مدى تاريخي — «مين عليه قسط الشهر ده»
        plans.MapGet("/due", async (
            DateTime? from,
            DateTime? to,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var start = (from ?? DateTime.Today).Date;
            var end = (to ?? start.AddDays(30)).Date;

            var result = await mediator.Send(new GetInstallmentDueReportQuery(start, end), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }
}

/// <summary>طلب تسجيل دفعة قسط من الموبايل.</summary>
public sealed record RecordInstallmentPaymentRequest(
    int Sequence,
    decimal Amount,
    PaymentMethod? PaymentMethod = null,
    string? Notes = null);
