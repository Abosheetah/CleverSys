using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Licensing;

/// <summary>
/// تفعيل النسخة بكود موقّع من الموزع — دائماً أو تجريبي.
/// متاح دائماً حتى لو كانت النسخة للقراءة فقط، وإلا ما كان للعميل سبيل للتفعيل بعد انتهاء التجربة.
/// </summary>
[LicenseExempt]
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
    IUnitOfWork unitOfWork,
    IClock clock,
    IDeviceIdentity device,
    ITrialLedgerStore ledgerStore,
    ILicenseStateRefresher refresher)
    : IRequestHandler<ActivateLicenseCommand, Result<LicenseStatusDto>>
{
    public async Task<Result<LicenseStatusDto>> Handle(ActivateLicenseCommand request, CancellationToken ct)
    {
        var code = request.ActivationCode.Trim();

        if (!verifier.TryVerify(code, out var claim))
        {
            return Result<LicenseStatusDto>.Failure("كود التفعيل غير صالح أو توقيعه غير مطابق لنسخة البرنامج.");
        }

        var license = await licenses.GetAsync(l => !l.IsDeleted, ct);
        var isNewRow = license is null;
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

        var now = clock.UtcNow;
        var ledger = ledgerStore.Load();

        if (claim.IsTrial)
        {
            var claimDevice = claim.DeviceId?.Trim() ?? string.Empty;

            // التجربة مربوطة بالجهاز: كود صادر لجهاز آخر لا يُفعَّل هنا.
            if (!string.Equals(claimDevice, device.DeviceId, StringComparison.Ordinal))
            {
                return Result<LicenseStatusDto>.Failure(
                    "كود التفعيل هذا مُصدَر لجهاز آخر (كود الجهاز غير مطابق). التجربة مربوطة بجهاز واحد — " +
                    "أرسل كود الطلب وكود الجهاز الظاهرين في هذه الشاشة للموزع ليصدر الكود لهذا الجهاز.");
            }

            // بداية التجربة: أقدم تاريخ مسجَّل لنفس الترخيص على هذا الجهاز.
            // إعادة إدخال نفس الكود بعد انتهاء التجربة (أو بعد حذف القاعدة) لا تجدّد المدة.
            var startedAt = now;
            var sameGrant = string.Equals(license.LicenseSerial, claim.Serial, StringComparison.Ordinal);

            if (sameGrant && license.TrialStartedAt.HasValue && license.TrialStartedAt.Value < startedAt)
            {
                startedAt = license.TrialStartedAt.Value;
            }

            if (ledger is not null
                && string.Equals(ledger.DeviceId, device.DeviceId, StringComparison.Ordinal)
                && string.Equals(ledger.TrialSerial, claim.Serial, StringComparison.Ordinal)
                && ledger.FirstSeenUtc < startedAt)
            {
                startedAt = ledger.FirstSeenUtc;
            }

            license.ActivateTrial(
                claim.Company,
                claim.Serial,
                code,
                device.DeviceId,
                claim.TrialDays,
                startedAt,
                now);

            ledgerStore.Save(new TrialLedger(
                device.DeviceId,
                claim.Serial,
                startedAt,
                now,
                ledger?.ClockRollbackCount ?? 0));
        }
        else
        {
            license.Activate(claim.Company, claim.Serial, code, now);
        }

        if (isNewRow)
        {
            licenses.Add(license);
        }

        await unitOfWork.SaveChangesAsync(ct);

        // إعادة ضبط البوابة فوراً حتى تعمل الكتابة دون الحاجة لإعادة تشغيل البرنامج.
        await refresher.RefreshAsync(ct);

        var state = LicenseEvaluator.Evaluate(license, ledgerStore.Load(), clock.UtcNow, device.DeviceId);

        return Result<LicenseStatusDto>.Success(LicensingMapper.ToDto(license, state, device.DeviceId));
    }
}
