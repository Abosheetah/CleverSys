using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// نقاط الموبايل اللي محتاجة قراءة حالة الوردية وكتابة سند قبض.
///
/// قاعدة الوردية: غير الأدمن ميقدرش يشتغل من التطبيق إلا لو عنده وردية مفتوحة في النظام،
/// والأدمن مستثنى. القاعدة دي متطبّقة هنا على السيرفر كمان، مش في التطبيق بس.
/// </summary>
public static class MobileShiftEndpoints
{
    public static IEndpointRouteBuilder MapMobileShiftEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<ApiAuthFilter>();

        // ١) حالة الوردية — التطبيق بيستخدمها كبوابة فتح بعد تسجيل الدخول
        api.MapGet("/shifts/current", async (
            IMediator mediator,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsAuthenticated || currentUser.UserId is not Guid userId)
            {
                return ApiResponses.Unauthorized("الجلسة غير صالحة — سجّل الدخول من جديد.");
            }

            var openResult = await mediator.Send(new GetOpenShiftsQuery(), ct);
            if (!openResult.IsSuccess)
            {
                return ApiResponses.Failure(openResult.Error);
            }

            var open = openResult.Value ?? Array.Empty<ShiftDto>();
            var mine = open.FirstOrDefault(s => s.UserId == userId);
            var isAdmin = currentUser.Role == UserRole.Admin;

            return Results.Ok(new
            {
                isAdmin,
                hasOwnShift = mine is not null,
                canUseApp = isAdmin || mine is not null,
                ownShift = mine is null
                    ? null
                    : new
                    {
                        shiftId = mine.Id,
                        openedAt = mine.OpenedAt,
                        openingBalance = mine.OpeningBalance,
                    },
                openShiftCount = open.Count,
                openShifts = open.Select(s => new
                {
                    shiftId = s.Id,
                    cashierName = s.CashierName,
                    openedAt = s.OpenedAt,
                    isMine = s.UserId == userId,
                }),
            });
        });

        // ٢) سند قبض من داخل صفحة العميل في التطبيق.
        // بيمر على نفس أمر الديسكتوب (CreateCustomerPaymentCommand)، فكل التحقق
        // والصلاحيات والقيد المحاسبي بيحصلوا على السيرفر زي ما هما.
        api.MapPost("/customers/{id:guid}/payments", async (
            Guid id,
            PaymentRequest body,
            IMediator mediator,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsAuthenticated || currentUser.UserId is not Guid userId)
            {
                return ApiResponses.Unauthorized("الجلسة غير صالحة — سجّل الدخول من جديد.");
            }

            if (body.Amount <= 0)
            {
                return ApiResponses.Failure("المبلغ لازم يكون أكبر من صفر.");
            }

            var isAdmin = currentUser.Role == UserRole.Admin;

            // وردية المستخدم بتتحدد على السيرفر، مش من اللي بيجي في الطلب
            var ownShift = await mediator.Send(new GetOpenShiftQuery(userId), ct);
            if (!isAdmin && ownShift.Value is null)
            {
                return ApiResponses.Forbidden("مفيش وردية مفتوحة باسمك — افتح وردية من البرنامج الأول.");
            }

            var command = new CreateCustomerPaymentCommand(
                id,
                body.PaymentDate?.ToLocalTime().DateTime ?? DateTime.Now,
                body.Amount,
                body.Method,
                CustomerPaymentAllocationMode.OnAccount,
                CashierShiftId: ownShift.Value?.Id,
                Notes: body.Notes);

            return await ApiResponses.SendAsync(mediator, command, ct);
        });

        return app;
    }

    /// <summary>جسم طلب سند القبض الجاي من التطبيق.</summary>
    public sealed record PaymentRequest(
        decimal Amount,
        PaymentMethod Method = PaymentMethod.Cash,
        DateTimeOffset? PaymentDate = null,
        string? Notes = null);
}
