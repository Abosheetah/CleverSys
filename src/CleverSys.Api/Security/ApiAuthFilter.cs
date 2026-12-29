using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Api.Security;

/// <summary>
/// بيتأكد من التوكن قبل كل نقطة بيانات، وبيحط جلسة المستخدم في ICurrentUser
/// عشان الاستعلامات والأوامر تشتغل زي ما هي.
/// الدور نفسه مش بيتتحكم هنا: كل نقطة بتعلن الصلاحية اللي بتحتاجها
/// (<see cref="RequirePermissionFilter"/>)، والكاشير بيدخل بصلاحياته هو.
///
/// بعد الموجة الأولى القاعدة بقت: التوكن سليم + الجلسة مش ملغاة + المستخدم نشط،
/// والصلاحيات بتتقرأ من قاعدة البيانات في كل طلب — فوقف موظف أو سحب صلاحية
/// بيسري في الطلب اللي بعده من غير ما نستنى انتهاء صلاحية التوكن.
/// </summary>
public sealed class ApiAuthFilter : IEndpointFilter
{
    /// <summary>أقل مدة بين تحديث «آخر ظهور» للجهاز — من غيرها كل طلب بيكتب في القاعدة.</summary>
    private static readonly TimeSpan LastSeenInterval = TimeSpan.FromMinutes(5);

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

        var db = services.GetRequiredService<AppDbContext>();
        var ct = context.HttpContext.RequestAborted;
        var now = DateTime.UtcNow;

        var session = await db.MobileSessions
            .FirstOrDefaultAsync(s => s.Id == principal.SessionId && !s.IsDeleted, ct);

        if (session is null || session.IsRevoked)
        {
            return Results.Json(
                new ApiError("الجهاز ده اتقفل من إدارة المحل — سجّل الدخول من جديد أو كلّم صاحب المحل."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == principal.UserId && !u.IsDeleted, ct);

        if (user is null || !user.IsActive)
        {
            return Results.Json(
                new ApiError("حسابك موقوف على النظام — كلّم صاحب المحل."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (now - session.LastSeenAtUtc >= LastSeenInterval)
        {
            session.MarkSeen(now);
            await db.SaveChangesAsync(ct);
        }

        // الصلاحيات والدور من القاعدة مش من التوكن: أي تغيير بيسري فورًا.
        var currentUser = services.GetRequiredService<ICurrentUser>();
        currentUser.SetSession(user.Id, user.Username, user.Role, user.PermissionFlags);

        return await next(context);
    }
}
