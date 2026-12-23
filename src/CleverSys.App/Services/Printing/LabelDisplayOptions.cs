namespace CleverSys.App.Services.Printing;

/// <summary>محاذاة نص الملصق.</summary>
public enum LabelTextAlignment
{
    Right = 0,
    Center = 1,
    Left = 2,
}

/// <summary>ألوان الملصق.</summary>
public enum LabelColor
{
    White = 0,
    Black = 1,
}

/// <summary>
/// شكل الملصق من ناحية العرض: المحاذاة والخلفية ولون الخط.
/// بيتحفظ في print-settings.json (مفيش تغيير في قاعدة البيانات) وبيتطبق في الرندرر.
/// </summary>
public sealed record LabelDisplayOptions(
    LabelTextAlignment Alignment = LabelTextAlignment.Right,
    LabelColor Background = LabelColor.White,
    LabelColor Foreground = LabelColor.Black)
{
    public static LabelDisplayOptions Default { get; } = new();

    /// <summary>بيقرا القيم من نص — أي قيمة غلط بترجع للافتراضي بدل ما ترمي.</summary>
    public static LabelDisplayOptions Parse(string? alignment, string? background, string? foreground) => new(
        ParseEnum(alignment, LabelTextAlignment.Right),
        ParseEnum(background, LabelColor.White),
        ParseEnum(foreground, LabelColor.Black));

    private static T ParseEnum<T>(string? value, T fallback)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) ? parsed : fallback;
}
