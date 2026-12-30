using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// تسجيل جهاز الموبايل لاستقبال إشعارات Push: التطبيق بيسجل التوكن بعد الدخول،
/// وبيشيله عند الخروج.
/// </summary>
public static class DeviceEndpoints
{
    public static IEndpointRouteBuilder MapDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        var devices = app.MapGroup("/api/devices")
            .AddEndpointFilter<ApiAuthFilter>();

        // تسجيل/تحديث توكن الجهاز للمستخدم الحالي.
        devices.MapPost("/token", async (
            DeviceTokenRequest body,
            ICurrentUser user,
            IRepository<DeviceToken> tokens,
            IUnitOfWork unitOfWork,
            CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            if (string.IsNullOrWhiteSpace(body.Token) || body.Token.Trim().Length < 20)
            {
                return ApiResponses.Failure("توكن الجهاز غير صالح.");
            }

            var tokenValue = body.Token.Trim();
            var existing = await tokens.Query()
                .FirstOrDefaultAsync(t => t.Token == tokenValue, ct);

            if (existing is null)
            {
                tokens.Add(DeviceToken.Create(userId, tokenValue, body.Platform));
            }
            else if (existing.UserId == userId)
            {
                existing.TouchDevice(body.Platform);
            }
            else
            {
                // التوكن اتنقل لحساب تاني على نفس الجهاز — يتربط بالمستخدم الحالي.
                existing.Deactivate();
                tokens.Add(DeviceToken.Create(userId, tokenValue, body.Platform));
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Results.Ok(new { ok = true });
        });

        // إلغاء تسجيل الجهاز (خروج من الحساب أو إيقاف الإشعارات).
        devices.MapDelete("/token", async (
            string? token,
            ICurrentUser user,
            IRepository<DeviceToken> tokens,
            IUnitOfWork unitOfWork,
            CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                return ApiResponses.Failure("توكن الجهاز مطلوب.");
            }

            var value = token.Trim();
            var existing = await tokens.Query()
                .FirstOrDefaultAsync(t => t.Token == value && t.UserId == userId, ct);

            if (existing is not null)
            {
                existing.Deactivate();
                await unitOfWork.SaveChangesAsync(ct);
            }

            return Results.Ok(new { ok = true });
        });

        return app;
    }
}

/// <summary>طلب تسجيل توكن جهاز.</summary>
public sealed record DeviceTokenRequest(string Token, string? Platform);
