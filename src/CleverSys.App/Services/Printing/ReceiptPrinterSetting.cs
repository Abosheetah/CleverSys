using System.Text.Json;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// إعداد طابعة الريسيت — محلي على الجهاز في ملف JSON، مش في قاعدة البيانات.
/// </summary>
public interface IReceiptPrinterSetting
{
    /// <summary>اسم الطابعة المختار، أو null لو المستخدم سايبها على الافتراضية.</summary>
    string? GetPrinterName();

    Task SetPrinterNameAsync(string? printerName, CancellationToken ct = default);
}

/// <summary>ترتيب اختيار طابعة الريسيت — دالة نقية عشان تتختبر من غير ملفات.</summary>
public static class ReceiptPrinterResolver
{
    /// <summary>
    /// الترتيب: الطابعة المطلوبة مع المهمة ← الإعداد المحلي ← null (يعني الافتراضية في ويندوز).
    /// </summary>
    public static string? Resolve(string? jobPrinterName, Func<string?>? getLocalSetting)
    {
        if (!string.IsNullOrWhiteSpace(jobPrinterName))
        {
            return jobPrinterName.Trim();
        }

        var local = getLocalSetting?.Invoke()?.Trim();
        return string.IsNullOrEmpty(local) ? null : local;
    }
}

/// <summary>شكل ملف الإعدادات على القرص. أي حقول تانية بتتحفظ زي ما هي.</summary>
public sealed class PrintSettingsFile
{
    public string? ReceiptPrinterName { get; set; }
}

/// <summary>
/// بيقرا ويكتب اسم طابعة الريسيت في <c>print-settings.json</c> جوه مجلد بيانات التطبيق.
/// أي خطأ في القراءة (ملف تالف/مش موجود) بيرجع null — يعني الافتراضية، من غير ما نكسر الطباعة.
/// </summary>
public sealed class ReceiptPrinterSetting : IReceiptPrinterSetting
{
    public const string FileName = "print-settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _path;

    public ReceiptPrinterSetting()
        : this(Path.Combine(FileSystem.AppDataDirectory, FileName))
    {
    }

    public ReceiptPrinterSetting(string path)
    {
        _path = path;
    }

    public string? GetPrinterName()
    {
        var settings = ReadFile();
        var name = settings?.ReceiptPrinterName?.Trim();
        return string.IsNullOrEmpty(name) ? null : name;
    }

    public async Task SetPrinterNameAsync(string? printerName, CancellationToken ct = default)
    {
        var settings = ReadFile() ?? new PrintSettingsFile();
        settings.ReceiptPrinterName = string.IsNullOrWhiteSpace(printerName) ? null : printerName.Trim();

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(settings, JsonOptions), ct);
    }

    private PrintSettingsFile? ReadFile()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            return JsonSerializer.Deserialize<PrintSettingsFile>(File.ReadAllText(_path));
        }
        catch (Exception)
        {
            // ملف تالف أو مقفول — نكمل بالافتراضية بدل ما نرمي.
            return null;
        }
    }
}
