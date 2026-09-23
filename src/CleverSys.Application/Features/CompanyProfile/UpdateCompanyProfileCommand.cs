using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.CompanyProfile;

public sealed record UpdateCompanyProfileCommand(
    string PrimaryLanguage,
    IReadOnlyList<LocalizedTextDto> Names,
    IReadOnlyList<LocalizedTextDto> LegalFooters,
    IReadOnlyList<LocalizedTextDto> ReturnPolicies,
    string TaxRegistrationNumber,
    string? CommercialRegistrationNo,
    DateOnly? TaxAuthorityIssueDate,
    bool EInvoiceEnabled,
    string? EInvoiceInternalCode,
    ContactInfoDto? Contact,
    AddressDto? Address,
    ImageAssetDto? StandardLogo,
    ImageAssetDto? ThermalLogo,
    PrintConfigurationDto PrintDefaults)
    : IRequest<Result<CompanyProfileDto>>;

public sealed class UpdateCompanyProfileCommandValidator : AbstractValidator<UpdateCompanyProfileCommand>
{
    public UpdateCompanyProfileCommandValidator()
    {
        RuleFor(x => x.PrimaryLanguage).NotEmpty().WithMessage("اللغة الأساسية مطلوبة.");
        RuleFor(x => x.Names).NotEmpty().WithMessage("أدخل اسم الشركة في لغة واحدة على الأقل.");
        RuleForEach(x => x.Names).ChildRules(name =>
        {
            name.RuleFor(n => n.Language).NotEmpty().WithMessage("كود اللغة مطلوب.");
            name.RuleFor(n => n.Text).NotEmpty().WithMessage("النص مطلوب.");
        });
        RuleFor(x => x.PrintDefaults.DefaultCopies)
            .InclusiveBetween(1, PrintConfiguration.MaxCopies)
            .WithMessage($"عدد النسخ بين 1 و {PrintConfiguration.MaxCopies}.");
    }
}

public sealed class UpdateCompanyProfileCommandHandler(
    IRepository<CompanyProfileEntity> profiles,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCompanyProfileCommand, Result<CompanyProfileDto>>
{
    public async Task<Result<CompanyProfileDto>> Handle(UpdateCompanyProfileCommand request, CancellationToken ct)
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
        }

        try
        {
            if (profile.PrimaryLanguage != request.PrimaryLanguage)
            {
                profile.SetPrimaryLanguage(request.PrimaryLanguage);
            }

            profile.ReplaceNames(request.Names.Select(n => (n.Language, n.Text)));
            profile.ReplaceLegalFooters(request.LegalFooters.Select(n => (n.Language, n.Text)));
            profile.ReplaceReturnPolicies(request.ReturnPolicies.Select(n => (n.Language, n.Text)));
            profile.SetTax(
                request.TaxRegistrationNumber,
                request.CommercialRegistrationNo,
                request.TaxAuthorityIssueDate,
                request.EInvoiceEnabled,
                request.EInvoiceInternalCode);
            profile.SetContact(CompanyProfileMapper.ToContact(request.Contact));
            profile.SetAddress(CompanyProfileMapper.ToAddress(request.Address));

            var standardLogo = CompanyProfileMapper.ToImageAsset(request.StandardLogo);
            if (standardLogo is not null)
            {
                profile.SetStandardLogo(standardLogo);
            }

            var thermalLogo = CompanyProfileMapper.ToImageAsset(request.ThermalLogo);
            if (thermalLogo is not null)
            {
                profile.SetThermalLogo(thermalLogo);
            }

            profile.SetPrintDefaults(PrintConfiguration.Create(
                request.PrintDefaults.DefaultPrintTrigger,
                request.PrintDefaults.DefaultTemplateType,
                request.PrintDefaults.DefaultCopies));
        }
        catch (ArgumentException ex)
        {
            return Result<CompanyProfileDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<CompanyProfileDto>.Success(CompanyProfileMapper.ToDto(profile));
    }
}