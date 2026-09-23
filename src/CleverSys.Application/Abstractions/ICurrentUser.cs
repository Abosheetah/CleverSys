using CleverSys.Domain.Enums;

namespace CleverSys.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Username { get; }
    UserRole? Role { get; }
    long PermissionFlags { get; }
    bool IsAuthenticated { get; }
    bool HasPermission(SystemPermission permission);

    void SetSession(Guid? userId, string? username, UserRole? role = null, long permissionFlags = 0);
    void Clear();
}