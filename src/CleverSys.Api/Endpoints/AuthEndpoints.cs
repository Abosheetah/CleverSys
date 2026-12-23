using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.Users;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // ١) موظفو المحل — شاشة الدخول بتعرض الأسماء والأدوار بس
        // (بدون اسم مستخدم أو أي بيانات تانية) عشان الكاشير يختار اسمه ويدخل رقمه السري.
        app.MapGet("/api/auth/users", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListUsersQuery(), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            var users = result.Value
                .Where(u => u.IsActive)
                .OrderBy(u => u.Role)
                .ThenBy(u => u.DisplayName)
                .Select(u => new ApiLoginUserDto(u.Id, u.DisplayName, u.Role.ToString(), ApiRoles.Label(u.Role)))
                .ToList();

            return Results.Ok(new LoginUsersResponse(users));
        });

        // ٢) الدخول: صاحب المحل باسم المستخدم وكلمة المرور، والكاشير بالموظف المختار ورقمه السري.
        // الاتنين بيمروا على نفس أمر الدخول بتاع البرنامج (LoginCommand) — مفيش تحقق تاني.
        app.MapPost("/api/auth/login", async (
            LoginRequest body,
            IMediator mediator,
            ApiTokenService tokens,
            LoginThrottle throttle,
            AppDbContext db,
            HttpContext http,
            CancellationToken ct) =>
        {
            var username = body.Username?.Trim() ?? string.Empty;
            var password = body.Password ?? string.Empty;

            if (body.UserId is { } selectedUserId)
            {
                var pin = (body.Pin ?? string.Empty).Trim();
                if (pin.Length == 0)
                {
                    return ApiResponses.Failure("اكتب الرقم السري.");
                }

                var selected = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == selectedUserId && !u.IsDeleted, ct);

                if (selected is null || !selected.IsActive)
                {
                    return ApiResponses.Unauthorized("الموظف مش موجود أو موقوف. اطلب من صاحب المحل يراجعه.");
                }

                username = selected.Username;
                password = pin;
            }

            if (username.Length == 0 || password.Length == 0)
            {
                return ApiResponses.Failure("اسم المستخدم وكلمة المرور مطلوبين.");
            }

            var throttleKey = $"{username.ToLowerInvariant()}|{http.Connection.RemoteIpAddress}";
            if (throttle.IsBlocked(throttleKey))
            {
                return ApiResponses.TooManyRequests("محاولات دخول كثيرة. استنى 5 دقايق وجرب تاني.");
            }

            // نفس منطق الدخول بتاع برنامج سطح المكتب — مفيش نسخة تانية من التحقق.
            var result = await mediator.Send(new LoginCommand(username, password), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                throttle.RegisterFailure(throttleKey);
                return ApiResponses.Unauthorized(result.Error ?? "اسم المستخدم أو كلمة المرور غير صحيحة.");
            }

            var session = result.Value;
            throttle.Reset(throttleKey);

            var effective = (long)SystemPermissionPolicy.EffectivePermissions(session.Role, session.PermissionFlags);
            var (token, expiresAt) = tokens.Issue(session.Id, session.Username, session.Role, session.PermissionFlags);

            return Results.Ok(new LoginResponse(
                token,
                expiresAt,
                new ApiUserDto(
                    session.Id,
                    session.Username,
                    session.DisplayName,
                    session.Role.ToString(),
                    session.PermissionFlags,
                    effective)));
        });

        return app;
    }
}
