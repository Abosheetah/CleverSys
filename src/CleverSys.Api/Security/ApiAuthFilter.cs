using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بيتأكد من التوكن قبل كل نقطة بيانات، وبيحط جلسة المستخدم في ICurrentUser
/// عشان استعلامات الطبقة اللي فوق تشتغل زي ما هي.
/// التطبيق ده للأدمن والمدير بس — الكاشير والمندوب ليهم نسخة تانية بعدين.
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

        if (principal.Role is not (UserRole.Admin or UserRole.Manager))
        {
            return Results.Json(
                new ApiError("التطبيق ده لصاحب المحل والمدير بس."),
                statusCode: StatusCodes.Status403Forbidden);
        }

        var currentUser = services.GetRequiredService<ICurrentUser>();
        currentUser.SetSession(principal.UserId, principal.Username, principal.Role, principal.PermissionFlags);

        return await next(context);
    }
}
