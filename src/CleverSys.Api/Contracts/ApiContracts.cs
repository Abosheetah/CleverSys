namespace CleverSys.Api.Contracts;

/// <summary>معلومات الإصدار — بتظهر في /api/health و /.</summary>
public static class ApiInfo
{
    public static string Version =>
        typeof(ApiInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
}

/// <summary>شكل رسالة الخطأ الموحد لكل النقاط.</summary>
public sealed record ApiError(string Error, string? Detail = null);

public sealed record LoginRequest(string? Username, string? Password);

public sealed record ApiUserDto(Guid Id, string Username, string DisplayName, string Role, long PermissionFlags);

public sealed record LoginResponse(string Token, DateTime ExpiresAtUtc, ApiUserDto User);

public sealed record HealthResponse(string Status, string Database, DateTime ServerTimeUtc, string Version, string? Detail = null);
