using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Application.Features.Printing.Models;
using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Printing;

[LicenseExempt]
public sealed record EnqueueBarcodePrintCommand(
    Guid EntityId,
    string EntityType, // "Item", "SerialNumber", "BatchNumber", "AssetTag", "LocationCode"
    string BarcodeValue,
    Guid LabelTemplateId,
    Guid? PrinterConfigurationId = null,
    int Copies = 1,
    bool IsReprint = false,
    Guid? ReprintOfJobId = null,
    string? PreferredLotNumber = null)
    : IRequest<Result<PrintJobDto>>;

public sealed class EnqueueBarcodePrintCommandValidator : AbstractValidator<EnqueueBarcodePrintCommand>
{
    public EnqueueBarcodePrintCommandValidator()
    {
        RuleFor(x => x.EntityId).NotEqual(Guid.Empty).WithMessage("معرف الكيان مطلوب.");
        RuleFor(x => x.EntityType).NotEmpty().WithMessage("نوع الكيان مطلوب.");
        RuleFor(x => x.BarcodeValue).NotEmpty().WithMessage("قيمة الباركود مطلوبة.");
        RuleFor(x => x.LabelTemplateId).NotEqual(Guid.Empty).WithMessage("معرف قالب الملصق مطلوب.");
        RuleFor(x => x.Copies)
            .Must(c => c >= 1 && c <= 5)
            .WithMessage("عدد النسخ يجب أن يكون بين 1 و 5.");
    }
}

public sealed class EnqueueBarcodePrintCommandHandler(
    IRepository<PrintJob> jobRepository,
    IRepository<LabelTemplate> labelTemplateRepos,
    IUnitOfWork unitOfWork)
    : IRequestHandler<EnqueueBarcodePrintCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(EnqueueBarcodePrintCommand request, CancellationToken ct)
    {
        if (request.EntityId == Guid.Empty
            || string.IsNullOrWhiteSpace(request.EntityType)
            || string.IsNullOrWhiteSpace(request.BarcodeValue)
            || request.Copies is < 1 or > 5)
        {
            return Result<PrintJobDto>.Failure("بيانات مهمة طباعة الملصق غير صالحة.");
        }

        var template = await labelTemplateRepos.Query()
            .FirstOrDefaultAsync(t => t.Id == request.LabelTemplateId && t.IsActive, ct);
        if (template is null)
        {
            return Result<PrintJobDto>.Failure("قالب الملصق غير موجود أو غير نشط.");
        }

        var barcodeValue = request.BarcodeValue.Trim();
        var job = PrintJob.Create(
            ReceiptDocumentType.None,
            request.EntityId,
            barcodeValue,
            template.Id,
            template.Version,
            profileId: null,
            profileLayoutVersion: 1,
            copies: request.Copies,
            isReprint: request.IsReprint,
            reprintOfJobId: request.ReprintOfJobId,
            printJobType: PrintJobType.BarcodeLabel,
            barcodeValue: barcodeValue,
            labelTemplateId: template.Id,
            printerConfigurationId: request.PrinterConfigurationId,
            preferredLotNumber: request.PreferredLotNumber);

        jobRepository.Add(job);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed record GetPrinterConfigurationsQuery(bool IncludeInactive = false)
    : IRequest<Result<IReadOnlyList<PrinterConfigurationDto>>>;

public sealed class GetPrinterConfigurationsQueryHandler(IRepository<PrinterConfiguration> repositories)
    : IRequestHandler<GetPrinterConfigurationsQuery, Result<IReadOnlyList<PrinterConfigurationDto>>>
{
    public async Task<Result<IReadOnlyList<PrinterConfigurationDto>>> Handle(GetPrinterConfigurationsQuery request, CancellationToken ct)
    {
        var query = repositories.Query();
        if (!request.IncludeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        var items = await query.OrderBy(p => p.Name).ToListAsync(ct);
        return Result<IReadOnlyList<PrinterConfigurationDto>>.Success(items.Select(PrinterConfigurationDto.FromEntity).ToList());
    }
}

public sealed record GetPrinterConfigurationQuery(Guid Id)
    : IRequest<Result<PrinterConfigurationDto>>;

public sealed class GetPrinterConfigurationQueryHandler(IRepository<PrinterConfiguration> printers)
    : IRequestHandler<GetPrinterConfigurationQuery, Result<PrinterConfigurationDto>>
{
    public async Task<Result<PrinterConfigurationDto>> Handle(GetPrinterConfigurationQuery request, CancellationToken ct)
    {
        var entity = await printers.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<PrinterConfigurationDto>.Failure("الطابعة غير موجودة.");
        }

        return Result<PrinterConfigurationDto>.Success(PrinterConfigurationDto.FromEntity(entity));
    }
}

public sealed record GetLabelTemplateQuery(Guid Id)
    : IRequest<Result<LabelTemplateDto>>;

public sealed class GetLabelTemplateQueryHandler(IRepository<LabelTemplate> templates)
    : IRequestHandler<GetLabelTemplateQuery, Result<LabelTemplateDto>>
{
    public async Task<Result<LabelTemplateDto>> Handle(GetLabelTemplateQuery request, CancellationToken ct)
    {
        var entity = await templates.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<LabelTemplateDto>.Failure("قالب الملصق غير موجود.");
        }

        return Result<LabelTemplateDto>.Success(LabelTemplateDto.FromEntity(entity));
    }
}

public sealed record GetLabelTemplatesQuery(ReceiptDocumentType EnabledDocumentTypes = ReceiptDocumentType.None, bool IncludeInactive = false)
    : IRequest<Result<IReadOnlyList<LabelTemplateDto>>>;

public sealed class GetLabelTemplatesQueryHandler(IRepository<LabelTemplate> templates)
    : IRequestHandler<GetLabelTemplatesQuery, Result<IReadOnlyList<LabelTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<LabelTemplateDto>>> Handle(GetLabelTemplatesQuery request, CancellationToken ct)
    {
        var query = templates.Query();

        if (request.EnabledDocumentTypes != ReceiptDocumentType.None)
        {
            query = query.Where(t => ((long)t.EnabledDocumentTypes & (long)request.EnabledDocumentTypes) == (long)request.EnabledDocumentTypes);
        }

        if (!request.IncludeInactive)
        {
            query = query.Where(t => t.IsActive);
        }

        var items = await query.OrderBy(t => t.Name).ToListAsync(ct);
        return Result<IReadOnlyList<LabelTemplateDto>>.Success(items.Select(LabelTemplateDto.FromEntity).ToList());
    }
}

public sealed record GetBarcodePrintPreviewQuery(
    Guid EntityId,
    string EntityType,
    Guid LabelTemplateId,
    int Quantity = 1,
    string? BarcodeValue = null)
    : IRequest<Result<BarcodePrintPreviewDto>>;

public sealed class GetBarcodePrintPreviewQueryHandler(
    IBarcodeGeneratorService barcodeGenerator,
    IBarcodeImageService barcodeImage,
    IRepository<LabelTemplate> labelTemplateRepos,
    IRepository<Item> itemRepos)
    : IRequestHandler<GetBarcodePrintPreviewQuery, Result<BarcodePrintPreviewDto>>
{
    public async Task<Result<BarcodePrintPreviewDto>> Handle(GetBarcodePrintPreviewQuery request, CancellationToken ct)
    {
        var template = await labelTemplateRepos.Query()
            .FirstOrDefaultAsync(t => t.Id == request.LabelTemplateId && t.IsActive, ct);

        if (template is null)
        {
            return Result<BarcodePrintPreviewDto>.Failure("قالب الملصق غير موجود أو غير نشط.");
        }

        var barcodeValue = request.BarcodeValue?.Trim();
        if (string.IsNullOrWhiteSpace(barcodeValue))
        {
            barcodeValue = await ResolveDefaultBarcodeAsync(request.EntityType, request.EntityId, ct);
        }

        if (string.IsNullOrWhiteSpace(barcodeValue))
        {
            // قبل كده كان بيرجع الـGUID بتاع الصنف كأنه باركود — قيمة مالهاش معنى على الملصق.
            return Result<BarcodePrintPreviewDto>.Failure(
                "مفيش قيمة باركود للطباعة: الصنف مالوش باركود ولا كود. افتح كارت الصنف وأضف باركود الأول.");
        }

        try
        {
            var image = barcodeImage.SvgDataUri(barcodeValue, template.BarcodeType, template.BarcodeHeight);
            return Result<BarcodePrintPreviewDto>.Success(new BarcodePrintPreviewDto(
                request.EntityId,
                request.EntityType,
                barcodeValue,
                LabelTemplateDto.FromEntity(template),
                request.Quantity,
                image));
        }
        catch (InvalidOperationException ex)
        {
            return Result<BarcodePrintPreviewDto>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// القيمة الافتراضية لما مفيش قيمة متبعتة: للصنف نجيب باركوده من الداتابيز (الأساسي ← أول باركود ← الكود).
    /// غير كده بنستخدم مولّد الباركود للكيانات التانية زي ما كان.
    /// </summary>
    private async Task<string?> ResolveDefaultBarcodeAsync(string entityType, Guid entityId, CancellationToken ct)
    {
        if (!string.Equals(entityType, "Item", StringComparison.OrdinalIgnoreCase) || entityId == Guid.Empty)
        {
            return barcodeGenerator.GenerateBarcodeValue(entityType, entityId);
        }

        var row = await itemRepos.Query()
            .Where(i => i.Id == entityId)
            .Select(i => new
            {
                i.Code,
                Barcode = i.Barcodes.OrderByDescending(b => b.IsPrimary ? 1 : 0).Select(b => b.Barcode).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(ct);

        return row is null ? null : BarcodePrintValue.For(row.Barcode, null, row.Code);
    }
}

[LicenseExempt]
public sealed record BulkEnqueueBarcodePrintCommand(
    IReadOnlyList<BulkPrintItemDto> Items,
    Guid LabelTemplateId,
    Guid? PrinterConfigurationId = null,
    int Copies = 1)
    : IRequest<Result<IReadOnlyList<PrintJobDto>>>;

public sealed class BulkEnqueueBarcodePrintCommandValidator : AbstractValidator<BulkEnqueueBarcodePrintCommand>
{
    public BulkEnqueueBarcodePrintCommandValidator()
    {
        RuleFor(x => x.Items).NotNull().NotEmpty().WithMessage("اختر عنصراً واحداً على الأقل للطباعة.");
        RuleFor(x => x.LabelTemplateId).NotEqual(Guid.Empty).WithMessage("معرف قالب الملصق مطلوب.");
        RuleFor(x => x.Copies)
            .Must(c => c >= 1 && c <= 5)
            .WithMessage("عدد النسخ يجب أن يكون بين 1 و 5.");
    }
}

public sealed class BulkEnqueueBarcodePrintCommandHandler(
    IRepository<PrintJob> jobRepository,
    IRepository<LabelTemplate> labelTemplateRepos,
    IUnitOfWork unitOfWork)
    : IRequestHandler<BulkEnqueueBarcodePrintCommand, Result<IReadOnlyList<PrintJobDto>>>
{
    public async Task<Result<IReadOnlyList<PrintJobDto>>> Handle(BulkEnqueueBarcodePrintCommand request, CancellationToken ct)
    {
        if (request.Items.Count == 0)
        {
            return Result<IReadOnlyList<PrintJobDto>>.Failure("اختر عنصراً واحداً على الأقل للطباعة.");
        }

        var template = await labelTemplateRepos.Query()
            .FirstOrDefaultAsync(t => t.Id == request.LabelTemplateId && t.IsActive, ct);
        if (template is null)
        {
            return Result<IReadOnlyList<PrintJobDto>>.Failure("قالب الملصق غير موجود أو غير نشط.");
        }

        var created = new List<PrintJobDto>(request.Items.Count);

        foreach (var item in request.Items)
        {
            var job = PrintJob.Create(
                ReceiptDocumentType.None,
                documentId: item.EntityId,
                documentNumber: item.BarcodeValue,
                templateId: template.Id,
                templateVersion: template.Version,
                profileId: null,
                profileLayoutVersion: 1,
                copies: request.Copies,
                printJobType: PrintJobType.BarcodeLabel,
                barcodeValue: item.BarcodeValue,
                labelTemplateId: template.Id,
                printerConfigurationId: request.PrinterConfigurationId);
            jobRepository.Add(job);
            created.Add(PrintJobMapper.ToDto(job));
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result<IReadOnlyList<PrintJobDto>>.Success(created);
    }
}

