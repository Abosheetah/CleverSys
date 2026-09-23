using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Printing.Dtos;

/// <summary>
/// إعدادات طابعة الملصقات — عرض/ارتفاع الملصق والدقة وإعدادات الاتصال (ZPL/EPL/HTTP/USB).
/// </summary>
public sealed record PrinterConfigurationDto(
    Guid Id,
    string Name,
    string ConnectionType,
    string PortOrAddress,
    int Dpi,
    int LabelWidth,
    int LabelHeight,
    int LeftMargin,
    int TopMargin,
    int RightMargin,
    int BottomMargin,
    int GapSensor,
    int FeedSpeed,
    int BurnRate,
    bool IsActive)
{
    public static PrinterConfigurationDto FromEntity(PrinterConfiguration p) => new(
        p.Id,
        p.Name,
        p.ConnectionType,
        p.PortOrAddress,
        p.Dpi,
        p.LabelWidth,
        p.LabelHeight,
        p.LeftMargin,
        p.TopMargin,
        p.RightMargin,
        p.BottomMargin,
        p.GapSensor,
        p.FeedSpeed,
        p.BurnRate,
        p.IsActive);
}

/// <summary>
/// قالب ملصق الباركود — تخطيط الحقول ونوع الترميز والمحاذاة والخطوط.
/// </summary>
public sealed record LabelTemplateDto(
    Guid Id,
    string Name,
    string Description,
    LabelTemplateType TemplateType,
    ReceiptDocumentType EnabledDocumentTypes,
    Guid? PrinterConfigurationId,
    int Copies,
    bool IncludePrice,
    bool IncludeExpiryDate,
    bool IncludeWarehouse,
    bool IncludeLocation,
    string FieldOrder,
    string TextFont,
    int TextFontSize,
    bool TextBold,
    int BarcodeHeight,
    int BarcodeWidth,
    BarcodeSymbology BarcodeType,
    int Version,
    bool IsActive)
{
    public static LabelTemplateDto FromEntity(LabelTemplate t) => new(
        t.Id,
        t.Name,
        t.Description,
        t.TemplateType,
        t.EnabledDocumentTypes,
        t.PrinterConfigurationId,
        t.Copies,
        t.IncludePrice,
        t.IncludeExpiryDate,
        t.IncludeWarehouse,
        t.IncludeLocation,
        t.FieldOrder,
        t.TextFont,
        t.TextFontSize,
        t.TextBold,
        t.BarcodeHeight,
        t.BarcodeWidth,
        t.BarcodeType,
        t.Version,
        t.IsActive);
}

/// <summary>بيانات معاينة ملصق باركود قبل الطباعة — تشمل صورة الباركود (SVG) وقالب الملصق.</summary>
public sealed record BarcodePrintPreviewDto(
    Guid EntityId,
    string EntityType,
    string BarcodeValue,
    LabelTemplateDto Template,
    int Quantity,
    string BarcodeImageDataUri);