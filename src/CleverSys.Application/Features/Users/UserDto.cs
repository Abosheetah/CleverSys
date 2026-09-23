using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Users;

public sealed record UserDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role,
    SystemPermission PermissionFlags,
    bool IsActive,
    DateTime? CreatedAt);