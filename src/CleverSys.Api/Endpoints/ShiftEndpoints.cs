using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// الوردية من الموبايل: فتح، الحالة، ملخص الإقفال، وإقفال.
/// كل النقاط بتنادي أوامر واستعلامات الورديات اللي في البرنامج —
/// مفيش منطق وردية جديد هنا: قاعدة «وردية واحدة مفتوحة لكل مستخدم» وقاعدة
/// «لا توجد وردية مفتوحة» عند البيع شغالين زي ما هم.
/// </summary>
public static class ShiftEndpoints
{
    public static IEndpointRouteBuilder MapShiftEndpoints(this IEndpointRouteBuilder app)
    {
        var shifts = app.MapGroup("/api/shifts")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Shifts));

        // ١) الوردية المفتوحة للمستخدم الحالي (null لو مفيش)
        shifts.MapGet("/current", async (IMediator mediator, ICurrentUser user, CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            var result = await mediator.Send(new GetOpenShiftQuery(userId), ct);
            if (!result.IsSuccess)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value is null ? null : MapShift(result.Value));
        });

        // ٢) ملخص الإقفال قبل التأكيد: المتوقع، الوارد، الصادر، وحركات الخزنة
        shifts.MapGet("/current/summary", async (IMediator mediator, ICurrentUser user, CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            var open = await mediator.Send(new GetOpenShiftQuery(userId), ct);
            if (!open.IsSuccess)
            {
                return ApiResponses.Failure(open.Error);
            }

            if (open.Value is null)
            {
                return ApiResponses.Failure("لا توجد وردية مفتوحة.");
            }

            var summary = await mediator.Send(new GetShiftCloseSummaryQuery(open.Value.Id), ct);
            if (!summary.IsSuccess || summary.Value is null)
            {
                return ApiResponses.Failure(summary.Error);
            }

            return Results.Ok(MapSummary(summary.Value));
        });

        // ٣) فتح وردية برصيد البداية
        shifts.MapPost("/open", async (
            OpenShiftRequest body,
            IMediator mediator,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            var result = await mediator.Send(new OpenShiftCommand(userId, body.OpeningBalance), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(MapShift(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // ٤) إقفال الوردية المفتوحة للمستخدم الحالي بالنقدية المعدودة
        shifts.MapPost("/close", async (
            CloseShiftRequest body,
            IMediator mediator,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            // الإقفال بيتم على وردية المستخدم نفسه بس — مش وردية أي حد تاني.
            var open = await mediator.Send(new GetOpenShiftQuery(userId), ct);
            if (!open.IsSuccess)
            {
                return ApiResponses.Failure(open.Error);
            }

            if (open.Value is null)
            {
                return ApiResponses.Failure("لا توجد وردية مفتوحة.");
            }

            var result = await mediator.Send(
                new CloseShiftCommand(open.Value.Id, body.CountedCash, body.Notes, body.DifferenceReason),
                ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(MapShift(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // ٤ب) إقفال إجباري: صاحب المحل/المدير يقفل وردية أي موظف (سبب الفرق إلزامي لو فيه فرق)
        shifts.MapPost("/{id:guid}/force-close", async (
            Guid id,
            CloseShiftRequest body,
            IMediator mediator,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            if (user.Role is not (UserRole.Admin or UserRole.Manager))
            {
                return ApiResponses.Forbidden("الإقفال الإجباري لصاحب المحل أو المدير بس.");
            }

            var result = await mediator.Send(
                new CloseShiftCommand(id, body.CountedCash, body.Notes, body.DifferenceReason),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(MapShift(result.Value))
                : ApiResponses.Failure(result.Error);
        });

        // ٤ج) مستند تسليم الوردية — نفس الأرقام اللي الموظف بيسلّم عليها الدرج
        shifts.MapGet("/{id:guid}/handover", async (
            Guid id,
            IMediator mediator,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetShiftHandoverQuery(id), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            // صاحب الوردية أو صاحب المحل/المدير بس — مش أي حد داخل.
            var isOwner = user.UserId == result.Value.UserId;
            var canManage = user.Role is UserRole.Admin or UserRole.Manager;
            if (!isOwner && !canManage)
            {
                return ApiResponses.Forbidden("مستند تسليم الوردية لصاحبها أو لصاحب المحل.");
            }

            return Results.Ok(result.Value);
        });

        // ٤د) تنبيه الوردية المنسية — الورديات اللي عدّت حد الساعات ولسه مفتوحة
        // (بنسيبها مفتوحة زي ما هي: مفيش إقفال تلقائي — صاحب المحل بيقرر).
        shifts.MapGet("/stale", async (
            IMediator mediator,
            ICurrentUser user,
            CancellationToken ct,
            double hours = 14) =>
        {
            if (user.Role is not (UserRole.Admin or UserRole.Manager))
            {
                return ApiResponses.Forbidden("تنبيه الوردية المنسية لصاحب المحل والمدير بس.");
            }

            var result = await mediator.Send(new ListStaleShiftsQuery(hours), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value
                .Select(s => new ApiStaleShiftDto(s.ShiftId, s.UserId, s.CashierName, s.OpenedAt, s.HoursOpen))
                .ToList());
        });

        // ٥) الورديات المفتوحة كلها — لصاحب المحل والمدير بس، عشان يختار يبيع على وردية مين
        shifts.MapGet("/open", async (IMediator mediator, ICurrentUser user, CancellationToken ct) =>
        {
            if (user.Role is not (UserRole.Admin or UserRole.Manager))
            {
                return ApiResponses.Forbidden("الورديات المفتوحة لصاحب المحل والمدير بس.");
            }

            var result = await mediator.Send(new ListOpenShiftsQuery(), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Select(MapShift).ToList());
        });

        // ٦) الوردية المفتوحة على النظام — أي مستخدم داخل يقدر يسأل عنها (بوابة التطبيق).
        // المرجع هو الوردية المفتوحة في قاعدة بيانات البرنامج، مش وردية اللي داخل.
        app.MapGet("/api/shifts/active", async (IMediator mediator, ICurrentUser user, CancellationToken ct) =>
        {
            if (user.UserId is null)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            var result = await mediator.Send(new ListOpenShiftsQuery(), ct);
            if (!result.IsSuccess)
            {
                return ApiResponses.Failure(result.Error);
            }

            var open = result.Value?.OrderBy(s => s.OpenedAt).FirstOrDefault();
            return Results.Ok(open is null ? null : MapShift(open));
        }).AddEndpointFilter<ApiAuthFilter>();

        return app;
    }

    private static ApiShiftDto MapShift(ShiftDto shift) => new(
        shift.Id,
        shift.UserId,
        shift.CashierName,
        shift.OpenedAt,
        shift.OpeningBalance,
        shift.ClosedAt,
        shift.ExpectedCash,
        shift.CountedCash,
        shift.Difference,
        shift.Status == ShiftStatus.Open ? "open" : "closed",
        shift.Status == ShiftStatus.Open ? "مفتوحة" : "مقفولة",
        shift.Notes);

    private static ApiShiftCloseSummary MapSummary(ShiftCloseSummaryDto summary) => new(
        summary.ShiftId,
        summary.CashierName,
        summary.OpenedAt,
        summary.OpeningBalance,
        summary.ExpectedCash,
        summary.InTotal,
        summary.OutTotal,
        summary.Rows
            .Select(r => new ApiShiftMovement(r.PostingDate, r.Reference, r.Description, r.InAmount, r.OutAmount, r.RunningBalance))
            .ToList());
}


