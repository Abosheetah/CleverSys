using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.Users;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

public static class AuthEndpoints
{
    /// <summary>عدد الأجهزة المسموح لكل موظف لو الإعداد مش مضبوط.</summary>
    private const int DefaultMaxDevices = 2;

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

            // جلسة الجهاز: نفس الجهاز لو دخل تاني بنقفل جلسته القديمة بدل ما يستهلك حد الأجهزة،
            // وجهاز جديد بيتحسب على حد الأجهزة المسموح للموظف.
            var maxDevices = http.RequestServices
                .GetRequiredService<IConfiguration>()
                .GetValue<int?>("CleverSysApi:MaxDevicesPerUser") ?? DefaultMaxDevices;
            if (maxDevices <= 0)
            {
                maxDevices = DefaultMaxDevices;
            }

            var deviceId = (body.DeviceId ?? string.Empty).Trim();
            var activeSessions = await db.MobileSessions
                .Where(s => s.UserId == session.Id && !s.IsDeleted && s.RevokedAtUtc == null)
                .ToListAsync(ct);

            if (deviceId.Length > 0)
            {
                foreach (var previous in activeSessions.Where(s =>
                             string.Equals(s.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase)))
                {
                    previous.Revoke("login");
                }

                activeSessions = activeSessions
                    .Where(s => !string.Equals(s.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (activeSessions.Count >= maxDevices)
            {
                return ApiResponses.Forbidden(
                    $"الموظف ده داخل من {activeSessions.Count} جهاز، والحد {maxDevices}. "
                    + "اقفل جهاز من شاشة الأجهزة (أو من الإعدادات) وبعدين سجّل الدخول.");
            }

            var mobileSession = MobileSession.Create(session.Id, deviceId, body.DeviceName, body.Platform);
            db.MobileSessions.Add(mobileSession);
            await db.SaveChangesAsync(ct);

            var effective = (long)SystemPermissionPolicy.EffectivePermissions(session.Role, session.PermissionFlags);
            var (token, expiresAt) = tokens.Issue(
                session.Id,
                session.Username,
                session.Role,
                session.PermissionFlags,
                mobileSession.Id);

            return Results.Ok(new LoginResponse(
                token,
                expiresAt,
                new ApiUserDto(
                    session.Id,
                    session.Username,
                    session.DisplayName,
                    session.Role.ToString(),
                    session.PermissionFlags,
                    effective),
                mobileSession.Id));
        });

        return app;
    }
}
