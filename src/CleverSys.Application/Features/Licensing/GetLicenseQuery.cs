using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Licensing;

/// <summary>
/// حالة الترخيص كما تُعرض في شاشة الترخيص.
/// <paramref name="IsActive"/> = النسخة تعمل بكامل صلاحياتها الآن (دائم مفعّل أو تجربة سارية).
/// <paramref name="IsReadOnly"/> = البرنامج يعمل للقراءة والطباعة فقط، و<paramref name="ReadOnlyReason"/> يوضّح السبب.
/// </summary>
public sealed record LicenseStatusDto(
    bool IsActive,
    string RequestCode,
    string LicenseType,
    string? CompanyName,
    string? LicenseSerial,
    DateTime? ActivatedAt,
    bool IsTrial = false,
    DateTime? TrialEndsAt = null,
    int? DaysRemaining = null,
    string? DeviceId = null,
    bool IsReadOnly = false,
    string? ReadOnlyReason = null,
    bool ClockTampered = false,
    DateTime? TrialStartedAt = null,
    int TrialDays = 0);

public sealed record GetLicenseQuery : IRequest<Result<LicenseStatusDto>>;

public sealed class GetLicenseQueryHandler(
    IRepository<License> licenses,
    IUnitOfWork unitOfWork,
    IClock clock,
    IDeviceIdentity device,
    ITrialLedgerStore ledgerStore)
    : IRequestHandler<GetLicenseQuery, Result<LicenseStatusDto>>
{
    public async Task<Result<LicenseStatusDto>> Handle(GetLicenseQuery request, CancellationToken ct)
    {
        var license = await licenses.GetAsync(l => !l.IsDeleted, ct);

        // أول تشغيل: ننشئ صف الترخيص مع كود طلب عشوائي ليُرسل للموزع.
        if (license is null)
        {
            license = License.Create();
            licenses.Add(license);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var state = LicenseEvaluator.Evaluate(license, ledgerStore.Load(), clock.UtcNow, device.DeviceId);

        return Result<LicenseStatusDto>.Success(LicensingMapper.ToDto(license, state, device.DeviceId));
    }
}

public static class LicensingMapper
{
    public static LicenseStatusDto ToDto(License license, LicenseState state, string? deviceId) => new(
        state.IsUsable,
        license.RequestCode,
        license.LicenseType,
        license.CompanyName,
        license.LicenseSerial,
        license.ActivatedAt,
        state.IsTrial,
        state.TrialEndsAt,
        state.DaysRemaining,
        license.DeviceId ?? deviceId,
        !state.IsUsable,
        state.BlockReason,
        state.ClockTampered,
        license.TrialStartedAt,
        license.TrialDays);
}
