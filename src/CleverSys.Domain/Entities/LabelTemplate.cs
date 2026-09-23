using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// نموذج تخطيط ملصق الباركود — يحدد disposition الحقول (الباركود، الاسم، السعر، تاريخ الانتهاء)
/// وأبعاد الملصق والخطوط والترتيب للطباعة على طابعة حرارية.
/// يمكن للمستخدم تخصيص قالب لكل صنف أو فئة أو مستند.
/// </summary>
public class LabelTemplate : AuditableEntity
{
    public const int NameMaxLength = 100;

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    /// <summary>
    /// نوع القالب: ZPL (لغة أمر الطابعة)، EPL، أو SVG/HTML للعرض المسبق.
    /// </summary>
    public LabelTemplateType TemplateType { get; private set; }

    /// <summary>
    /// الأعلام التي يغطيها هذا القالب من أنواع المستندات (فاتورة، incoming، etc.).
    /// </summary>
    public ReceiptDocumentType EnabledDocumentTypes { get; private set; } = ReceiptDocumentType.None;

    /// <summary>
    /// الطابعة المخصصة — null يعني أنه يمكن استخدامها مع أي طابعة مُحددة في وقت الطباعة.
    /// </summary>
    public Guid? PrinterConfigurationId { get; private set; }

    /// <summary>
    /// عدد النسخ الافتراضي للقالب.
    /// </summary>
    public int Copies { get; private set; } = 1;

    /// <summary>
    /// هل يتضمن القالب حقل السعر؟.
    /// </summary>
    public bool IncludePrice { get; private set; } = false;

    /// <summary>
    /// هل يتضمن القالب حقل تاريخ الانتهاء؟.
    /// </summary>
    public bool IncludeExpiryDate { get; private set; } = false;

    /// <summary>
    /// هل يتضمن القاسم حقل المستودع؟.
    /// </summary>
    public bool IncludeWarehouse { get; private set; } = false;

    /// <summary>
    /// هل يتضمن القالب حقل الموقع (Location)؟.
    /// </summary>
    public bool IncludeLocation { get; private set; } = false;

    /// <summary>
    /// ترتيب الحقول في الملصق (1 = أولوية أعلى/في الأعلى).
    /// </summary>
    public string FieldOrder { get; private set; } = "barcode,name,price,expiry,warehouse,location";

    /// <summary>
    /// خط النص تحت الباركود.
    /// </summary>
    public string TextFont { get; private set; } = "Arial";

    public int TextFontSize { get; private set; } = 10;

    public bool TextBold { get; private set; } = false;

    /// <summary>
    /// تقييم الباركود (Height multiplier).
    /// </summary>
    public int BarcodeHeight { get; private set; } = 50;

    /// <summary>
    /// تقييم العرض (Width multiplier) للباركود أحادي البعد.
    /// </summary>
    public int BarcodeWidth { get; private set; } = 2;

    /// <summary>
    /// نوع الباركود: Code128, EAN13, QRCode, DataMatrix.
    /// </summary>
    public BarcodeSymbology BarcodeType { get; private set; } = BarcodeSymbology.Code128;

    public bool IsActive { get; private set; } = true;

    /// <summary>إصدار التخطيط — يزداد مع كل تعديل لحفظ لقطة في مهمة الطباعة.</summary>
    public int Version { get; private set; } = 1;

    public LabelTemplate()
    {
    }

    private LabelTemplate(
        string name,
        string description,
        LabelTemplateType templateType,
        ReceiptDocumentType enabledDocumentTypes,
        Guid? printerConfigurationId,
        int copies,
        bool includePrice,
        bool includeExpiryDate,
        bool includeWarehouse,
        bool includeLocation,
        string fieldOrder,
        string textFont,
        int textFontSize,
        bool textBold,
        int barcodeHeight,
        int barcodeWidth,
        BarcodeSymbology barcodeType)
    {
        Name = name;
        Description = description;
        TemplateType = templateType;
        EnabledDocumentTypes = enabledDocumentTypes;
        PrinterConfigurationId = printerConfigurationId;
        Copies = copies;
        IncludePrice = includePrice;
        IncludeExpiryDate = includeExpiryDate;
        IncludeWarehouse = includeWarehouse;
        IncludeLocation = includeLocation;
        FieldOrder = fieldOrder;
        TextFont = textFont;
        TextFontSize = textFontSize;
        TextBold = textBold;
        BarcodeHeight = barcodeHeight;
        BarcodeWidth = barcodeWidth;
        BarcodeType = barcodeType;
    }

    public static LabelTemplate Create(
        string name,
        string description,
        LabelTemplateType templateType,
        ReceiptDocumentType enabledDocumentTypes = ReceiptDocumentType.None,
        Guid? printerConfigurationId = null,
        int copies = 1,
        bool includePrice = false,
        bool includeExpiryDate = false,
        bool includeWarehouse = false,
        bool includeLocation = false,
        string fieldOrder = "barcode,name,price,expiry,warehouse,location",
        string textFont = "Arial",
        int textFontSize = 10,
        bool textBold = false,
        int barcodeHeight = 50,
        int barcodeWidth = 2,
        BarcodeSymbology barcodeType = BarcodeSymbology.Code128)
    {
        return new LabelTemplate(
            name,
            description,
            templateType,
            enabledDocumentTypes,
            printerConfigurationId,
            copies,
            includePrice,
            includeExpiryDate,
            includeWarehouse,
            includeLocation,
            fieldOrder,
            textFont,
            textFontSize,
            textBold,
            barcodeHeight,
            barcodeWidth,
            barcodeType);
    }

    public void Update(
        string name,
        string description,
        LabelTemplateType templateType,
        ReceiptDocumentType enabledDocumentTypes,
        Guid? printerConfigurationId,
        int copies,
        bool includePrice,
        bool includeExpiryDate,
        bool includeWarehouse,
        bool includeLocation,
        string fieldOrder,
        string textFont,
        int textFontSize,
        bool textBold,
        int barcodeHeight,
        int barcodeWidth,
        BarcodeSymbology barcodeType)
    {
        Name = NormalizeName(name);
        Description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();
        TemplateType = templateType;
        EnabledDocumentTypes = enabledDocumentTypes;
        PrinterConfigurationId = printerConfigurationId;
        Copies = Math.Clamp(copies, 1, 5);
        IncludePrice = includePrice;
        IncludeExpiryDate = includeExpiryDate;
        IncludeWarehouse = includeWarehouse;
        IncludeLocation = includeLocation;
        FieldOrder = string.IsNullOrWhiteSpace(fieldOrder) ? "barcode,name,price,expiry,warehouse,location" : fieldOrder.Trim();
        TextFont = string.IsNullOrWhiteSpace(textFont) ? "Arial" : textFont.Trim();
        TextFontSize = Math.Clamp(textFontSize, 6, 72);
        TextBold = textBold;
        BarcodeHeight = Math.Clamp(barcodeHeight, 10, 300);
        BarcodeWidth = Math.Clamp(barcodeWidth, 1, 10);
        BarcodeType = barcodeType;
        Version++;
        Touch();
    }

    public void ToggleActive()
    {
        IsActive = !IsActive;
        Version++;
        Touch();
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("اسم القالب مطلوب.", nameof(name));
        }

        var trimmed = name.Trim();
        return trimmed.Length > NameMaxLength ? trimmed[..NameMaxLength] : trimmed;
    }
}

/// <summary>
/// نوع نموذج تخطيط الملصق.
/// </summary>
public enum LabelTemplateType
{
    ZPL = 1, // لغة أمر الطابعة (Zebra, TSC, Honeywell)
    EPL = 2, // لغة أمر الطابعة المحسنة
    SVG = 3, // رسوميات متجهة للمعاينة في المتصفح
    HTML = 4 // HTML للمعاينة المرنة
}

/// <summary>
/// نوع ترميز الباركود.
/// </summary>
public enum BarcodeSymbology
{
    Code128 = 1,
    EAN13 = 2,
    QRCode = 3,
    DataMatrix = 4
}