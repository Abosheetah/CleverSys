using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Users;

/// <summary>
/// تحديث صلاحيات الموظف فقط (بدون تغيير الاسم/الدور/الحالة) — يستخدم من صفحة إدارة الصلاحيات.
/// </summary>
public sealed record UpdateUserPermissionsCommand(
    Guid UserId,
    SystemPermission PermissionFlags)
    : IRequest<Result<UserDto>>;

public sealed class UpdateUserPermissionsCommandHandler(
    IRepository<User> users,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateUserPermissionsCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(UpdateUserPermissionsCommand request, CancellationToken ct)
    {
        var user = await users.Query().FirstOrDefaultAsync(u => u.Id == request.UserId && !u.IsDeleted, ct);
        if (user is null)
        {
            return Result<UserDto>.Failure("الموظف غير موجود.");
        }

        user.UpdatePermissions(request.PermissionFlags);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<UserDto>.Success(ListUsersQueryHandler.ToDto(user));
    }
}