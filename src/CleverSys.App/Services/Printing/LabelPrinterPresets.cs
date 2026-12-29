namespace CleverSys.App.Services.Printing;

/// <summary>
/// موديل طابعة ملصقات مع أبعاد الطباعة الحقيقية بتاعته من كتالوج الشركة المصنّعة.
/// </summary>
/// <param name="Model">اسم الموديل زي ما هو مكتوب في كتالوج Xprinter.</param>
/// <param name="Dpi">دقة الرأس (نقطة/بوصة).</param>
/// <param name="PrintWidthMm">أقصى عرض طباعة فعلي بالمليمتر (مش عرض الميديا).</param>
/// <param name="GapMm">فجوة بداية مقترحة بين الملصقات — المستخدم يعدّلها على ورق عنده.</param>
public sealed record LabelPrinterPreset(string Model, int Dpi, int PrintWidthMm, int GapMm = 2)
{
    public string Display => $"{Model} — {PrintWidthMm} مم / {Dpi} dpi";
}

/// <summary>
/// موديلات Xprinter المنتشرة في مصر، بأرقام من كتالوج الشركة المصنّعة نفسها
/// (xprinter.net، صفحة المنتج لكل موديل — الأرقام في التعليقات).
///
/// الملصق بيتبعت للطابعة كصورة نقطية، فأي موديل من العيلة بيشتغل من غير كود خاص بيه:
/// الاختيار من القائمة بيملأ عرض الملصق والدقة والفجوة، والباقي (لغة الأوامر TSPL/ZPL)
/// إعداد واحد للطابعة. الموديلات اللي أرقامها مش مؤكدة من المصنّع مش موجودة في القائمة
/// (XP-426B وXP-D4601B) — تتحط يدوي كـ«مخصص» لما يتأكد عرض الطباعة بتاعها.
/// </summary>
public static class LabelPrinterPresets
{
    /// <summary>عرض ملصق مخصص — القيم اللي المستخدم كتبها بتفضل زي ما هي.</summary>
    public const int Custom = 0;

    public static IReadOnlyList<LabelPrinterPreset> All { get; } = new List<LabelPrinterPreset>
    {
        // 3 بوصة
        new("Xprinter XP-235B", 203, 56),   // xprinter.net/product/482.html — طباعة ≥56 مم، ميديا 20–60 مم
        new("Xprinter XP-360B", 203, 76),   // /product/485.html
        new("Xprinter XP-365B", 203, 76),   // /product/495.html
        new("Xprinter XP-370B", 203, 76),   // /product/481.html

        // 4 بوصة — دقة واحدة
        new("Xprinter XP-420B", 203, 108),  // /product/499.html
        new("Xprinter XP-450B", 203, 108),  // /product/488.html
        new("Xprinter XP-460B", 203, 108),  // /product/643.html
        new("Xprinter XP-480B", 203, 108),  // /product/493.html
        new("Xprinter XP-DT425B", 203, 108),// /product/497.html
        new("Xprinter XP-DT426B", 203, 108),// /product/489.html
        new("Xprinter XP-D463B", 203, 108), // /product/650.html

        // 4 بوصة — دقة 203 أو 300 (عرض الرأس بيختلف مع الدقة)
        new("Xprinter XP-470B (203 dpi)", 203, 108), // /product/492.html
        new("Xprinter XP-470B (300 dpi)", 300, 108),
        new("Xprinter XP-H400B (203 dpi)", 203, 104), // /product/469.html
        new("Xprinter XP-H400B (300 dpi)", 300, 108),
        new("Xprinter XP-H500B (203 dpi)", 203, 104), // /product/471.html
        new("Xprinter XP-H500B (300 dpi)", 300, 108),
    };

    /// <summary>يلاقي الموديل بقيمته المعروضة، أو null لو المستخدم اختار «مخصص».</summary>
    public static LabelPrinterPreset? Find(string? display) =>
        string.IsNullOrWhiteSpace(display)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Display, display.Trim(), StringComparison.Ordinal));
}
