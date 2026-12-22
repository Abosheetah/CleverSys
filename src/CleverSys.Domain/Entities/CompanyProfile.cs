using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// الملف الشخصي للشركة (مستأجر) — صف واحد يحمل بيانات هوية الشركة متعددة اللغات،
/// الشعارات (قياسي/حراري)، بيانات الضريبة والسجل التجاري، بيانات الاتصال والعنوان،
/// النصوص القانونية في التذييل، وافتراضيات الطباعة. كل تغيير يرفع LayoutVersion
/// ويُثبت في لقطة (Snapshot) لكل مستند صادر حتى لا تتغير المستندات التاريخية.
/// </summary>
public class CompanyProfile : AuditableEntity
{
    public const string DefaultPrimaryLanguage = LocalizedText.DefaultLanguage;
    public const int TaxNumberMaxLength = 20;
    public const int RegistryNoMaxLength = 30;

    /// <summary>لغة التراجع الافتراضية عند غياب ترجمة للغة المطلوبة.</summary>
    public string PrimaryLanguage { get; private set; } = DefaultPrimaryLanguage;

    /// <summary>اللغات المفعّلة في النظام (ISO 639-1).</summary>
    public ICollection<string> EnabledLanguages { get; private set; } = [DefaultPrimaryLanguage];

    /// <summary>أسماء الشركة (مفتاح اللغة → النص).</summary>
    public ICollection<LocalizedText> Names { get; private set; } = [];

    /// <summary>نصوص التذييل القانوني متعددة اللغات.</summary>
    public ICollection<LocalizedText> LegalFooters { get; private set; } = [];

    /// <summary>نص سياسة الاستبدال/المرتجعات (اختياري) على الإيصال.</summary>
    public ICollection<LocalizedText> ReturnPolicies { get; private set; } = [];

    /// <summary>رقم التسجيل الضريبي (VAT) — مطبوع وداخل رمز QR للتحقق الإلكتروني.</summary>
    public string TaxRegistrationNumber { get; private set; } = string.Empty;

    public string? CommercialRegistrationNo { get; private set; }

    /// <summary>تاريخ إصدار السجل الضريبي — يُطبع حيث يلزم القانون عرضه.</summary>
    public DateOnly? TaxAuthorityIssueDate { get; private set; }

    public bool EInvoiceEnabled { get; private set; } = true;

    /// <summary>رمز المصدر الداخلي لدى هيئة الفوترة الإلكترونية (UUID) داخل رمز QR.</summary>
    public string? EInvoiceInternalCode { get; private set; }

    public ContactInfo? Contact { get; private set; }

    public Address? Address { get; private set; }

    public ImageAsset StandardLogo { get; private set; } = ImageAsset.Empty;

    public ImageAsset ThermalLogo { get; private set; } = ImageAsset.Empty;

    public PrintConfiguration PrintDefaults { get; private set; } = PrintConfiguration.Default;

    /// <summary>إصدار تخطيط الترويسة/التذييل — يزداد مع كل تغيير فيسجل في اللقطات.</summary>
    public int LayoutVersion { get; private set; } = 1;

    /// <summary>
    /// اسم طابعة الريسيت المثبتة في ويندوز. فاضي = الطابعة الافتراضية في ويندوز،
    /// وهو السلوك اللي كان شغال قبل ما الإعداد ده يتوجد.
    /// </summary>
    public string? ReceiptPrinterName { get; private set; }

    protected CompanyProfile()
    {
    }

    private CompanyProfile(string primaryLanguage)
    {
        PrimaryLanguage = NormalizeLanguage(primaryLanguage);
        EnabledLanguages = [PrimaryLanguage];
    }

    public static CompanyProfile Create(string primaryLanguage = DefaultPrimaryLanguage)
    {
        return new CompanyProfile(primaryLanguage);
    }

    public string ResolveName(string? language = null) => ResolveText(Names, language);

    public string ResolveLegalFooter(string? language = null) => ResolveText(LegalFooters, language);

    public string ResolveReturnPolicy(string? language = null) => ResolveText(ReturnPolicies, language);

    public const int ReceiptPrinterNameMaxLength = 150;

    /// <summary>بيحدد طابعة الريسيت؛ نص فاضي أو مسافات = ارجع للافتراضية في ويندوز.</summary>
    public void SetReceiptPrinterName(string? printerName)
    {
        var trimmed = printerName?.Trim();
        ReceiptPrinterName = string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    public void SetName(string language, string text) => SetText(Names, language, text);

    public void SetLegalFooter(string language, string text) => SetText(LegalFooters, language, text);

    public void SetReturnPolicy(string language, string text) => SetText(ReturnPolicies, language, text);

    public void RemoveReturnPolicy(string language)
    {
        var item = ReturnPolicies.FirstOrDefault(x => x.Language == NormalizeLanguage(language));
        if (item is null)
        {
            return;
        }

        ReturnPolicies.Remove(item);
        BumpLayout();
    }

    public void ReplaceNames(IEnumerable<(string Language, string Text)> values)
    {
        Names = BuildTexts(values);
        SyncEnabledLanguages();
        BumpLayout();
    }

    public void ReplaceLegalFooters(IEnumerable<(string Language, string Text)> values)
    {
        LegalFooters = BuildTexts(values);
        SyncEnabledLanguages();
        BumpLayout();
    }

    public void ReplaceReturnPolicies(IEnumerable<(string Language, string Text)> values)
    {
        ReturnPolicies = BuildTexts(values);
        SyncEnabledLanguages();
        BumpLayout();
    }

    public void SetPrimaryLanguage(string language)
    {
        var normalized = NormalizeLanguage(language);
        if (PrimaryLanguage == normalized)
        {
            return;
        }

        PrimaryLanguage = normalized;
        if (!EnabledLanguages.Contains(normalized))
        {
            EnabledLanguages.Add(normalized);
        }

        BumpLayout();
    }

    public void SetEnabledLanguages(IEnumerable<string> languages)
    {
        var valid = (languages ?? throw new ArgumentNullException(nameof(languages)))
            .Select(NormalizeLanguage)
            .Distinct()
            .ToList();

        if (valid.Count == 0 || valid.Contains(PrimaryLanguage) is false)
        {
            throw new InvalidOperationException("اللغات المفعّلة يجب أن تتضمن اللغة الأساسية على الأقل.");
        }

        EnabledLanguages = valid;
        BumpLayout();
    }

    public void SetTax(
        string taxRegistrationNumber,
        string? commercialRegistrationNo = null,
        DateOnly? taxAuthorityIssueDate = null,
        bool eInvoiceEnabled = true,
        string? eInvoiceInternalCode = null)
    {
        TaxRegistrationNumber = NormalizeTaxNumber(taxRegistrationNumber);
        CommercialRegistrationNo = NormalizeOptionalCode(commercialRegistrationNo, RegistryNoMaxLength);

        if (taxAuthorityIssueDate is not null && taxAuthorityIssueDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new ArgumentException("تاريخ إصدار السجل الضريبي لا يمكن أن يكون في المستقبل.", nameof(taxAuthorityIssueDate));
        }

        TaxAuthorityIssueDate = taxAuthorityIssueDate;
        EInvoiceEnabled = eInvoiceEnabled;
        EInvoiceInternalCode = NormalizeOptionalCode(eInvoiceInternalCode, 36);

        BumpLayout();
    }

    public void SetContact(ContactInfo? contact)
    {
        Contact = contact is null ? null : new ContactInfo(
            NormalizeNullable(contact.Address, 300),
            NormalizeNullable(contact.City, 150),
            NormalizeNullable(contact.Phone, 50),
            NormalizeNullable(contact.Mobile, 50));
        BumpLayout();
    }

    public void SetAddress(Address? address)
    {
        Address = address;
        BumpLayout();
    }

    public void SetStandardLogo(ImageAsset logo)
    {
        StandardLogo = logo;
        BumpLayout();
    }

    public void SetThermalLogo(ImageAsset logo)
    {
        ThermalLogo = logo;
        BumpLayout();
    }

    public void SetPrintDefaults(PrintConfiguration configuration)
    {
        PrintDefaults = configuration;
        BumpLayout();
    }

    private void SetText(ICollection<LocalizedText> collection, string language, string text)
    {
        var normalizedLanguage = NormalizeLanguage(language);
        var existing = collection.FirstOrDefault(x => x.Language == normalizedLanguage);
        if (existing is not null)
        {
            existing.Update(text);
        }
        else
        {
            collection.Add(LocalizedText.Create(normalizedLanguage, text));
        }

        if (!EnabledLanguages.Contains(normalizedLanguage))
        {
            EnabledLanguages.Add(normalizedLanguage);
        }

        BumpLayout();
    }

    private static string ResolveText(ICollection<LocalizedText> collection, string? language)
    {
        var requested = string.IsNullOrWhiteSpace(language) ? null : NormalizeLanguage(language);

        var direct = requested is not null
            ? collection.FirstOrDefault(x => x.Language == requested)
            : null;

        var primary = collection.FirstOrDefault(x => x.Language == DefaultPrimaryLanguage);
        return direct?.Text ?? primary?.Text ?? collection.FirstOrDefault()?.Text ?? string.Empty;
    }

    private void BumpLayout()
    {
        LayoutVersion++;
        RaiseDomainEvent(new CompanyProfileChangedDomainEvent(Id, LayoutVersion));
        Touch();
    }

    private static List<LocalizedText> BuildTexts(IEnumerable<(string Language, string Text)> values)
    {
        var list = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
        return list
            .Select(v => LocalizedText.Create(LocalizedText.NormalizeLanguage(v.Language), v.Text))
            .ToList();
    }

    private void SyncEnabledLanguages()
    {
        var languages = Names.Select(n => n.Language)
            .Concat(LegalFooters.Select(f => f.Language))
            .Concat(ReturnPolicies.Select(r => r.Language))
            .Append(PrimaryLanguage)
            .Distinct()
            .ToList();

        EnabledLanguages = languages;
    }

    private static string NormalizeLanguage(string language) => LocalizedText.NormalizeLanguage(language);

    private static string NormalizeTaxNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("رقم التسجيل الضريبي مطلوب.", nameof(value));
        }

        var normalized = new string(value.Where(c => char.IsAsciiLetterOrDigit(c)).Select(c => char.ToUpperInvariant(c)).ToArray());
        if (normalized.Length is < 6 or > TaxNumberMaxLength)
        {
            throw new ArgumentException($"رقم التسجيل الضريبي يجب أن يكون بين 6 و {TaxNumberMaxLength} حرفاً/رقماً.", nameof(value));
        }

        return normalized;
    }

    private static string? NormalizeOptionalCode(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new ArgumentException($"الحد الأقصى {maxLength} حرفاً.", nameof(value));
        }

        return normalized;
    }

    private static string? NormalizeNullable(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new ArgumentException($"الحد الأقصى {maxLength} حرفاً.", nameof(value));
        }

        return normalized;
    }
}
