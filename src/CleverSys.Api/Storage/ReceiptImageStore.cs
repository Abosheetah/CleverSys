using Microsoft.Extensions.Hosting;

namespace CleverSys.Api.Storage;

/// <summary>
/// تخزين صور إيصالات المصاريف على جهاز الخدمة: ملف لكل مصروف في مجلد قابل للتعديل
/// من الإعدادات (CleverSysApi:ReceiptImageFolder). مفيش صور في قاعدة البيانات.
/// </summary>
public sealed class ReceiptImageStore
{
    public const long MaxBytes = 5L * 1024 * 1024;

    private static readonly string[] AllowedTypes = ["image/jpeg", "image/jpg", "image/png", "image/webp"];

    private readonly string _folder;

    public ReceiptImageStore(IConfiguration configuration, IHostEnvironment environment)
    {
        var folder = configuration["CleverSysApi:ReceiptImageFolder"];
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = "receipt-images";
        }

        _folder = Path.IsPathRooted(folder)
            ? folder
            : Path.Combine(environment.ContentRootPath, folder);
    }

    public static bool IsAllowedContentType(string? contentType) =>
        !string.IsNullOrWhiteSpace(contentType)
        && AllowedTypes.Contains(contentType.Trim().ToLowerInvariant());

    public static string ExtensionFor(string contentType) => contentType.Trim().ToLowerInvariant() switch
    {
        "image/png" => ".png",
        "image/webp" => ".webp",
        _ => ".jpg",
    };

    /// <summary>حفظ الصورة وترجيع اسم الملف اللي بيتخزن في قاعدة البيانات.</summary>
    public async Task<string> SaveAsync(Guid expenseId, string contentType, Stream content, CancellationToken ct)
    {
        Directory.CreateDirectory(_folder);

        var fileName = $"{expenseId:N}{ExtensionFor(contentType)}";
        var fullPath = Path.Combine(_folder, fileName);

        await using (var target = File.Create(fullPath))
        {
            await content.CopyToAsync(target, ct);
        }

        return fileName;
    }

    /// <summary>قراءة صورة محفوظة — null لو الملف مش موجود.</summary>
    public async Task<byte[]?> ReadAsync(string storedName, CancellationToken ct)
    {
        var safeName = Path.GetFileName(storedName);
        var fullPath = Path.Combine(_folder, safeName);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(fullPath, ct);
    }
}
