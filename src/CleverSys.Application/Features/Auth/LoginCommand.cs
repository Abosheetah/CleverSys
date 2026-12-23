using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Auth;

public sealed record SessionDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role,
    long PermissionFlags);

/// <summary>
/// تسجيل الدخول مستثنى من بوابة الترخيص عمداً: الجهاز الجديد يبدأ غير مفعّل،
/// ولو مُنع الدخول ما بقى للعميل أي سبيل للوصول لشاشة الترخيص وتفعيل النسخة.
/// الاستثناء للدخول فقط — بقية الأوامر تبقى مرفوضة على نسخة غير مفعّلة.
/// </summary>
[LicenseExempt]
public sealed record LoginCommand(string Username, string Password) : IRequest<Result<SessionDto>>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("اسم المستخدم مطلوب.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.");
    }
}

public sealed class LoginCommandHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser)
    : IRequestHandler<LoginCommand, Result<SessionDto>>
{
    public async Task<Result<SessionDto>> Handle(LoginCommand request, CancellationToken ct)
    {
        var user = await users.Query()
            .FirstOrDefaultAsync(u => u.Username == request.Username && !u.IsDeleted, ct);

        if (user is null
            || !user.IsActive
            || string.IsNullOrEmpty(user.PasswordHash)
            || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Result<SessionDto>.Failure("اسم المستخدم أو كلمة المرور غير صحيحة.");
        }

        currentUser.SetSession(user.Id, user.Username, user.Role, user.PermissionFlags);

        return Result<SessionDto>.Success(new SessionDto(user.Id, user.Username, user.DisplayName, user.Role, user.PermissionFlags));
    }
}