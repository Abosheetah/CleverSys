using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using CleverSys.Shared.Licensing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Licensing;

public sealed record LicenseStatusDto(
    bool IsActive,
    string RequestCode,
    string LicenseType,
    string? CompanyName,
    string? LicenseSerial,
    DateTime? ActivatedAt);

public sealed record GetLicenseQuery : IRequest<Result<LicenseStatusDto>>;

public sealed class GetLicenseQueryHandler(
    IRepository<License> licenses,
    IUnitOfWork unitOfWork)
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

        return Result<LicenseStatusDto>.Success(LicensingMapper.ToDto(license));
    }
}

public static class LicensingMapper
{
    public static LicenseStatusDto ToDto(License license) => new(
        license.IsActive,
        license.RequestCode,
        license.LicenseType,
        license.CompanyName,
        license.LicenseSerial,
        license.ActivatedAt);
}