using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.CompanyProfile;

public sealed record GetCompanyProfileQuery : IRequest<Result<CompanyProfileBundleDto>>;

public sealed class GetCompanyProfileQueryHandler(
    IRepository<CompanyProfileEntity> profiles,
    IRepository<Branch> branches,
    IUnitOfWork unitOfWork)
    : IRequestHandler<GetCompanyProfileQuery, Result<CompanyProfileBundleDto>>
{
    public async Task<Result<CompanyProfileBundleDto>> Handle(GetCompanyProfileQuery request, CancellationToken ct)
    {
        var profile = await profiles.Query()
            .Include(p => p.Names)
            .Include(p => p.LegalFooters)
            .Include(p => p.ReturnPolicies)
            .FirstOrDefaultAsync(p => !p.IsDeleted, ct);

        if (profile is null)
        {
            profile = CompanyProfileEntity.Create();
            profiles.Add(profile);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var profileBranches = await branches.Query()
            .Include(b => b.HeaderOverrides)
            .Include(b => b.FooterOverrides)
            .Where(b => b.CompanyProfileId == profile.Id && !b.IsDeleted)
            .OrderBy(b => b.Code)
            .ToListAsync(ct);

        return Result<CompanyProfileBundleDto>.Success(new CompanyProfileBundleDto(
            CompanyProfileMapper.ToDto(profile),
            profileBranches.Select(CompanyProfileMapper.ToDto).ToList()));
    }
}