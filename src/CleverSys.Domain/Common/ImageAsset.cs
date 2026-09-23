namespace CleverSys.Domain.Common;

/// <summary>
/// أصل صورة (شعار) مخزّن داخل الملف الشخصي — محتوى الصورة ببايتات + بيانات وصفية
/// (النوع، الملف، الأبعاد، وجود شفافية). سجل واحد لكل استخدام شعار:
/// شعار قياسي (ملون للتقارير/A4) وشعار حراري (عالي التباين، جاهز للتحويل إلى أحادي اللون).
/// </summary>
public sealed record ImageAsset(
    byte[]? Content,
    string FileName,
    string ContentType,
    int Width,
    int Height,
    bool HasAlpha) : ValueObject
{
    public const int MaxSizeBytes = 1_048_576;

    public static readonly ImageAsset Empty = new(null, string.Empty, "image/png", 0, 0, false);

    public bool IsEmpty => Content is null || Content.Length == 0;

    public static ImageAsset Create(
        byte[] content,
        string fileName,
        string contentType,
        int width,
        int height,
        bool hasAlpha)
    {
        if (content is null || content.Length == 0)
        {
            throw new ArgumentException("محتوى الصورة لا يمكن أن يكون فارغاً.", nameof(content));
        }

        if (content.Length > MaxSizeBytes)
        {
            throw new ArgumentException($"حجم الصورة يتجاوز الحد الأقصى ({MaxSizeBytes / 1024} كيلوبايت).", nameof(content));
        }

        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException("أبعاد الصورة غير صالحة.");
        }

        var normalizedType = string.IsNullOrWhiteSpace(contentType) ? "image/png" : contentType.Trim().ToLowerInvariant();

        return new ImageAsset(content, fileName.Trim(), normalizedType, width, height, hasAlpha);
    }
}