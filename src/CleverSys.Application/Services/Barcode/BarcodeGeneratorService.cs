using CleverSys.Domain.Entities;

namespace CleverSys.Application.Services.Barcode;

/// <summary>
/// خدمة توليد الباركود — تدعم الرموز الشائعة وتوفر قيم الباركود بناءً على كيانات النظام.
/// يتم توليد الصورة النهائية للباركود عبر قوالب QWeb/ZPL/EPV في طبقة العرض.
/// </summary>
public interface IBarcodeGeneratorService
{
    /// <summary>
    /// generates a canonical barcode value from an entity identifier (SKU, Serial, Batch, AssetTag, Location).
    /// </summary>
    /// <param name="entityType">Type of entity: "Item", "SerialNumber", "BatchNumber", "AssetTag", "LocationCode".</param>
    /// <param name="entityId">The entity ID.</param>
    /// <returns>The barcode value string suitable for rendering in a label template.</returns>
    string GenerateBarcodeValue(string entityType, Guid entityId);

    /// <summary>
    /// Prepares a print payload containing the barcode representation
    /// suitable for inclusion in a ZPL/EPL label template or HTML/SVG label.
    /// </summary>
    /// <param name="value">The barcode value.</param>
    /// <param name="symbology">The barcode symbology (Code128, EAN13, QRCode, DataMatrix).</param>
    /// <param name="labelWidth">Label width in mm.</param>
    /// <param name="labelHeight">Label height in mm.</param>
    /// <param includeText>Whether to include human-readable text below the barcode.</param>
    /// <returns>Print payload data (JSON with barcode details and positioning).</returns>
    BarcodePrintPayload PreparePrintPayload(string value, BarcodeSymbology symbology, int labelWidth, int labelHeight, bool includeText = true);
}

/// <summary>
/// حمولة بيانات الباركود للطباعة - تحتوي على كل المعلومات اللازمة لعرض الباركود في القالب.
/// </summary>
public sealed record BarcodePrintPayload
{
    /// <summary>
    /// قيمة الباركود (SKU، رقم تسلسلي، إلخ).
    /// </summary>
    public string BarcodeValue { get; init; } = string.Empty;

    /// <summary>
    /// نوع ترميز الباركود.
    /// </summary>
    public BarcodeSymbology Symbology { get; init; } = BarcodeSymbology.Code128;

    /// <summary>
    /// عرض الملصق بالمليمترات.
    /// </summary>
    public int LabelWidth { get; init; }

    /// <summary>
    /// ارتفاع الملصق بالمليمترات.
    /// </summary>
    public int LabelHeight { get; init; }

    /// <summary>
    /// هل يشمل نصًا توضيحيًا تحت الباركود.
    /// </summary>
    public bool IncludeText { get; init; }

    /// <summary>
    /// موقع X للباركود بالمليمترات (من حافة الملصق).
    /// </summary>
    public float BarcodeX { get; init; }

    /// <summary>
    /// موقع Y للباركود بالمليمترات (من حافة الملصق).
    /// </summary>
    public float BarcodeY { get; init; }

    /// <summary>
    /// ارتفاع الباركود بالمضاعف (Height multiplier).
    /// </summary>
    public int BarcodeHeight { get; init; } = 50;

    /// <summary>
    /// عرض الباركود بالمضاعف (Width multiplier).
    /// </summary>
    public int BarcodeWidth { get; init; } = 2;
}

/// <summary>
/// خدمة توليد الباركود الفعلية.
/// </summary>
public sealed class BarcodeGeneratorService : IBarcodeGeneratorService
{
    public string GenerateBarcodeValue(string entityType, Guid entityId)
    {
        return entityType switch
        {
            "Item" => entityId.ToString(),
            "SerialNumber" => entityId.ToString(),
            "BatchNumber" => entityId.ToString(),
            "AssetTag" => entityId.ToString(),
            "LocationCode" => entityId.ToString(),
            _ => entityId.ToString()
        };
    }

    public BarcodePrintPayload PreparePrintPayload(string value, BarcodeSymbology symbology, int labelWidth, int labelHeight, bool includeText = true)
    {
        // Calculate positioning based on label dimensions
        var barcodeHeight = includeText ? 30 : 15;
        var topMargin = includeText ? 8 : 2;

        return new BarcodePrintPayload
        {
            BarcodeValue = value,
            Symbology = symbology,
            LabelWidth = labelWidth,
            LabelHeight = labelHeight,
            IncludeText = includeText,
            BarcodeX = 5f, // Left margin
            BarcodeY = topMargin,
            BarcodeHeight = barcodeHeight,
            BarcodeWidth = symbology == BarcodeSymbology.Code128 ? 2 : 1
        };
    }
}