using CleverSys.Api.Contracts;
using CleverSys.Application.Abstractions;
using CleverSys.Api.Security;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// أجهزة الموبايل الداخلة على النظام: قايمة الأجهزة، وإقفال جهاز أو كل أجهزة موظف.
/// صاحب المحل/المدير بيشوف الكل ويقفل أي حاجة؛ أي مستخدم تاني بيشوف أجهزته بس ويقفل جهازه.
/// </summary>
public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/sessions").AddEndpointFilter<ApiAuthFilter>();

        // ١) أجهزتي
        api.MapGet("/mine", async (AppDbContext db, ICurrentUser user, HttpContext http, CancellationToken ct) =>
        {
            var current = ResolveSessionId(http);
            var rows = await LoadSessionsAsync(db, ct, user.UserId, current);
            return Results.Ok(rows);
        });

        // ٢) كل الأجهزة الداخلة — صاحب المحل/المدير
        api.MapGet("/", async (AppDbContext db, ICurrentUser user, HttpContext http, CancellationToken ct) =>
        {
            if (user.Role is not (UserRole.Admin or UserRole.Manager))
            {
                return ApiResponses.Forbidden("قايمة أجهزة كل الموظفين لصاحب المحل أو المدير بس.");
            }

            var current = ResolveSessionId(http);
            var rows = await LoadSessionsAsync(db, ct, userId: null, current);
            return Results.Ok(rows);
        }).AddEndpointFilter<RequireAdminOrManagerFilter>();

        // ٣) إقفال جهاز
        api.MapDelete("/{id:guid}", async (Guid id, AppDbContext db, ICurrentUser user, CancellationToken ct) =>
        {
            var session = await db.MobileSessions.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);
            if (session is null)
            {
                return ApiResponses.NotFound("الجهاز مش موجود أو اتقفل قبل كده.");
            }

            var isOwner = user.Role is UserRole.Admin or UserRole.Manager;
            if (!isOwner && session.UserId != user.UserId)
            {
                return ApiResponses.Forbidden("مش من حقك تقفل جهاز موظف تاني.");
            }

            session.Revoke(user.Username);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { revoked = true });
        });

        // ٤) إقفال كل أجهزة موظف — صاحب المحل/المدير
        api.MapDelete("/user/{userId:guid}", async (Guid userId, AppDbContext db, ICurrentUser user, CancellationToken ct) =>
        {
            var sessions = await db.MobileSessions
                .Where(s => s.UserId == userId && !s.IsDeleted && s.RevokedAtUtc == null)
                .ToListAsync(ct);

            foreach (var session in sessions)
            {
                session.Revoke(user.Username);
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { revoked = sessions.Count });
        }).AddEndpointFilter<RequireAdminOrManagerFilter>();

        return app;
    }

    /// <summary>رقم الجلسة الحالية من التوكن — عشان الشاشة تعرف «الجهاز ده».</summary>
    private static Guid? ResolveSessionId(HttpContext http)
    {
        var header = http.Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
        var service = http.RequestServices.GetRequiredService<ApiTokenService>();
        return service.Validate(token)?.SessionId;
    }

    private static async Task<List<MobileSessionDto>> LoadSessionsAsync(
        AppDbContext db,
        CancellationToken ct,
        Guid? userId,
        Guid? currentSessionId)
    {
        var query = db.MobileSessions
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.RevokedAtUtc == null);

        if (userId is { } id)
        {
            query = query.Where(s => s.UserId == id);
        }

        var sessions = await query
            .OrderByDescending(s => s.LastSeenAtUtc)
            .ToListAsync(ct);

        var userIds = sessions.Select(s => s.UserId).Distinct().ToList();
        var users = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        return sessions
            .Select(s => new MobileSessionDto(
                s.Id,
                s.UserId,
                users.TryGetValue(s.UserId, out var name) ? name : string.Empty,
                s.DeviceId,
                s.DeviceName,
                s.Platform,
                s.CreatedAt,
                s.LastSeenAtUtc,
                currentSessionId == s.Id))
            .ToList();
    }
}
