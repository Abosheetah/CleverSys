using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// قالب إيصال/فاتورة — يعرّف أبعاد الورق ونظام الطباعة ومجموعة المستندات المغطاة
/// ومفاتيح المناطق الديناميكية (شعار/QR/كاشير/عميل/بنود الدفع/تذييل...).
/// يُنسَّخ لكل مستند صادر كـ TemplateVersion في اللقطة التاريخية.
/// </summary>
public class ReceiptTemplate : AuditableEntity
{
    public const int NameMaxLength = 150;
    public const int MaxCopies = 5;

    public string Name { get; private set; } = string.Empty;
    public ReceiptTemplateType TemplateType { get; private set; }
    public ReceiptEncoding Encoding { get; private set; }
    public int PaperWidthMm { get; private set; }

    /// <summary>الحد الأقصى للمحارف في السطر الواحد (ميزانية المحارف لقالب حراري).</summary>
    public int MaxCharsPerLine { get; private set; }

    /// <summary>اتجاه النص في القالب (صحيح = RTL).</summary>
    public bool IsRtl { get; private set; } = true;

    /// <summary>مستندات يفترضها القالب — Flag mask من ReceiptDocumentType.</summary>
    public long EnabledDocumentTypes { get; private set; }

    public bool ShowLogo { get; private set; } = true;
    public bool ShowQr { get; private set; } = true;
    public bool ShowCashier { get; private set; } = true;
    public bool ShowCustomer { get; private set; } = true;
    public bool ShowTender { get; private set; } = true;
    public bool ShowFooter { get; private set; } = true;
    public bool ShowExchangeRate { get; private set; } = true;

    public int Copies { get; private set; } = PrintConfiguration.DefaultCopiesValue;

    public int Version { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;

    /// <summary>قالب نظام لا يُحذف منطقياً ويبقى كمرجع للقوالب الفارغة.</summary>
    public bool IsSystemTemplate { get; private set; }

    protected ReceiptTemplate()
    {
    }

    private ReceiptTemplate(
        string name,
        ReceiptTemplateType templateType,
        ReceiptEncoding encoding,
        int paperWidthMm,
        int maxCharsPerLine,
        bool isSystemTemplate)
    {
        Name = name;
        TemplateType = templateType;
        Encoding = encoding;
        PaperWidthMm = paperWidthMm;
        MaxCharsPerLine = maxCharsPerLine;
        EnabledDocumentTypes = (long)ReceiptDocumentType.All;
        IsSystemTemplate = isSystemTemplate;
    }

    public static ReceiptTemplate Create(
        string name,
        ReceiptTemplateType templateType,
        ReceiptDocumentType enabledDocumentTypes = ReceiptDocumentType.All,
        bool isSystemTemplate = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > NameMaxLength)
        {
            throw new ArgumentException($"اسم القالب لا يتجاوز {NameMaxLength} حرفاً.", nameof(name));
        }

        return new ReceiptTemplate(
            name.Trim(),
            templateType,
            EncodingFor(templateType),
            PaperWidthFor(templateType),
            MaxCharsFor(templateType),
            isSystemTemplate)
        {
            EnabledDocumentTypes = (long)enabledDocumentTypes,
        };
    }

    public void Update(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > NameMaxLength)
        {
            throw new ArgumentException($"اسم القالب لا يتجاوز {NameMaxLength} حرفاً.", nameof(name));
        }

        Name = name.Trim();
        BumpVersion();
    }

    public void ConfigureLayout(
        bool showLogo,
        bool showQr,
        bool showCashier,
        bool showCustomer,
        bool showTender,
        bool showFooter,
        bool showExchangeRate,
        bool isRtl,
        int copies)
    {
        if (copies is < 1 or > MaxCopies)
        {
            throw new ArgumentException($"عدد النسخ يجب أن يكون بين 1 و {MaxCopies}.", nameof(copies));
        }

        ShowLogo = showLogo;
        ShowQr = showQr;
        ShowCashier = showCashier;
        ShowCustomer = showCustomer;
        ShowTender = showTender;
        ShowFooter = showFooter;
        ShowExchangeRate = showExchangeRate;
        IsRtl = isRtl;
        Copies = copies;
        BumpVersion();
    }

    public void ActivateFor(ReceiptDocumentType documentType)
    {
        EnabledDocumentTypes |= (long)documentType;
        BumpVersion();
    }

    public void DeactivateFor(ReceiptDocumentType documentType)
    {
        EnabledDocumentTypes &= ~(long)documentType;
        BumpVersion();
    }

    public void SetEnabledDocumentTypes(ReceiptDocumentType documentTypes)
    {
        if (documentTypes == ReceiptDocumentType.None)
        {
            throw new ArgumentException("القالب يجب أن يغطي مستنداً واحداً على الأقل.", nameof(documentTypes));
        }

        EnabledDocumentTypes = (long)documentTypes & (long)ReceiptDocumentType.All;
        BumpVersion();
    }

    public bool Supports(ReceiptDocumentType documentType) =>
        ((long)documentType & EnabledDocumentTypes) == (long)documentType && documentType != ReceiptDocumentType.None;

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        BumpVersion();
    }

    private void BumpVersion()
    {
        Version++;
        Touch();
    }

    private static ReceiptEncoding EncodingFor(ReceiptTemplateType type) =>
        type is ReceiptTemplateType.A4TaxInvoice or ReceiptTemplateType.A4Simplified
            ? ReceiptEncoding.Pdf
            : ReceiptEncoding.EscPos;

    private static int PaperWidthFor(ReceiptTemplateType type) => type switch
    {
        ReceiptTemplateType.Thermal58 => 58,
        ReceiptTemplateType.Thermal80 => 80,
        ReceiptTemplateType.A4TaxInvoice => 210,
        ReceiptTemplateType.A4Simplified => 210,
        _ => 80,
    };

    private static int MaxCharsFor(ReceiptTemplateType type) => type switch
    {
        ReceiptTemplateType.Thermal58 => 42,
        ReceiptTemplateType.Thermal80 => 48,
        ReceiptTemplateType.A4TaxInvoice => 200,
        ReceiptTemplateType.A4Simplified => 200,
        _ => 48,
    };
}