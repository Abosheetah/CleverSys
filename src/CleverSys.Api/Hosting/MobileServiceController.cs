using Microsoft.Extensions.Logging;

namespace CleverSys.Api.Hosting;

/// <summary>
/// الخدمة زي ما شاشة «خدمة الموبايل» بتشوفها: تشغيل، إيقاف، ومعرفة إن كانت شغالة.
/// واجهة عشان الشاشة والمنطق يتختبروا من غير ما نفتح منفذ حقيقي في الاختبارات.
/// </summary>
public interface IMobileApiRuntime
{
    bool IsRunning { get; }

    int Port { get; }

    Task<MobileServerStartResult> StartAsync(int port, CancellationToken ct = default);

    Task StopAsync(CancellationToken ct = default);
}

/// <summary>نتيجة أي عملية من الشاشة: نجحت ولا لأ، ورسالة عربية جاهزة للعرض.</summary>
public sealed record MobileServiceActionResult(bool Ok, string Message);

/// <summary>
/// كل منطق شاشة «خدمة الموبايل» في مكان واحد: قراءة الحالة، التشغيل والإيقاف،
/// تغيير المنفذ، والتحكم في التشغيل مع ويندوز. كل عملية بترجّع رسالة عربية،
/// وأي استثناء بيتحوّل لرسالة في الشاشة + سطر في اللوج — مفيش صفحة خطأ عامة.
/// </summary>
public sealed class MobileServiceController
{
    private readonly IMobileApiRuntime _runtime;
    private readonly IMobileServiceCommands _commands;
    private readonly MobileServiceSettingsStore _store;
    private readonly ILogger<MobileServiceController>? _logger;

    public MobileServiceController(
        IMobileApiRuntime runtime,
        IMobileServiceCommands commands,
        MobileServiceSettingsStore store,
        ILogger<MobileServiceController>? logger = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger;
    }

    /// <summary>عناوين الشبكة اللي الموبايل ممكن يدخل بيها (تايل سكال أولًا، وبعده الشبكة المحلية).</summary>
    public IReadOnlyList<MobileAddressInfo> GetAddresses()
    {
        try
        {
            return MobileAddressResolver.ResolveAll();
        }
        catch (Exception ex)
        {
            Log(ex, "قراءة عناوين الشبكة");
            return Array.Empty<MobileAddressInfo>();
        }
    }

    /// <summary>الحالة الحالية كاملة — الشاشة بترسم نفسها من النتيجة دي.</summary>
    public async Task<MobileServiceSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var settings = _store.Load();

        var healthResponds = false;
        var taskState = WindowsTaskState.NotRegistered;
        var portBusy = false;

        try
        {
            healthResponds = await _commands.HealthRespondsAsync(settings.Port, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log(ex, "فحص إن الخدمة بترد");
        }

        try
        {
            taskState = _commands.QueryTask();
        }
        catch (Exception ex)
        {
            Log(ex, "قراءة مهمة ويندوز");
            taskState = WindowsTaskState.Unknown;
        }

        try
        {
            portBusy = _commands.IsPortBusy(settings.Port);
        }
        catch (Exception ex)
        {
            Log(ex, "فحص المنفذ");
        }

        var runningInApp = SafeIsRunning();
        if (runningInApp || healthResponds)
        {
            portBusy = false;
        }

        return MobileServiceClassifier.Classify(
            runningInApp,
            settings.Port,
            healthResponds,
            taskState,
            portBusy,
            settings.StartWithWindows,
            GetAddresses());
    }

    public async Task<MobileServiceActionResult> StartAsync(CancellationToken ct = default)
    {
        var settings = _store.Load();

        try
        {
            if (SafeIsRunning())
            {
                return new MobileServiceActionResult(true, "الخدمة شغالة بالفعل جوه البرنامج.");
            }

            if (await _commands.HealthRespondsAsync(settings.Port, ct).ConfigureAwait(false))
            {
                return new MobileServiceActionResult(true, $"الخدمة شغالة بالفعل كخدمة ويندوز على المنفذ {settings.Port}.");
            }

            if (_commands.IsPortBusy(settings.Port))
            {
                return new MobileServiceActionResult(
                    false,
                    $"المنفذ {settings.Port} مشغول ببرنامج تاني. غيّر المنفذ من الكارت اللي تحت، أو اقفل البرنامج اللي واخده، وجرّب تاني.");
            }

            // لو فيه مهمة ويندوز مستعدة، نشغّلها هي بدل ما نفتح نسخة تانية على نفس قاعدة البيانات.
            if (_commands.QueryTask() == WindowsTaskState.Ready)
            {
                try
                {
                    _commands.StartTask();
                    if (await WaitForHealthAsync(settings.Port, ct).ConfigureAwait(false))
                    {
                        return new MobileServiceActionResult(true, "خدمة ويندوز اشتغلت. جرّب العنوان من الموبايل.");
                    }
                }
                catch (Exception ex)
                {
                    Log(ex, "تشغيل مهمة ويندوز");
                }
            }

            var start = await _runtime.StartAsync(settings.Port, ct).ConfigureAwait(false);
            return start.Started
                ? new MobileServiceActionResult(true, $"الخدمة شغالة على المنفذ {settings.Port}. جرّب العنوان من الموبايل.")
                : new MobileServiceActionResult(false, start.Error ?? "تعذر تشغيل الخدمة.");
        }
        catch (Exception ex)
        {
            Log(ex, "تشغيل الخدمة");
            return new MobileServiceActionResult(false, $"تعذر تشغيل الخدمة: {ex.Message}");
        }
    }

    public async Task<MobileServiceActionResult> StopAsync(CancellationToken ct = default)
    {
        try
        {
            if (SafeIsRunning())
            {
                await _runtime.StopAsync(ct).ConfigureAwait(false);
                return new MobileServiceActionResult(true, "الخدمة اتوقفت.");
            }

            if (_commands.QueryTask() == WindowsTaskState.Running)
            {
                _commands.StopTask();
                return new MobileServiceActionResult(true, "خدمة ويندوز اتوقفت.");
            }

            return new MobileServiceActionResult(true, "الخدمة متوقفة بالفعل.");
        }
        catch (Exception ex)
        {
            Log(ex, "إيقاف الخدمة");
            return new MobileServiceActionResult(false, $"تعذر إيقاف الخدمة: {ex.Message}");
        }
    }

    /// <summary>تغيير المنفذ: بيتحفظ، ولو الخدمة شغالة بتتعاد على المنفذ الجديد.</summary>
    public async Task<MobileServiceActionResult> SavePortAsync(string? portText, CancellationToken ct = default)
    {
        if (!MobileServiceSettings.TryParsePort(portText, out var port, out var portError))
        {
            return new MobileServiceActionResult(false, portError ?? "منفذ غير صالح.");
        }

        var settings = _store.Load();
        if (settings.Port == port)
        {
            return new MobileServiceActionResult(true, $"المنفذ {port} محفوظ بالفعل.");
        }

        var wasRunningInApp = SafeIsRunning();
        var taskState = WindowsTaskState.NotRegistered;
        try
        {
            taskState = _commands.QueryTask();
        }
        catch (Exception ex)
        {
            Log(ex, "قراءة مهمة ويندوز");
        }

        try
        {
            _store.Save(settings with { Port = port });
        }
        catch (Exception ex)
        {
            Log(ex, "حفظ المنفذ");
            return new MobileServiceActionResult(false, $"تعذر حفظ المنفذ: {ex.Message}");
        }

        var notes = new List<string> { $"المنفذ اتغيّر لـ {port}." };

        // مهمة ويندوز مسجلة: لازم تتسجل من جديد بالمنفذ الجديد وإلا هتفضل تفتح القديم.
        if (taskState != WindowsTaskState.NotRegistered)
        {
            var exe = MobileApiExecutableLocator.Find();
            if (exe is null)
            {
                return new MobileServiceActionResult(
                    false,
                    "المنفذ اتحفظ، بس ملف خدمة الموبايل (CleverSys.Api.exe) مش موجود جنب البرنامج — أعد التنصيب عشان التشغيل مع ويندوز يشتغل بالمنفذ الجديد.");
            }

            try
            {
                _commands.RegisterTask(exe, Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory, port);
                notes.Add("مهمة ويندوز اتحدّثت بالمنفذ الجديد.");

                // المهمة كانت شغالة على المنفذ القديم: لازم تتعاد عشان تسمع على الجديد.
                if (taskState == WindowsTaskState.Running)
                {
                    _commands.StopTask();
                    _commands.StartTask();
                    notes.Add("خدمة ويندوز اتعاد تشغيلها على المنفذ الجديد.");
                }
            }
            catch (Exception ex)
            {
                Log(ex, "تحديث مهمة ويندوز بالمنفذ الجديد");
                return new MobileServiceActionResult(false, $"المنفذ اتحفظ، بس تعذر تحديث مهمة ويندوز: {ex.Message}");
            }
        }

        if (wasRunningInApp)
        {
            try
            {
                await _runtime.StopAsync(ct).ConfigureAwait(false);
                var start = await _runtime.StartAsync(port, ct).ConfigureAwait(false);
                if (!start.Started)
                {
                    return new MobileServiceActionResult(false, $"المنفذ اتحفظ، بس الخدمة مش اشتغلت على المنفذ الجديد: {start.Error}");
                }

                notes.Add("الخدمة اتعاد تشغيلها على المنفذ الجديد.");
            }
            catch (Exception ex)
            {
                Log(ex, "إعادة تشغيل الخدمة على المنفذ الجديد");
                return new MobileServiceActionResult(false, $"المنفذ اتحفظ، بس تعذر إعادة تشغيل الخدمة: {ex.Message}");
            }
        }

        notes.Add("حدّث العنوان في تطبيق الموبايل.");
        return new MobileServiceActionResult(true, string.Join(" ", notes));
    }

    /// <summary>تشغيل/إلغاء التشغيل مع ويندوز — بيتحكم في مهمة «CleverSys API» نفسها.</summary>
    public Task<MobileServiceActionResult> SetStartWithWindowsAsync(bool enabled, CancellationToken ct = default)
    {
        var settings = _store.Load();

        try
        {
            if (enabled)
            {
                var exe = MobileApiExecutableLocator.Find();
                if (exe is null)
                {
                    return Task.FromResult(new MobileServiceActionResult(
                        false,
                        "ملف خدمة الموبايل (CleverSys.Api.exe) مش موجود جنب البرنامج — أعد التنصيب عشان التشغيل مع ويندوز يشتغل."));
                }

                _commands.RegisterTask(exe, Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory, settings.Port);
            }
            else
            {
                _commands.UnregisterTask();
            }

            _store.Save(settings with { StartWithWindows = enabled });

            return Task.FromResult(new MobileServiceActionResult(
                true,
                enabled
                    ? "الخدمة هتقوم لوحدها مع دخول ويندوز وتفضل شغالة بعد ما تقفل البرنامج."
                    : "التشغيل مع ويندوز اتقفل — الخدمة بقت بتشتغل من الزرار بس."));
        }
        catch (Exception ex)
        {
            Log(ex, enabled ? "تفعيل التشغيل مع ويندوز" : "إلغاء التشغيل مع ويندوز");
            var what = enabled ? "تفعيل التشغيل مع ويندوز" : "إلغاء التشغيل مع ويندوز";
            return Task.FromResult(new MobileServiceActionResult(false, $"تعذر {what}: {ex.Message}"));
        }
    }

    private bool SafeIsRunning()
    {
        try
        {
            return _runtime.IsRunning;
        }
        catch (Exception ex)
        {
            Log(ex, "قراءة حالة الخدمة جوه البرنامج");
            return false;
        }
    }

    private async Task<bool> WaitForHealthAsync(int port, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            if (await _commands.HealthRespondsAsync(port, ct).ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(500, ct).ConfigureAwait(false);
        }

        return false;
    }

    private void Log(Exception ex, string what)
    {
        try
        {
            _logger?.LogWarning(ex, "خدمة الموبايل: {What}", what);
        }
        catch (Exception)
        {
            // التسجيل نفسه مش سبب يوقف الشاشة.
        }
    }
}
