using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Users;

public sealed record UpdateUserCommand(
    Guid Id,
    string DisplayName,
    UserRole Role,
    SystemPermission PermissionFlags,
    bool IsActive,
    string? NewPassword)
    : IRequest<Result<UserDto>>;

public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("الاسم الظاهر مطلوب.");
        RuleFor(x => x.NewPassword)
            .MinimumLength(4).WithMessage("كلمة المرور لا تقل عن 4 أحرف.")
            .When(x => !string.IsNullOrWhiteSpace(x.NewPassword));
    }
}

public sealed class UpdateUserCommandHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(UpdateUserCommand request, CancellationToken ct)
    {
        var user = await users.Query().FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, ct);
        if (user is null)
        {
            return Result<UserDto>.Failure("الموظف غير موجود.");
        }

        user.UpdateDisplayName(request.DisplayName.Trim());
        user.ChangeRole(request.Role);
        user.UpdatePermissions(request.PermissionFlags);
        user.SetActive(request.IsActive);

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            user.SetPasswordHash(passwordHasher.Hash(request.NewPassword));
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<UserDto>.Success(ListUsersQueryHandler.ToDto(user));
    }
}