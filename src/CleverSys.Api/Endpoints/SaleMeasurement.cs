namespace CleverSys.Api.Endpoints;

/// <summary>
/// نوع القياس اللي الكاشير بيدخل بيه الكمية في شاشة البيع:
/// وزن (كيلو/جرام)، طول (متر/سنتيمتر)، أو عدد (قطعة/عبوة).
/// الشاشة بتستخدم النوع عشان تسمّي خانة الإدخال وتظبط عدد الخانات العشرية،
/// والسيرفر بيستخدمه عشان يقرّب الكمية قبل الحفظ — نفس القاعدة في الاتنين.
/// </summary>
public static class SaleMeasurement
{
    public const string Weight = "weight";
    public const string Length = "length";
    public const string Count = "count";

    private static readonly string[] WeightWords = ["كجم", "كج", "كيلو", "جرام", "جم", "kg", "gram"];
    private static readonly string[] LengthWords = ["متر", "سم", "سنتيمتر", "meter", "cm"];

    /// <summary>نوع القياس من اسم الوحدة وعلامة الوزن على الصنف.</summary>
    public static string Kind(string? unitName, bool isWeighed)
    {
        if (isWeighed)
        {
            return Weight;
        }

        var name = (unitName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return Count;
        }

        if (WeightWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            return Weight;
        }

        return LengthWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))
            ? Length
            : Count;
    }

    /// <summary>عدد الخانات العشرية المسموحة: ٣ للوزن (الجرام)، ٢ للطول (السنتيمتر)، ٠ للعدد.</summary>
    public static int Decimals(string kind) => kind switch
    {
        Weight => 3,
        Length => 2,
        _ => 0,
    };

    /// <summary>تقريب الكمية لنوع القياس — نص عدّ للعربي (AwayFromZero) زي باقي الحسابات.</summary>
    public static decimal RoundQuantity(decimal quantity, string kind) =>
        Math.Round(quantity, Decimals(kind), MidpointRounding.AwayFromZero);

    /// <summary>اسم الوحدة اللي يظهر للكاشير جنب الكمية.</summary>
    public static string Label(string kind) => kind switch
    {
        Weight => "كجم",
        Length => "متر",
        _ => "قطعة",
    };
}
