using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بوابة صلاحية لنقاط الخدمة: كل نقطة تعلن الصلاحية اللي بتحتاجها،
/// والقرار بيتاخد من نفس سياسة صلاحيات البرنامج (SystemPermissionPolicy) —
/// مفيش نسخة تانية من قواعد الصلاحيات هنا.
/// </summary>
public sealed class RequirePermissionFilter : IEndpointFilter
{
    private readonly SystemPermission[] _permissions;

    public RequirePermissionFilter(params SystemPermission[] permissions)
    {
        if (permissions is null || permissions.Length == 0)
        {
            throw new ArgumentException("لازم صلاحية واحدة على الأقل.", nameof(permissions));
        }

        _permissions = permissions;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();

        if (!currentUser.IsAuthenticated)
        {
            return Results.Json(
                new ApiError("سجّل الدخول من جديد."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (!_permissions.Any(currentUser.HasPermission))
        {
            var names = string.Join(" / ", _permissions.Select(ApiPermissionLabels.Of));
            return Results.Json(
                new ApiError($"ليس لديك صلاحية «{names}». اطلب من صاحب المحل يفتحهالك من شاشة الصلاحيات."),
                statusCode: StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}

/// <summary>أسماء عربية للصلاحيات تظهر في رسالة الرفض.</summary>
public static class ApiPermissionLabels
{
    public static string Of(SystemPermission permission) => permission switch
    {
        SystemPermission.QuickSale => "نقطة البيع",
        SystemPermission.Sales => "المبيعات",
        SystemPermission.Shifts => "الورديات",
        SystemPermission.Items => "الأصناف",
        SystemPermission.CustomerLedger => "كشوف حسابات العملاء",
        SystemPermission.Reports => "التقارير",
        _ => permission.ToString(),
    };
}
