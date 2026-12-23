using System.Text.Json;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// إعدادات الطابعات — محلية على الجهاز في ملف JSON، مش في قاعدة البيانات.
/// </summary>
public interface IReceiptPrinterSetting
{
    /// <summary>اسم طابعة الإيصالات، أو null لو المستخدم سايبها على الافتراضية.</summary>
    string? GetPrinterName();

    Task SetPrinterNameAsync(string? printerName, CancellationToken ct = default);

    /// <summary>اسم طابعة لنوع طباعة معيّن (receipt / barcode / a5 / a4).</summary>
    string? GetPrinterName(string printKind);

    Task SetPrinterNameAsync(string printKind, string? printerName, CancellationToken ct = default);

    /// <summary>شكل الملصق (محاذاة وألوان). أي خطأ في الملف بيرجع الافتراضي.</summary>
    LabelDisplayOptions GetLabelDisplay();

    Task SetLabelDisplayAsync(LabelDisplayOptions options, CancellationToken ct = default);
}

/// <summary>أنواع الطباعة اللي ليها طابعة خاصة — زوّد هنا لما نضيف نوع جديد.</summary>
public static class PrintKinds
{
    public const string Receipt = "receipt";
    public const string Barcode = "barcode";
    public const string A5 = "a5";
    public const string A4 = "a4";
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
    /// <summary>الطابعة لكل نوع طباعة. المفتاح من <see cref="PrintKinds"/>.</summary>
    public Dictionary<string, string?> Printers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>الشكل القديم (طابعة الإيصالات لوحدها) — بيتقرا للتوافق.</summary>
    public string? ReceiptPrinterName { get; set; }

    /// <summary>شكل الملصق: المحاذاة وألوان الخلفية والخط.</summary>
    public LabelDisplaySettings? LabelDisplay { get; set; }
}

/// <summary>شكل الملصق في الملف — نصوص عشان الملف يفضل مقروء.</summary>
public sealed class LabelDisplaySettings
{
    public string? Alignment { get; set; }

    public string? Background { get; set; }

    public string? Foreground { get; set; }
}

/// <summary>
/// بيقرا ويكتب أسماء الطابعات في print-settings.json جوه مجلد بيانات التطبيق.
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

    public string? GetPrinterName() => GetPrinterName(PrintKinds.Receipt);

    public Task SetPrinterNameAsync(string? printerName, CancellationToken ct = default) =>
        SetPrinterNameAsync(PrintKinds.Receipt, printerName, ct);

    public string? GetPrinterName(string printKind)
    {
        var settings = ReadFile();
        if (settings is null)
        {
            return null;
        }

        if (settings.Printers.TryGetValue(printKind, out var name) && !string.IsNullOrWhiteSpace(name))
        {
            return name.Trim();
        }

        if (string.Equals(printKind, PrintKinds.Receipt, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(settings.ReceiptPrinterName))
        {
            return settings.ReceiptPrinterName.Trim();
        }

        return null;
    }

    public async Task SetPrinterNameAsync(string printKind, string? printerName, CancellationToken ct = default)
    {
        var settings = ReadFile() ?? new PrintSettingsFile();
        settings.Printers[printKind] = string.IsNullOrWhiteSpace(printerName) ? null : printerName.Trim();

        if (string.Equals(printKind, PrintKinds.Receipt, StringComparison.OrdinalIgnoreCase))
        {
            settings.ReceiptPrinterName = settings.Printers[printKind];
        }

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(settings, JsonOptions), ct);
    }

    public LabelDisplayOptions GetLabelDisplay()
    {
        var display = ReadFile()?.LabelDisplay;
        return display is null
            ? LabelDisplayOptions.Default
            : LabelDisplayOptions.Parse(display.Alignment, display.Background, display.Foreground);
    }

    public async Task SetLabelDisplayAsync(LabelDisplayOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var settings = ReadFile() ?? new PrintSettingsFile();
        settings.LabelDisplay = new LabelDisplaySettings
        {
            Alignment = options.Alignment.ToString(),
            Background = options.Background.ToString(),
            Foreground = options.Foreground.ToString(),
        };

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
            return null;
        }
    }
}
