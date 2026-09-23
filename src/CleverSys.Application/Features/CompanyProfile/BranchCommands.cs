using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.CompanyProfile;

public sealed record CreateBranchCommand(
    string Code,
    string Name,
    string? TaxRegistrationNumber,
    string? CommercialRegistrationNo,
    ContactInfoDto? Contact,
    AddressDto? Address)
    : IRequest<Result<BranchDto>>;

public sealed record UpdateBranchCommand(
    Guid Id,
    string Name,
    string? TaxRegistrationNumber,
    string? CommercialRegistrationNo,
    ContactInfoDto? Contact,
    AddressDto? Address,
    IReadOnlyList<LocalizedTextDto> HeaderOverrides,
    IReadOnlyList<LocalizedTextDto> FooterOverrides,
    bool IsActive)
    : IRequest<Result<BranchDto>>;

public sealed class CreateBranchCommandValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود الفرع مطلوب.")
            .MaximumLength(Branch.CodeMaxLength).WithMessage($"كود الفرع لا يتجاوز {Branch.CodeMaxLength} حرفاً.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم الفرع مطلوب.");
    }
}

public sealed class UpdateBranchCommandValidator : AbstractValidator<UpdateBranchCommand>
{
    public UpdateBranchCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم الفرع مطلوب.");
        RuleForEach(x => x.HeaderOverrides).ChildRules(o =>
        {
            o.RuleFor(t => t.Language).NotEmpty().WithMessage("كود اللغة مطلوب.");
            o.RuleFor(t => t.Text).NotEmpty().WithMessage("النص مطلوب.");
        });
    }
}

public sealed class CreateBranchCommandHandler(
    IRepository<CompanyProfileEntity> profiles,
    IRepository<Branch> branches,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateBranchCommand, Result<BranchDto>>
{
    public async Task<Result<BranchDto>> Handle(CreateBranchCommand request, CancellationToken ct)
    {
        var profile = await profiles.Query().FirstOrDefaultAsync(p => !p.IsDeleted, ct);
        if (profile is null)
        {
            return Result<BranchDto>.Failure("حدد بيانات الشركة أولاً من شاشة الإعدادات.");
        }

        var code = request.Code.Trim();
        var duplicate = await branches.Query()
            .AnyAsync(b => b.CompanyProfileId == profile.Id && b.Code == code && !b.IsDeleted, ct);
        if (duplicate)
        {
            return Result<BranchDto>.Failure("كود الفرع مسجّل مسبقاً.");
        }

        Branch branch;
        try
        {
            branch = Branch.Create(code, request.Name, profile.Id);
            ApplyBranchData(branch, request.Name, request.TaxRegistrationNumber, request.CommercialRegistrationNo,
                request.Contact, request.Address);
        }
        catch (ArgumentException ex)
        {
            return Result<BranchDto>.Failure(ex.Message);
        }

        branches.Add(branch);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<BranchDto>.Success(CompanyProfileMapper.ToDto(branch));
    }

    internal static void ApplyBranchData(
        Branch branch,
        string name,
        string? taxRegistrationNumber,
        string? commercialRegistrationNo,
        ContactInfoDto? contact,
        AddressDto? address)
    {
        branch.Update(name);
        branch.SetTax(taxRegistrationNumber, commercialRegistrationNo);
        branch.SetContact(CompanyProfileMapper.ToContact(contact));
        branch.SetAddress(CompanyProfileMapper.ToAddress(address));
    }
}

public sealed class UpdateBranchCommandHandler(
    IRepository<Branch> branches,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateBranchCommand, Result<BranchDto>>
{
    public async Task<Result<BranchDto>> Handle(UpdateBranchCommand request, CancellationToken ct)
    {
        var branch = await branches.Query().FirstOrDefaultAsync(b => b.Id == request.Id && !b.IsDeleted, ct);
        if (branch is null)
        {
            return Result<BranchDto>.Failure("الفرع غير موجود.");
        }

        CreateBranchCommandHandler.ApplyBranchData(
            branch,
            request.Name,
            request.TaxRegistrationNumber,
            request.CommercialRegistrationNo,
            request.Contact,
            request.Address);

        branch.ReplaceHeaderOverrides(request.HeaderOverrides.Select(o => (o.Language, o.Text)));
        branch.ReplaceFooterOverrides(request.FooterOverrides.Select(o => (o.Language, o.Text)));
        branch.SetActive(request.IsActive);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<BranchDto>.Success(CompanyProfileMapper.ToDto(branch));
    }
}