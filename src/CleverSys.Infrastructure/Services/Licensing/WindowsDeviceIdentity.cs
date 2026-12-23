using System.Security.Cryptography;
using System.Text;
using CleverSys.Application.Abstractions;
using Microsoft.Win32;

namespace CleverSys.Infrastructure.Services.Licensing;

/// <summary>
/// كود الجهاز الذي يُربَط به الترخيص التجريبي.
/// المصدر الأول: MachineGuid في سجل ويندوز (ثابت على نفس الجهاز، ومختلف بعد تثبيت ويندوز جديد).
/// لو تعذّرت قراءة السجل (أو كنا على غير ويندوز) نستخدم معرّفاً عشوائياً يُحفظ في مجلد بيانات التطبيق
/// مرة واحدة — فيبقى ثابتاً على الجهاز، ولا ينتقل مع نسخة القاعدة إلى جهاز آخر.
/// الكود المعروض هو بصمة SHA-256 مختصرة، فلا يُنشر المعرّف الخام للجهاز.
/// </summary>
public sealed class WindowsDeviceIdentity : IDeviceIdentity
{
    private const string RegistryPath = @"SOFTWARE\Microsoft\Cryptography";
    private const string RegistryValue = "MachineGuid";

    private readonly Lazy<string> _deviceId;

    public WindowsDeviceIdentity()
    {
        _deviceId = new Lazy<string>(Resolve, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string DeviceId => _deviceId.Value;

    private static string Resolve()
    {
        var raw = TryReadMachineGuid();
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = ReadOrCreateInstallId();
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("CleverSys|" + raw.Trim()));
        return "DEV-" + Convert.ToHexString(hash)[..16];
    }

    private static string? TryReadMachineGuid()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return Registry.GetValue($@"HKEY_LOCAL_MACHINE\{RegistryPath}", RegistryValue, null) as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string ReadOrCreateInstallId()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CleverSys",
            "device.id");

        try
        {
            if (File.Exists(path))
            {
                var saved = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(saved))
                {
                    return saved;
                }
            }

            var created = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, created);
            return created;
        }
        catch (Exception)
        {
            // آخر حل: اسم الجهاز — يظل مميزاً بما يكفي لربط التجربة.
            return Environment.MachineName;
        }
    }
}
