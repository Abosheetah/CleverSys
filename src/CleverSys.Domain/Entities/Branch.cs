using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// فرع الشركة — يحمل بيانات هوية/عنوان/ضريبة إضافية للفروع المتعددة، مع نصوص
/// ترويسة وتذييل اختيارية (Overrides) تعلو إعدادات الشركة عند الطباعة لمنسوبي الفرع.
/// يُحل الفرع من المخزن المرتبط بالفاتورة عند توليد الإيصال.
/// </summary>
public class Branch : AuditableEntity
{
    public const int CodeMaxLength = 30;

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid CompanyProfileId { get; private set; }
    public bool IsActive { get; private set; } = true;

    public string? TaxRegistrationNumber { get; private set; }
    public string? CommercialRegistrationNo { get; private set; }

    public ContactInfo? Contact { get; private set; }
    public Address? Address { get; private set; }

    public ICollection<LocalizedText> HeaderOverrides { get; private set; } = [];
    public ICollection<LocalizedText> FooterOverrides { get; private set; } = [];

    /// <summary>إصدار تخطيط ترويسة/تذييل الفرع — يُسجَّل مع مهمة الطباعة لثبات إعادة الطباعة.</summary>
    public int LayoutVersion { get; private set; } = 1;

    protected Branch()
    {
    }

    private Branch(string code, string name, Guid companyProfileId)
    {
        Code = code;
        Name = name;
        CompanyProfileId = companyProfileId;
    }

    public static Branch Create(string code, string name, Guid companyProfileId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (companyProfileId == Guid.Empty)
        {
            throw new ArgumentException("الفرع يتطلب ملف شركة.", nameof(companyProfileId));
        }

        if (code.Trim().Length > CodeMaxLength)
        {
            throw new ArgumentException($"كود الفرع لا يتجاوز {CodeMaxLength} حرفاً.", nameof(code));
        }

        return new Branch(code.Trim(), name.Trim(), companyProfileId);
    }

    public void Update(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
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

    public void SetTax(string? taxRegistrationNumber, string? commercialRegistrationNo = null)
    {
        TaxRegistrationNumber = NormalizeOptionalCode(taxRegistrationNumber, 20);
        CommercialRegistrationNo = NormalizeOptionalCode(commercialRegistrationNo, 30);
        BumpLayout();
    }

    public void SetHeaderOverride(string language, string text) => SetOverride(HeaderOverrides, language, text);

    public void SetFooterOverride(string language, string text) => SetOverride(FooterOverrides, language, text);

    public void RemoveHeaderOverride(string language) => RemoveOverride(HeaderOverrides, language);

    public void RemoveFooterOverride(string language) => RemoveOverride(FooterOverrides, language);

    public string ResolveHeaderOverride(string? language = null) => ResolveText(HeaderOverrides, language);

    public string ResolveFooterOverride(string? language = null) => ResolveText(FooterOverrides, language);

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        BumpLayout();
    }

    public void ReplaceHeaderOverrides(IEnumerable<(string Language, string Text)> values)
    {
        HeaderOverrides = BuildOverrides(values);
        BumpLayout();
    }

    public void ReplaceFooterOverrides(IEnumerable<(string Language, string Text)> values)
    {
        FooterOverrides = BuildOverrides(values);
        BumpLayout();
    }

    private static List<LocalizedText> BuildOverrides(IEnumerable<(string Language, string Text)> values)
    {
        var list = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
        return list
            .Select(v => LocalizedText.Create(LocalizedText.NormalizeLanguage(v.Language), v.Text))
            .ToList();
    }

    private static void SetOverride(ICollection<LocalizedText> collection, string language, string text)
    {
        var normalizedLanguage = LocalizedText.NormalizeLanguage(language);
        var existing = collection.FirstOrDefault(x => x.Language == normalizedLanguage);
        if (existing is not null)
        {
            existing.Update(text);
        }
        else
        {
            collection.Add(LocalizedText.Create(normalizedLanguage, text));
        }
    }

    private static void RemoveOverride(ICollection<LocalizedText> collection, string language)
    {
        var normalizedLanguage = LocalizedText.NormalizeLanguage(language);
        var item = collection.FirstOrDefault(x => x.Language == normalizedLanguage);
        if (item is not null)
        {
            collection.Remove(item);
        }
    }

    private void BumpLayout()
    {
        LayoutVersion++;
        Touch();
    }

    private static string ResolveText(ICollection<LocalizedText> collection, string? language)
    {
        var requested = string.IsNullOrWhiteSpace(language) ? null : LocalizedText.NormalizeLanguage(language);
        var direct = requested is not null ? collection.FirstOrDefault(x => x.Language == requested) : null;
        return direct?.Text ?? collection.FirstOrDefault()?.Text ?? string.Empty;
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