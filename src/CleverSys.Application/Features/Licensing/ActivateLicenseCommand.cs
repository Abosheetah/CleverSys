using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using CleverSys.Shared.Licensing;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Licensing;

public sealed record ActivateLicenseCommand(string ActivationCode) : IRequest<Result<LicenseStatusDto>>;

public sealed class ActivateLicenseCommandValidator : AbstractValidator<ActivateLicenseCommand>
{
    public ActivateLicenseCommandValidator()
    {
        RuleFor(x => x.ActivationCode).NotEmpty().WithMessage("أدخل كود التفعيل المرسل من الموزع.");
        RuleFor(x => x.ActivationCode).MaximumLength(License.ActivationCodeMaxLength)
            .WithMessage($"كود التفعيل يتجاوز الحد المسموح ({License.ActivationCodeMaxLength} خانة).");
    }
}

public sealed class ActivateLicenseCommandHandler(
    IRepository<License> licenses,
    ILicenseVerifier verifier,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ActivateLicenseCommand, Result<LicenseStatusDto>>
{
    public async Task<Result<LicenseStatusDto>> Handle(ActivateLicenseCommand request, CancellationToken ct)
    {
        if (!verifier.TryVerify(request.ActivationCode.Trim(), out var claim))
        {
            return Result<LicenseStatusDto>.Failure("كود التفعيل غير صالح أو توقيعه غير مطابق لنسخة البرنامج.");
        }

        var license = await licenses.GetAsync(l => !l.IsDeleted, ct);
        var isNew = license is null;
        if (license is null)
        {
            // لا يوجد صف ترخيص بعد — ننشئه ونطابق كود الطلب مع الحمولة الموقعة.
            license = License.Create();
        }

        if (!string.Equals(license.RequestCode, claim.RequestCode, StringComparison.Ordinal))
        {
            return Result<LicenseStatusDto>.Failure(
                "كود التفعيل يخص قاعدة بيانات مختلفة (كود الطلب غير مطابق).");
        }

        license.Activate(claim.Company, claim.Serial, request.ActivationCode.Trim());

        // صف الترخيص موجود أصلاً في معظم الحالات (بتنشئه شاشة الترخيص أول ما تتفتح)،
        // فالإضافة هنا كانت بتحوّله لحالة INSERT على مفتاح موجود → استثناء duplicate key
        // وقت التفعيل. الإضافة للجديد بس، والتحديث للموجود.
        if (isNew)
        {
            licenses.Add(license);
        }
        else
        {
            licenses.Update(license);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<LicenseStatusDto>.Success(LicensingMapper.ToDto(license));
    }
}
