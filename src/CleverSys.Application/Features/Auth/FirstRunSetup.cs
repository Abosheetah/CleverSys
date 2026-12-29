using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Auth;

/// <summary>حالة أول تشغيل: هل حساب المدير بلا كلمة سر؟ وهل لسه على الباسورد الافتراضي القديم؟</summary>
public sealed record FirstRunStateDto(bool AdminNeedsPassword, bool AdminUsesLegacyDefault);

public sealed record GetFirstRunStateQuery() : IRequest<Result<FirstRunStateDto>>;

public sealed class GetFirstRunStateQueryHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher)
    : IRequestHandler<GetFirstRunStateQuery, Result<FirstRunStateDto>>
{
    public async Task<Result<FirstRunStateDto>> Handle(GetFirstRunStateQuery request, CancellationToken ct)
    {
        var admin = await users.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == AuthDefaults.AdminUsername && !u.IsDeleted, ct);

        if (admin is null)
        {
            return Result<FirstRunStateDto>.Success(new FirstRunStateDto(false, false));
        }

        var needsPassword = string.IsNullOrEmpty(admin.PasswordHash);

        var usesLegacyDefault = !needsPassword
            && passwordHasher.Verify(AuthDefaults.LegacyDefaultPassword, admin.PasswordHash!);

        return Result<FirstRunStateDto>.Success(new FirstRunStateDto(needsPassword, usesLegacyDefault));
    }
}

/// <summary>
/// تعيين كلمة سر المدير في أول تشغيل. مسموح فقط لو الحساب لسه بلا كلمة سر،
/// فمفيش أي طريقة لاستخدامه لإعادة تعيين كلمة سر حساب قائم.
///
/// استثناءان مقصودان، لأن الأمر يُنفَّذ قبل وجود أي جلسة أصلاً:
/// <see cref="LicenseExemptAttribute"/> — الجهاز الجديد غير مفعّل، وبوابة الترخيص
/// كانت ترفض تعيين أول كلمة سر فيقفل البرنامج على نفسه؛
/// و<see cref="NoPermissionGateAttribute"/> — مفيش مستخدم مسجّل دخول بعد، فبوابة
/// الصلاحيات كانت ترفض الأمر لأن لا أحد يملك صلاحية «المستخدمون» في هذه اللحظة.
/// الضمان الحقيقي داخل المعالج نفسه: يرفض الأمر لو كانت للمدير كلمة سر بالفعل.
/// </summary>
[LicenseExempt]
[NoPermissionGate]
public sealed record SetInitialAdminPasswordCommand(string Password, string ConfirmPassword)
    : IRequest<Result>;

public sealed class SetInitialAdminPasswordCommandValidator : AbstractValidator<SetInitialAdminPasswordCommand>
{
    public const int MinimumLength = 8;

    public SetInitialAdminPasswordCommandValidator()
    {
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("كلمة السر مطلوبة.")
            .MinimumLength(MinimumLength).WithMessage($"كلمة السر لازم تكون {MinimumLength} حروف على الأقل.");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage("كلمتا السر غير متطابقتين.");
    }
}

public sealed class SetInitialAdminPasswordCommandHandler(
    IRepository<User> users,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetInitialAdminPasswordCommand, Result>
{
    public async Task<Result> Handle(SetInitialAdminPasswordCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Password)
            || request.Password.Length < SetInitialAdminPasswordCommandValidator.MinimumLength)
        {
            return Result.Failure($"كلمة السر لازم تكون {SetInitialAdminPasswordCommandValidator.MinimumLength} حروف على الأقل.");
        }

        if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
        {
            return Result.Failure("كلمتا السر غير متطابقتين.");
        }

        var admin = await users.Query()
            .FirstOrDefaultAsync(u => u.Username == AuthDefaults.AdminUsername && !u.IsDeleted, ct);

        if (admin is null)
        {
            return Result.Failure("حساب المدير غير موجود — أعد تهيئة قاعدة البيانات.");
        }

        if (!string.IsNullOrEmpty(admin.PasswordHash))
        {
            return Result.Failure("كلمة سر المدير مُعيَّنة بالفعل. غيّرها من إعدادات المستخدمين.");
        }

        admin.SetPasswordHash(passwordHasher.Hash(request.Password));
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
