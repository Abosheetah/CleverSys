using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Features.Auth;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (
            LoginRequest body,
            IMediator mediator,
            ApiTokenService tokens,
            LoginThrottle throttle,
            HttpContext http,
            CancellationToken ct) =>
        {
            var username = body.Username?.Trim() ?? string.Empty;
            var password = body.Password ?? string.Empty;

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
            if (session.Role is not (UserRole.Admin or UserRole.Manager))
            {
                return ApiResponses.Forbidden("التطبيق ده لصاحب المحل والمدير بس.");
            }

            throttle.Reset(throttleKey);

            var (token, expiresAt) = tokens.Issue(session.Id, session.Username, session.Role, session.PermissionFlags);
            return Results.Ok(new LoginResponse(
                token,
                expiresAt,
                new ApiUserDto(session.Id, session.Username, session.DisplayName, session.Role.ToString(), session.PermissionFlags)));
        });

        return app;
    }
}
