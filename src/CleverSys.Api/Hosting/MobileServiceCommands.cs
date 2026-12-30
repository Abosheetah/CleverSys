using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CleverSys.Api.Hosting;

/// <summary>
/// العمليات اللي شاشة «خدمة الموبايل» بتحتاجها من نظام التشغيل: فحص إن الخدمة بترد،
/// فحص إن المنفذ مشغول، والتحكم في مهمة ويندوز اللي بتشغّل الخدمة مع الدخول.
/// واجهة عشان الشاشة والمنطق يتختبروا من غير ويندوز حقيقي.
/// </summary>
public interface IMobileServiceCommands
{
    Task<bool> HealthRespondsAsync(int port, CancellationToken ct = default);

    bool IsPortBusy(int port);

    WindowsTaskState QueryTask();

    void RegisterTask(string apiExePath, string workingDirectory, int port);

    void UnregisterTask();

    void StartTask();

    void StopTask();
}

/// <summary>مكان ملف خدمة الموبايل (CleverSys.Api.exe) حسب شكل التثبيت.</summary>
public static class MobileApiExecutableLocator
{
    public const string ExecutableName = "CleverSys.Api.exe";

    /// <summary>
    /// بيدوّر على الملف في الأماكن اللي التثبيت ممكن يحطه فيها:
    /// جنب برنامج الكمبيوتر، أو في مجلد api جواه، أو في api جنبه (C:\CleverSys\app + C:\CleverSys\api).
    /// </summary>
    public static string? Find(string? baseDirectory = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;

        var candidates = new[]
        {
            Path.Combine(baseDir, ExecutableName),
            Path.Combine(baseDir, "api", ExecutableName),
            Path.Combine(baseDir, "..", "api", ExecutableName),
        };

        foreach (var candidate in candidates)
        {
            try
            {
                var full = Path.GetFullPath(candidate);
                if (File.Exists(full))
                {
                    return full;
                }
            }
            catch (Exception)
            {
                // مسار غلط مش سبب يوقف البحث — بندوّر على اللي بعده.
            }
        }

        return null;
    }
}

/// <summary>
/// تنفيذ حقيقي على ويندوز. المهمة المجدولة بتتحكم من PowerShell لأن <c>schtasks</c>
/// بيرجّع حالة مترجمة للغة ويندوز (Running / قيد التشغيل)، بينما <c>Get-ScheduledTask</c>
/// بيرجّع أسماء حالة ثابتة بالإنجليزي على أي نسخة ويندوز.
/// </summary>
public sealed class WindowsMobileServiceCommands : IMobileServiceCommands, IDisposable
{
    public const string TaskName = "CleverSys API";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(2) };

    public async Task<bool> HealthRespondsAsync(int port, CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync($"http://127.0.0.1:{port}/api/health", ct).ConfigureAwait(false);
            return (int)response.StatusCode < 500;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool IsPortBusy(int port)
    {
        if (port is < 1 or > 65535)
        {
            return false;
        }

        TcpListener? listener = null;
        try
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            return false;
        }
        catch (SocketException)
        {
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            try
            {
                listener?.Stop();
            }
            catch (Exception)
            {
                // قفل المستمع بعد الفحص مش مهم.
            }
        }
    }

    public WindowsTaskState QueryTask()
    {
        if (!OperatingSystem.IsWindows())
        {
            return WindowsTaskState.NotRegistered;
        }

        var (exitCode, output) = RunPowerShell($@"
$ErrorActionPreference = 'SilentlyContinue'
$task = Get-ScheduledTask -TaskName '{TaskName}'
if ($null -eq $task) {{ 'NotRegistered' }} else {{ [string]$task.State }}
");

        if (exitCode != 0)
        {
            return WindowsTaskState.Unknown;
        }

        var text = (output ?? string.Empty).Trim();
        if (text.Contains("NotRegistered", StringComparison.OrdinalIgnoreCase))
        {
            return WindowsTaskState.NotRegistered;
        }

        if (text.Contains("Running", StringComparison.OrdinalIgnoreCase))
        {
            return WindowsTaskState.Running;
        }

        if (text.Contains("Disabled", StringComparison.OrdinalIgnoreCase))
        {
            return WindowsTaskState.Disabled;
        }

        if (text.Contains("Ready", StringComparison.OrdinalIgnoreCase))
        {
            return WindowsTaskState.Ready;
        }

        return WindowsTaskState.Unknown;
    }

    public void RegisterTask(string apiExePath, string workingDirectory, int port)
    {
        RequireWindows();
        if (string.IsNullOrWhiteSpace(apiExePath))
        {
            throw new InvalidOperationException("مسار ملف خدمة الموبايل مطلوب.");
        }

        var workDir = string.IsNullOrWhiteSpace(workingDirectory)
            ? Path.GetDirectoryName(apiExePath) ?? AppContext.BaseDirectory
            : workingDirectory;

        var script = $@"
$ErrorActionPreference = 'Stop'
$action = New-ScheduledTaskAction -Execute '{Escape(apiExePath)}' -WorkingDirectory '{Escape(workDir)}' -Argument '--urls http://0.0.0.0:{port}'
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -ExecutionTimeLimit (New-TimeSpan -Days 0)
$principal = New-ScheduledTaskPrincipal -UserId ""$env:USERDOMAIN\$env:USERNAME"" -LogonType Interactive -RunLevel Limited
Register-ScheduledTask -TaskName '{TaskName}' -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Description 'خدمة كليفر للموبايل (API) — بتشتغل مع دخول ويندوز' -Force | Out-Null
";

        RunPowerShellOrThrow(script, "تسجيل مهمة التشغيل مع ويندوز");
    }

    public void UnregisterTask()
    {
        RequireWindows();

        RunPowerShellOrThrow($@"
$ErrorActionPreference = 'SilentlyContinue'
Unregister-ScheduledTask -TaskName '{TaskName}' -Confirm:$false
", "إلغاء مهمة التشغيل مع ويندوز");
    }

    public void StartTask()
    {
        RequireWindows();
        RunPowerShellOrThrow($@"
$ErrorActionPreference = 'Stop'
Start-ScheduledTask -TaskName '{TaskName}'
", "تشغيل مهمة ويندوز");
    }

    public void StopTask()
    {
        RequireWindows();
        RunPowerShellOrThrow($@"
$ErrorActionPreference = 'Stop'
Stop-ScheduledTask -TaskName '{TaskName}'
", "إيقاف مهمة ويندوز");
    }

    public void Dispose() => _http.Dispose();

    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("التحكم في التشغيل مع ويندوز متاح على ويندوز بس.");
        }
    }

    private static string Escape(string value) => (value ?? string.Empty).Replace("'", "''");

    private static void RunPowerShellOrThrow(string script, string what)
    {
        var (exitCode, output) = RunPowerShell(script);
        if (exitCode == 0)
        {
            return;
        }

        var detail = (output ?? string.Empty).Trim();
        if (detail.Length > 400)
        {
            detail = detail[..400];
        }

        throw new InvalidOperationException(
            $"تعذر {what}. شغّل البرنامج كمسؤول (Run as administrator) وجرّب تاني." +
            (detail.Length > 0 ? $" — {detail}" : string.Empty));
    }

    /// <summary>تشغيل سكربت PowerShell من غير مشاكل علامات التنصيص: بيتبعت مشفّر (EncodedCommand).</summary>
    private static (int ExitCode, string Output) RunPowerShell(string script)
    {
        if (!OperatingSystem.IsWindows())
        {
            return (1, "PowerShell متاح على ويندوز بس.");
        }

        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-EncodedCommand");
        startInfo.ArgumentList.Add(encoded);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("تعذر تشغيل PowerShell على الجهاز.");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();

        if (!process.WaitForExit(30_000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception)
            {
                // العملية ممكن تكون قفلت لوحدها.
            }

            return (1, "PowerShell ما خلصش في الوقت المتوقع.");
        }

        var combined = string.IsNullOrWhiteSpace(error) ? output : output + Environment.NewLine + error;
        return (process.ExitCode, combined);
    }
}
