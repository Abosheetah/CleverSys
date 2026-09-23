using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;

namespace CleverSys.Infrastructure.Services;

public sealed class SessionCurrentUser : ICurrentUser
{
    public Guid? UserId { get; private set; }
    public string? Username { get; private set; }
    public UserRole? Role { get; private set; }
    public long PermissionFlags { get; private set; }
    public bool IsAuthenticated => UserId.HasValue;
    public bool HasPermission(SystemPermission permission) =>
        IsAuthenticated
        && Role.HasValue
        && SystemPermissionPolicy.HasPermission(Role.Value, PermissionFlags, permission);

    public void SetSession(Guid? userId, string? username, UserRole? role = null, long permissionFlags = 0)
    {
        UserId = userId;
        Username = username;
        Role = role;
        PermissionFlags = permissionFlags;
    }

    public void Clear()
    {
        UserId = null;
        Username = null;
        Role = null;
        PermissionFlags = 0;
    }
}