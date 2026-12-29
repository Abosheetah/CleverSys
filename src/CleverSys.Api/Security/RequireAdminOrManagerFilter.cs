using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بوابة الأدوار: مسارات السندات لصاحب المحل والمدير بس.
/// الكاشير بيدخل التطبيق بصلاحياته، وصلاحياته الافتراضية فيها سندات القبض والصرف،
/// فالحاجز هنا لازم يكون على الدور نفسه مش على الصلاحية لوحدها.
/// لازم يتحط بعد ApiAuthFilter عشان الجلسة تكون متظبطة.
/// </summary>
public sealed class RequireAdminOrManagerFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var user = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();

        if (user.Role is not (UserRole.Admin or UserRole.Manager))
        {
            return Results.Json(
                new ApiError("السندات متاحة لصاحب المحل والمدير بس."),
                statusCode: StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
