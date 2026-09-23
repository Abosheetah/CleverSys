using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.DigitalScale;

public sealed record DigitalScaleSettingDto(
    bool IsEnabled,
    string? ScalePortName,
    int ScaleBaudRate,
    int ScaleDataBits,
    ScaleParity ScaleParity,
    ScaleStopBits ScaleStopBits,
    string? LabelPrinterPort,
    string BarcodePrefix,
    int LabelWidthMm);

public sealed record GetDigitalScaleSettingsQuery : IRequest<Result<DigitalScaleSettingDto>>;

public sealed record UpdateDigitalScaleSettingsCommand(
    bool IsEnabled,
    string? ScalePortName,
    int ScaleBaudRate,
    int ScaleDataBits,
    ScaleParity ScaleParity,
    ScaleStopBits ScaleStopBits,
    string? LabelPrinterPort,
    string? BarcodePrefix,
    int LabelWidthMm) : IRequest<Result<Unit>>;

public sealed class UpdateDigitalScaleSettingsCommandValidator : AbstractValidator<UpdateDigitalScaleSettingsCommand>
{
    private static readonly int[] AllowedBaudRates = { 1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200 };

    public UpdateDigitalScaleSettingsCommandValidator()
    {
        RuleFor(x => x.BarcodePrefix)
            .Must(prefix => !string.IsNullOrWhiteSpace(prefix) && prefix.Trim().All(char.IsAsciiDigit) && prefix.Trim().Length is >= 1 and <= 2)
            .WithMessage("بادئة الباركود يجب أن تكون رقماً واحداً أو رقمين.");

        RuleFor(x => x.ScaleBaudRate)
            .Must(rate => AllowedBaudRates.Contains(rate))
            .WithMessage("سرعة المنفذ (Baud Rate) غير مدعومة.");

        RuleFor(x => x.ScaleDataBits)
            .Must(bits => bits is 7 or 8)
            .WithMessage("عدد بتات البيانات يجب أن يكون 7 أو 8.");

        RuleFor(x => x.LabelWidthMm)
            .InclusiveBetween(40, 120)
            .WithMessage("عرض الليبل يجب أن يكون بين 40 و120 مم.");

        When(x => x.IsEnabled, () =>
        {
            RuleFor(x => x.ScalePortName)
                .NotEmpty()
                .WithMessage("حدّد منفذ الميزان (مثال: COM3) عند تفعيل الميزان الرقمي.");

            RuleFor(x => x.LabelPrinterPort)
                .NotEmpty()
                .WithMessage("حدّد منفذ طابعة الليبل عند تفعيل الميزان الرقمي.");
        });
    }
}

public sealed class GetDigitalScaleSettingsQueryHandler(
    IRepository<DigitalScaleSetting> settings,
    IUnitOfWork unitOfWork)
    : IRequestHandler<GetDigitalScaleSettingsQuery, Result<DigitalScaleSettingDto>>
{
    public async Task<Result<DigitalScaleSettingDto>> Handle(GetDigitalScaleSettingsQuery request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = DigitalScaleSetting.Create();
            settings.Add(setting);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result<DigitalScaleSettingDto>.Success(ToDto(setting));
    }

    internal static DigitalScaleSettingDto ToDto(DigitalScaleSetting setting) => new(
        setting.IsEnabled,
        setting.ScalePortName,
        setting.ScaleBaudRate,
        setting.ScaleDataBits,
        setting.ScaleParity,
        setting.ScaleStopBits,
        setting.LabelPrinterPort,
        setting.BarcodePrefix,
        setting.LabelWidthMm);
}

public sealed class UpdateDigitalScaleSettingsCommandHandler(
    IRepository<DigitalScaleSetting> settings,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateDigitalScaleSettingsCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(UpdateDigitalScaleSettingsCommand request, CancellationToken ct)
    {
        var setting = await settings.Query().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            setting = DigitalScaleSetting.Create(
                request.IsEnabled,
                request.ScalePortName,
                request.ScaleBaudRate,
                request.ScaleDataBits,
                request.ScaleParity,
                request.ScaleStopBits,
                request.LabelPrinterPort,
                request.BarcodePrefix,
                request.LabelWidthMm);
            settings.Add(setting);
        }
        else
        {
            setting.Update(
                request.IsEnabled,
                request.ScalePortName,
                request.ScaleBaudRate,
                request.ScaleDataBits,
                request.ScaleParity,
                request.ScaleStopBits,
                request.LabelPrinterPort,
                request.BarcodePrefix,
                request.LabelWidthMm);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<Unit>.Success(Unit.Value);
    }
}

/// <summary>يبني ليبل الوزن (الباركود والسعر) من وزن مقروء وسعر الصنف لكل وحدة وزن.</summary>
public static class WeighingLabelCalculator
{
    public static WeighingLabelResult Build(string? prefix, string? weightCode, string itemName, decimal weight, decimal pricePerKg)
    {
        var w = weight < 0 ? 0m : weight;
        var p = pricePerKg < 0 ? 0m : pricePerKg;
        var total = Math.Round(w * p, 2, MidpointRounding.AwayFromZero);
        var barcode = WeighingBarcode.Build(prefix, weightCode, total);

        return new WeighingLabelResult(itemName, w, p, total, barcode);
    }
}

public sealed record WeighingLabelResult(string ItemName, decimal Weight, decimal PricePerKg, decimal TotalPrice, string Barcode);
