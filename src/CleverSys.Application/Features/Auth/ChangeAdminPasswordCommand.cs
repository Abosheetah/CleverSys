using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Auth;

/// <summary>
/// تغيير كلمة سر الأدمن مستثنى من بوابة الترخيص: إدارة كلمة السر جزء من الدخول،
/// ولا يصح أن تُقفل على صاحب النسخة بعد انتهاء التجربة أو قبل التفعيل.
/// </summary>
[LicenseExempt]
public sealed record ChangeAdminPasswordCommand(string CurrentPassword, string NewPassword) : IRequest<Result>;

public sealed class ChangeAdminPasswordCommandValidator : AbstractValidator<ChangeAdminPasswordCommand>
{
    public ChangeAdminPasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة.");
        RuleFor(x => x.NewPassword)
            .MinimumLength(4).WithMessage("كلمة المرور الجديدة لا تقل عن 4 أحرف.");
    }
}

public sealed class ChangeAdminPasswordCommandHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ChangeAdminPasswordCommand, Result>
{
    public async Task<Result> Handle(ChangeAdminPasswordCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated
            || currentUser.Role != UserRole.Admin
            || currentUser.UserId is not Guid userId)
        {
            return Result.Failure("تغيير كلمة المرور متاح للأدمن فقط.");
        }

        if (string.IsNullOrWhiteSpace(request.CurrentPassword)
            || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return Result.Failure("كلمة المرور الحالية والجديدة مطلوبتان.");
        }

        var user = await users.Query().FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct);
        if (user is null || !user.IsActive || string.IsNullOrEmpty(user.PasswordHash))
        {
            return Result.Failure("حساب الأدمن غير متاح.");
        }

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            return Result.Failure("كلمة المرور الحالية غير صحيحة.");
        }

        user.SetPasswordHash(passwordHasher.Hash(request.NewPassword));
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
