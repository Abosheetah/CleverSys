using System.Globalization;
using System.Text.Json;

namespace CleverSys.Api.Hosting;

/// <summary>
/// إعدادات خدمة الموبايل اللي بيتحكم فيها صاحب المحل من شاشة «خدمة الموبايل»:
/// المنفذ، وهل الخدمة تقوم مع دخول ويندوز. بتتحفظ في ملف JSON صغير جوه مجلد بيانات المستخدم
/// (مش في قاعدة البيانات) عشان الخدمة نفسها تقدر تقراها قبل ما تفتح قاعدة البيانات.
/// </summary>
public sealed record MobileServiceSettings
{
    public const int MinPort = 1024;
    public const int MaxPort = 65535;
    public const int DefaultPort = MobileAddressResolver.DefaultPort;

    /// <summary>المنفذ اللي الخدمة بتسمع عليه (5080 افتراضيًا).</summary>
    public int Port { get; init; } = DefaultPort;

    /// <summary>هل الخدمة تقوم لوحدها مع دخول ويندوز (مهمة مجدولة)؟</summary>
    public bool StartWithWindows { get; init; }

    /// <summary>التحقق من نص المنفذ اللي كتبه المستخدم — رسالة الخطأ عربية وجاهزة للعرض في الشاشة.</summary>
    public static bool TryParsePort(string? text, out int port, out string? error)
    {
        port = DefaultPort;
        error = null;

        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            error = "اكتب رقم المنفذ الأول.";
            return false;
        }

        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            error = "المنفذ لازم يكون رقم من غير حروف.";
            return false;
        }

        if (value < MinPort || value > MaxPort)
        {
            error = $"المنفذ لازم يكون بين {MinPort} و {MaxPort}.";
            return false;
        }

        port = value;
        return true;
    }
}

/// <summary>
/// حفظ وقراءة إعدادات الخدمة. أي ملف تالف أو مش قابل للقراءة بيرجع الإعدادات الافتراضية
/// بدل ما يوقف الشاشة — الخطأ الحقيقي بيتسجل في اللوج وقت الحفظ.
/// </summary>
public sealed class MobileServiceSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public MobileServiceSettingsStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("مسار ملف إعدادات الخدمة مطلوب.", nameof(filePath));
        }

        FilePath = filePath;
    }

    public string FilePath { get; }

    /// <summary>المسار الافتراضي: مجلد بيانات المستخدم (قابل للكتابة دائمًا، عكس مجلد التثبيت).</summary>
    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CleverSys",
        "mobile-service.json");

    public MobileServiceSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new MobileServiceSettings();
            }

            var loaded = JsonSerializer.Deserialize<MobileServiceSettings>(File.ReadAllText(FilePath));
            if (loaded is null)
            {
                return new MobileServiceSettings();
            }

            // منفذ غلط في الملف (تعديل يدوي) مينفعش يكسر الخدمة.
            var port = loaded.Port is >= MobileServiceSettings.MinPort and <= MobileServiceSettings.MaxPort
                ? loaded.Port
                : MobileServiceSettings.DefaultPort;

            return loaded with { Port = port };
        }
        catch (Exception)
        {
            return new MobileServiceSettings();
        }
    }

    public void Save(MobileServiceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var folder = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
