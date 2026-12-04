using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Users;

public sealed record CreateUserCommand(
    string Username,
    string DisplayName,
    string Password,
    UserRole Role,
    SystemPermission PermissionFlags,
    bool IsActive)
    : IRequest<Result<UserDto>>;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("اسم المستخدم مطلوب.");
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("الاسم الظاهر مطلوب.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.")
            .MinimumLength(4).WithMessage("كلمة المرور لا تقل عن 4 أحرف.");
    }
}

public sealed class CreateUserCommandHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(CreateUserCommand request, CancellationToken ct)
    {
        // إنشاء الموظفين وإدارة صلاحياتهم متاح للأدمن فقط.
        if (!currentUser.IsAuthenticated || currentUser.Role != UserRole.Admin)
        {
            return Result<UserDto>.Failure("إنشاء الموظفين متاح للأدمن فقط.");
        }

        var username = request.Username.Trim();
        var exists = await users.Query().AnyAsync(u => u.Username == username && !u.IsDeleted, ct);
        if (exists)
        {
            return Result<UserDto>.Failure("اسم المستخدم مسجّل مسبقاً.");
        }

        var user = User.Create(
            username,
            request.DisplayName.Trim(),
            passwordHasher.Hash(request.Password),
            request.Role,
            request.PermissionFlags);

        if (!request.IsActive)
        {
            user.SetActive(false);
        }

        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<UserDto>.Success(ListUsersQueryHandler.ToDto(user));
    }
}