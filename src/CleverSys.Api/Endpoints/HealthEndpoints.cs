using CleverSys.Api.Contracts;
using CleverSys.Infrastructure.Persistence;

namespace CleverSys.Api.Endpoints;

public static class HealthEndpoints
{
    /// <summary>
    /// فحص الاتصال — التطبيق بيستخدمه قبل شاشة الدخول عشان يقول
    /// «السيرفر مش متاح» بدل ما يفشل الدخول بغموض. مفتوح بدون توكن ومفيهوش بيانات.
    /// </summary>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", async (AppDbContext db, ILogger<AppDbContext> logger, CancellationToken ct) =>
        {
            var connected = false;
            string? detail = null;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));

            try
            {
                connected = await db.Database.CanConnectAsync(timeout.Token);
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                logger.LogWarning(ex, "health-check-failed");
            }

            return Results.Ok(new HealthResponse(
                connected ? "ok" : "degraded",
                connected ? "ok" : "error",
                DateTime.UtcNow,
                ApiInfo.Version,
                detail));
        });

        return app;
    }
}
