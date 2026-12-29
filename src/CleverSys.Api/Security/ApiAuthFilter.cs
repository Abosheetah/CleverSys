using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بيتأكد من التوكن قبل كل نقطة بيانات، وبيحط جلسة المستخدم في ICurrentUser
/// عشان الاستعلامات والأوامر تشتغل زي ما هي.
/// الدور نفسه مش بيتحكم هنا: كل نقطة بتعلن الصلاحية اللي بتحتاجها
/// (<see cref="RequirePermissionFilter"/>)، والكاشير بيدخل بصلاحياته هو.
/// </summary>
public sealed class ApiAuthFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var tokens = services.GetRequiredService<ApiTokenService>();

        var header = context.HttpContext.Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header[7..].Trim()
            : string.Empty;

        var principal = tokens.Validate(token);
        if (principal is null)
        {
            return Results.Json(
                new ApiError("الجلسة انتهت أو غير صالحة — سجّل الدخول من جديد."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var currentUser = services.GetRequiredService<ICurrentUser>();
        currentUser.SetSession(principal.UserId, principal.Username, principal.Role, principal.PermissionFlags);

        return await next(context);
    }
}
