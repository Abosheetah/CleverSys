using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Printing;

public sealed record CreatePrinterConfigurationCommand(
    string Name,
    string ConnectionType,
    string PortOrAddress,
    int Dpi = 203,
    int LabelWidth = 104,
    int LabelHeight = 38,
    int LeftMargin = 5,
    int TopMargin = 5,
    int RightMargin = 5,
    int BottomMargin = 5,
    int GapSensor = 0,
    int FeedSpeed = 50,
    int BurnRate = 80)
    : IRequest<Result<PrinterConfigurationDto>>;

public sealed class CreatePrinterConfigurationCommandValidator : AbstractValidator<CreatePrinterConfigurationCommand>
{
    public CreatePrinterConfigurationCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("اسم الطابعة مطلوب.");
        RuleFor(x => x.ConnectionType).NotEmpty().WithMessage("نوع الاتصال مطلوب.");
        RuleFor(x => x.LabelWidth).InclusiveBetween(20, 400).WithMessage("عرض الملصق بين 20 و 400 مم.");
        RuleFor(x => x.LabelHeight).InclusiveBetween(20, 400).WithMessage("ارتفاع الملصق بين 20 و 400 مم.");
    }
}

public sealed record UpdatePrinterConfigurationCommand(
    Guid Id,
    string Name,
    string ConnectionType,
    string PortOrAddress,
    int Dpi = 203,
    int LabelWidth = 104,
    int LabelHeight = 38,
    int LeftMargin = 5,
    int TopMargin = 5,
    int RightMargin = 5,
    int BottomMargin = 5,
    int GapSensor = 0,
    int FeedSpeed = 50,
    int BurnRate = 80,
    bool IsActive = true)
    : IRequest<Result<PrinterConfigurationDto>>;

public sealed class UpdatePrinterConfigurationCommandValidator : AbstractValidator<UpdatePrinterConfigurationCommand>
{
    public UpdatePrinterConfigurationCommandValidator()
    {
        RuleFor(x => x.Id).NotEqual(Guid.Empty).WithMessage("معرف الطابعة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("اسم الطابعة مطلوب.");
        RuleFor(x => x.ConnectionType).NotEmpty().WithMessage("نوع الاتصال مطلوب.");
    }
}

public sealed record TogglePrinterConfigurationCommand(Guid Id) : IRequest<Result<PrinterConfigurationDto>>;

public sealed record CreateLabelTemplateCommand(
    string Name,
    string Description,
    LabelTemplateType TemplateType = LabelTemplateType.ZPL,
    ReceiptDocumentType EnabledDocumentTypes = ReceiptDocumentType.None,
    Guid? PrinterConfigurationId = null,
    int Copies = 1,
    bool IncludePrice = false,
    bool IncludeExpiryDate = false,
    bool IncludeWarehouse = false,
    bool IncludeLocation = false,
    string FieldOrder = "barcode,name,price,expiry,warehouse,location",
    string TextFont = "Arial",
    int TextFontSize = 10,
    bool TextBold = false,
    int BarcodeHeight = 50,
    int BarcodeWidth = 2,
    BarcodeSymbology BarcodeType = BarcodeSymbology.Code128)
    : IRequest<Result<LabelTemplateDto>>;

public sealed class CreateLabelTemplateCommandValidator : AbstractValidator<CreateLabelTemplateCommand>
{
    public CreateLabelTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LabelTemplate.NameMaxLength).WithMessage("اسم القالب مطلوب.");
        RuleFor(x => x.Copies).InclusiveBetween(1, 5).WithMessage("عدد النسخ بين 1 و 5.");
        RuleFor(x => x.BarcodeHeight).InclusiveBetween(10, 300).WithMessage("ارتفاع الباركود بين 10 و 300.");
    }
}

public sealed record UpdateLabelTemplateCommand(
    Guid Id,
    string Name,
    string Description,
    LabelTemplateType TemplateType = LabelTemplateType.ZPL,
    ReceiptDocumentType EnabledDocumentTypes = ReceiptDocumentType.None,
    Guid? PrinterConfigurationId = null,
    int Copies = 1,
    bool IncludePrice = false,
    bool IncludeExpiryDate = false,
    bool IncludeWarehouse = false,
    bool IncludeLocation = false,
    string FieldOrder = "barcode,name,price,expiry,warehouse,location",
    string TextFont = "Arial",
    int TextFontSize = 10,
    bool TextBold = false,
    int BarcodeHeight = 50,
    int BarcodeWidth = 2,
    BarcodeSymbology BarcodeType = BarcodeSymbology.Code128,
    bool IsActive = true)
    : IRequest<Result<LabelTemplateDto>>;

public sealed class UpdateLabelTemplateCommandValidator : AbstractValidator<UpdateLabelTemplateCommand>
{
    public UpdateLabelTemplateCommandValidator()
    {
        RuleFor(x => x.Id).NotEqual(Guid.Empty).WithMessage("معرف القالب مطلوب.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LabelTemplate.NameMaxLength).WithMessage("اسم القالب مطلوب.");
        RuleFor(x => x.Copies).InclusiveBetween(1, 5).WithMessage("عدد النسخ بين 1 و 5.");
    }
}

public sealed record ToggleLabelTemplateCommand(Guid Id) : IRequest<Result<LabelTemplateDto>>;

public sealed class CreatePrinterConfigurationCommandHandler(
    IRepository<PrinterConfiguration> printers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePrinterConfigurationCommand, Result<PrinterConfigurationDto>>
{
    public async Task<Result<PrinterConfigurationDto>> Handle(CreatePrinterConfigurationCommand request, CancellationToken ct)
    {
        var entity = PrinterConfiguration.Create(
            name: request.Name,
            connectionType: request.ConnectionType,
            portOrAddress: request.PortOrAddress,
            dpi: request.Dpi,
            labelWidth: request.LabelWidth,
            labelHeight: request.LabelHeight,
            leftMargin: request.LeftMargin,
            topMargin: request.TopMargin,
            rightMargin: request.RightMargin,
            bottomMargin: request.BottomMargin,
            gapSensor: request.GapSensor,
            feedSpeed: request.FeedSpeed,
            burnRate: request.BurnRate);

        printers.Add(entity);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrinterConfigurationDto>.Success(PrinterConfigurationDto.FromEntity(entity));
    }
}

public sealed class UpdatePrinterConfigurationCommandHandler(
    IRepository<PrinterConfiguration> printers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePrinterConfigurationCommand, Result<PrinterConfigurationDto>>
{
    public async Task<Result<PrinterConfigurationDto>> Handle(UpdatePrinterConfigurationCommand request, CancellationToken ct)
    {
        var entity = await printers.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<PrinterConfigurationDto>.Failure("الطابعة غير موجودة.");
        }

        entity.Update(
            request.Name,
            request.ConnectionType,
            request.PortOrAddress,
            request.Dpi,
            request.LabelWidth,
            request.LabelHeight,
            request.LeftMargin,
            request.TopMargin,
            request.RightMargin,
            request.BottomMargin,
            request.GapSensor,
            request.FeedSpeed,
            request.BurnRate);

        if (!request.IsActive && entity.IsActive)
        {
            entity.ToggleActive();
        }
        else if (request.IsActive && !entity.IsActive)
        {
            entity.ToggleActive();
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrinterConfigurationDto>.Success(PrinterConfigurationDto.FromEntity(entity));
    }
}

public sealed class TogglePrinterConfigurationCommandHandler(
    IRepository<PrinterConfiguration> printers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<TogglePrinterConfigurationCommand, Result<PrinterConfigurationDto>>
{
    public async Task<Result<PrinterConfigurationDto>> Handle(TogglePrinterConfigurationCommand request, CancellationToken ct)
    {
        var entity = await printers.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<PrinterConfigurationDto>.Failure("الطابعة غير موجودة.");
        }

        entity.ToggleActive();
        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrinterConfigurationDto>.Success(PrinterConfigurationDto.FromEntity(entity));
    }
}

public sealed class CreateLabelTemplateCommandHandler(
    IRepository<LabelTemplate> templates,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateLabelTemplateCommand, Result<LabelTemplateDto>>
{
    public async Task<Result<LabelTemplateDto>> Handle(CreateLabelTemplateCommand request, CancellationToken ct)
    {
        var entity = LabelTemplate.Create(
            request.Name,
            request.Description,
            request.TemplateType,
            request.EnabledDocumentTypes,
            request.PrinterConfigurationId,
            request.Copies,
            request.IncludePrice,
            request.IncludeExpiryDate,
            request.IncludeWarehouse,
            request.IncludeLocation,
            request.FieldOrder,
            request.TextFont,
            request.TextFontSize,
            request.TextBold,
            request.BarcodeHeight,
            request.BarcodeWidth,
            request.BarcodeType);

        templates.Add(entity);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<LabelTemplateDto>.Success(LabelTemplateDto.FromEntity(entity));
    }
}

public sealed class UpdateLabelTemplateCommandHandler(
    IRepository<LabelTemplate> templates,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateLabelTemplateCommand, Result<LabelTemplateDto>>
{
    public async Task<Result<LabelTemplateDto>> Handle(UpdateLabelTemplateCommand request, CancellationToken ct)
    {
        var entity = await templates.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<LabelTemplateDto>.Failure("قالب الملصق غير موجود.");
        }

        entity.Update(
            request.Name,
            request.Description,
            request.TemplateType,
            request.EnabledDocumentTypes,
            request.PrinterConfigurationId,
            request.Copies,
            request.IncludePrice,
            request.IncludeExpiryDate,
            request.IncludeWarehouse,
            request.IncludeLocation,
            request.FieldOrder,
            request.TextFont,
            request.TextFontSize,
            request.TextBold,
            request.BarcodeHeight,
            request.BarcodeWidth,
            request.BarcodeType);

        if (!request.IsActive && entity.IsActive)
        {
            entity.ToggleActive();
        }
        else if (request.IsActive && !entity.IsActive)
        {
            entity.ToggleActive();
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<LabelTemplateDto>.Success(LabelTemplateDto.FromEntity(entity));
    }
}

public sealed class ToggleLabelTemplateCommandHandler(
    IRepository<LabelTemplate> templates,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ToggleLabelTemplateCommand, Result<LabelTemplateDto>>
{
    public async Task<Result<LabelTemplateDto>> Handle(ToggleLabelTemplateCommand request, CancellationToken ct)
    {
        var entity = await templates.GetByIdAsync(request.Id, ct);
        if (entity is null)
        {
            return Result<LabelTemplateDto>.Failure("قالب الملصق غير موجود.");
        }

        entity.ToggleActive();
        await unitOfWork.SaveChangesAsync(ct);

        return Result<LabelTemplateDto>.Success(LabelTemplateDto.FromEntity(entity));
    }
}