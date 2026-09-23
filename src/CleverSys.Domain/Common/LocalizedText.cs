namespace CleverSys.Domain.Common;

/// <summary>
/// نص مترجم بلغة محددة (ISO 639-1) — يستخدم لأسماء الشركة والنصوص القانونية متعددة اللغات.
/// يُخفَّز كمجموعة مملوكة (Owned) داخل الملف الشخصي / الفرع.
/// </summary>
public sealed class LocalizedText
{
    public const int MaxLength = 500;
    public const string DefaultLanguage = "ar";

    public string Language { get; private set; } = DefaultLanguage;
    public string Text { get; private set; } = string.Empty;

    /// <summary>مطلوب لـ EF Core عند تحميل المجموعة المملوكة.</summary>
    private LocalizedText()
    {
    }

    public LocalizedText(string language, string text)
    {
        Language = NormalizeLanguage(language);
        Text = NormalizeText(text);
    }

    public static LocalizedText Create(string language, string text) => new(language, text);

    public void Update(string text)
    {
        Text = NormalizeText(text);
    }

    public static string NormalizeLanguage(string language)
    {
        var normalized = string.IsNullOrWhiteSpace(language) ? DefaultLanguage : language.Trim().ToLowerInvariant();
        if (normalized.Length > 10)
        {
            throw new ArgumentException("كود اللغة غير صالح.", nameof(language));
        }

        return normalized;
    }

    private static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("نص الملف الترجمي لا يمكن أن يكون فارغاً.", nameof(text));
        }

        var trimmed = text.Trim();
        if (trimmed.Length > MaxLength)
        {
            throw new ArgumentException($"الحد الأقصى للنص هو {MaxLength} حرفاً.", nameof(text));
        }

        return trimmed;
    }
}