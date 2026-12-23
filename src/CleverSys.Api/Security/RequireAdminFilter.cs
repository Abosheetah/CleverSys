using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بيمنع أي نقطة على غير الأدمن.
///
/// قاعدة الموبايل: المديونيات وكشف العميل وسند القبض ومسح بيعة — للأدمن بس.
/// الفلتر ده بيتحط على النقطة نفسها، فالحماية على السيرفر مش في التطبيق بس.
/// </summary>
public sealed class RequireAdminFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (!currentUser.IsAuthenticated || currentUser.Role != UserRole.Admin)
        {
            return Results.Json(
                new ApiError("العملية دي متاحة للأدمن بس."),
                statusCode: StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
