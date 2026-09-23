using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.ReceiptTemplates;

public sealed record ReceiptTemplateDto(
    Guid Id,
    string Name,
    ReceiptTemplateType TemplateType,
    ReceiptEncoding Encoding,
    int PaperWidthMm,
    int MaxCharsPerLine,
    bool IsRtl,
    long EnabledDocumentTypes,
    bool ShowLogo,
    bool ShowQr,
    bool ShowCashier,
    bool ShowCustomer,
    bool ShowTender,
    bool ShowFooter,
    bool ShowExchangeRate,
    int Copies,
    int Version,
    bool IsActive,
    bool IsSystemTemplate);

public sealed record ListReceiptTemplatesQuery : IRequest<Result<IReadOnlyList<ReceiptTemplateDto>>>;

public sealed record GetReceiptTemplateQuery(Guid TemplateId) : IRequest<Result<ReceiptTemplateDto>>;

public sealed record UpdateReceiptTemplateCommand(
    Guid Id,
    string Name,
    long EnabledDocumentTypes,
    bool ShowLogo,
    bool ShowQr,
    bool ShowCashier,
    bool ShowCustomer,
    bool ShowTender,
    bool ShowFooter,
    bool ShowExchangeRate,
    bool IsRtl,
    int Copies,
    bool IsActive)
    : IRequest<Result<ReceiptTemplateDto>>;

public sealed class UpdateReceiptTemplateCommandValidator : AbstractValidator<UpdateReceiptTemplateCommand>
{
    public UpdateReceiptTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم القالب مطلوب.")
            .MaximumLength(ReceiptTemplate.NameMaxLength).WithMessage($"اسم القالب لا يتجاوز {ReceiptTemplate.NameMaxLength} حرفاً.");
        RuleFor(x => x.Copies).InclusiveBetween(1, ReceiptTemplate.MaxCopies)
            .WithMessage($"عدد النسخ بين 1 و {ReceiptTemplate.MaxCopies}.");
        RuleFor(x => x.EnabledDocumentTypes).Must(v => v > 0).WithMessage("القالب يجب أن يغطي مستنداً واحداً على الأقل.");
    }
}

internal static class ReceiptTemplateMapper
{
    public static ReceiptTemplateDto ToDto(ReceiptTemplate template) => new(
        template.Id,
        template.Name,
        template.TemplateType,
        template.Encoding,
        template.PaperWidthMm,
        template.MaxCharsPerLine,
        template.IsRtl,
        template.EnabledDocumentTypes,
        template.ShowLogo,
        template.ShowQr,
        template.ShowCashier,
        template.ShowCustomer,
        template.ShowTender,
        template.ShowFooter,
        template.ShowExchangeRate,
        template.Copies,
        template.Version,
        template.IsActive,
        template.IsSystemTemplate);
}

public sealed class ListReceiptTemplatesQueryHandler(IRepository<ReceiptTemplate> templates)
    : IRequestHandler<ListReceiptTemplatesQuery, Result<IReadOnlyList<ReceiptTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<ReceiptTemplateDto>>> Handle(ListReceiptTemplatesQuery request, CancellationToken ct)
    {
        var items = await templates.Query()
            .AsNoTracking()
            .Where(t => !t.IsDeleted)
            .OrderBy(t => t.TemplateType)
            .ThenByDescending(t => t.Version)
            .ToListAsync(ct);

        return Result<IReadOnlyList<ReceiptTemplateDto>>.Success(items.Select(ReceiptTemplateMapper.ToDto).ToList());
    }
}

public sealed class GetReceiptTemplateQueryHandler(IRepository<ReceiptTemplate> templates)
    : IRequestHandler<GetReceiptTemplateQuery, Result<ReceiptTemplateDto>>
{
    public async Task<Result<ReceiptTemplateDto>> Handle(GetReceiptTemplateQuery request, CancellationToken ct)
    {
        var template = await templates.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId && !t.IsDeleted, ct);

        return template is null
            ? Result<ReceiptTemplateDto>.Failure("القالب غير موجود.")
            : Result<ReceiptTemplateDto>.Success(ReceiptTemplateMapper.ToDto(template));
    }
}

public sealed class UpdateReceiptTemplateCommandHandler(
    IRepository<ReceiptTemplate> templates,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateReceiptTemplateCommand, Result<ReceiptTemplateDto>>
{
    public async Task<Result<ReceiptTemplateDto>> Handle(UpdateReceiptTemplateCommand request, CancellationToken ct)
    {
        var template = await templates.Query().FirstOrDefaultAsync(t => t.Id == request.Id && !t.IsDeleted, ct);
        if (template is null)
        {
            return Result<ReceiptTemplateDto>.Failure("القالب غير موجود.");
        }

        template.Update(request.Name);
        template.ConfigureLayout(
            request.ShowLogo,
            request.ShowQr,
            request.ShowCashier,
            request.ShowCustomer,
            request.ShowTender,
            request.ShowFooter,
            request.ShowExchangeRate,
            request.IsRtl,
            request.Copies);
        template.SetEnabledDocumentTypes((ReceiptDocumentType)request.EnabledDocumentTypes);
        template.SetActive(request.IsActive);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<ReceiptTemplateDto>.Success(ReceiptTemplateMapper.ToDto(template));
    }
}