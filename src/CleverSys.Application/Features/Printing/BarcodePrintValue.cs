namespace CleverSys.Application.Features.Printing;

/// <summary>
/// القيمة اللي تتطبع كباركود للصنف — قاعدة واحدة تستخدمها القائمة وكارت الصنف والمودال،
/// عشان ما يحصلش إن شاشة تطبع الباركود الأساسي وشاشة تطبع الكود.
/// الترتيب: الباركود الأساسي ← أول باركود ← كود الصنف.
/// </summary>
public static class BarcodePrintValue
{
    public static string For(string? primaryBarcode, string? firstBarcode, string? code)
    {
        foreach (var candidate in new[] { primaryBarcode, firstBarcode, code })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate.Trim();
            }
        }

        return string.Empty;
    }
}
