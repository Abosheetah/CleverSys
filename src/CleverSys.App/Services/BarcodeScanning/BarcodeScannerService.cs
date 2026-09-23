using Microsoft.JSInterop;

namespace CleverSys.App.Services.BarcodeScanning;

/// <summary>
/// Default <see cref="IBarcodeScannerService"/>. Registered as a singleton: the
/// BlazorWebView owns exactly one JS runtime for the app's lifetime, so the module
/// reference, the .NET callback reference and the capture state are created once.
/// </summary>
public sealed class BarcodeScannerService : IBarcodeScannerService
{
    private const string ModulePath = "./js/barcode-scanner.js";

    private readonly SemaphoreSlim _initGate = new(1, 1);
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _scanGate = new(1, 1);
    private readonly Queue<BarcodeScanResult> _pending = new();

    private IJSObjectReference? _module;
    private DotNetObjectReference<BarcodeScannerService>? _self;
    private bool _disposed;

    public BarcodeScanOptions Options { get; private set; } = new();

    public bool IsEnabled { get; private set; } = true;

    public bool IsInitialized => _module is not null;

    public Action<string>? Trace { get; set; }

    public event Func<BarcodeScanResult, Task>? Scanned;

    public async Task InitializeAsync(IJSRuntime js, BarcodeScanOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(js);

        if (options is not null)
        {
            Options = options;
        }

        if (_module is not null || _disposed)
        {
            return;
        }

        await _initGate.WaitAsync();
        try
        {
            if (_module is not null || _disposed)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            _module = await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await _module.InvokeVoidAsync("start", Options, _self);

            Report($"تم تفعيل مُلتقط الباركود (فاصل {Options.MaxInterKeyDelayMs}ms).");
        }
        catch (Exception ex)
        {
            // A failure to start must never break the shell; allow a later retry.
            _module = null;
            Report($"تعذّر تفعيل مُلتقط الباركود: {ex.Message}");
        }
        finally
        {
            _initGate.Release();
        }
    }

    /// <summary>
    /// Interop entry point invoked by the JS module once per completed scan.
    /// Scans are serialized through a pending queue: a barcode arriving while
    /// the previous one is still being handled (awaiting a DB lookup, etc.) is
    /// queued rather than dropped, so a cashier scanning items back-to-back
    /// never loses a scan. The JS module fires-and-forgets each burst, and this
    /// drain loop guarantees <i>all</i> of them are processed in arrival order.
    /// </summary>
    [JSInvokable]
    public async Task OnScan(BarcodeScanResult? scan)
    {
        if (_disposed || !IsEnabled || scan is null || string.IsNullOrWhiteSpace(scan.Code))
        {
            return;
        }

        lock (_stateLock)
        {
            _pending.Enqueue(scan);
        }

        // The JS module fires-and-forgets each burst; whichever invocation takes
        // the gate drains the whole queue in arrival order, so as long as the
        // burst is enqueued it will eventually be handled — rapid successive
        // scans are never dropped.
        await _scanGate.WaitAsync();
        try
        {
            while (true)
            {
                BarcodeScanResult current;
                lock (_stateLock)
                {
                    if (_pending.Count == 0)
                    {
                        break;
                    }

                    current = _pending.Dequeue();
                }

                await ProcessScanAsync(current);
            }
        }
        finally
        {
            _scanGate.Release();
        }
    }

    private async Task ProcessScanAsync(BarcodeScanResult scan)
    {
        Report($"باركود مستلَم: «{scan.Code}» ({scan.Length} حرفًا في {scan.DurationMs:F0}ms).");

        var handlers = Scanned;
        if (handlers is null)
        {
            return;
        }

        // Isolate subscribers: one throwing handler must not stop the rest,
        // and must never surface as a JS interop exception.
        foreach (var subscriber in handlers.GetInvocationList())
        {
            try
            {
                await ((Func<BarcodeScanResult, Task>)subscriber).Invoke(scan);
            }
            catch (Exception ex)
            {
                Report($"فشل أحد معالجات الباركود: {ex.Message}");
            }
        }
    }

    public async Task SetEnabledAsync(bool enabled)
    {
        IsEnabled = enabled;

        var module = _module;
        if (module is null)
        {
            return;
        }

        try
        {
            await module.InvokeVoidAsync("setEnabled", enabled);
        }
        catch (Exception ex)
        {
            Report($"تعذّر تغيير حالة مُلتقط الباركود: {ex.Message}");
        }
    }

    public async Task FocusTargetAsync(string? selector = null)
    {
        var module = _module;
        if (module is null)
        {
            return;
        }

        try
        {
            if (string.IsNullOrWhiteSpace(selector))
            {
                await module.InvokeVoidAsync("focusTarget");
            }
            else
            {
                await module.InvokeVoidAsync("focusTarget", selector);
            }
        }
        catch (Exception ex)
        {
            Report($"تعذّر تركيز حقل الباركود: {ex.Message}");
        }
    }

    public async Task ClearBufferAsync()
    {
        var module = _module;
        if (module is null)
        {
            return;
        }

        try
        {
            await module.InvokeVoidAsync("clear");
        }
        catch (Exception ex)
        {
            Report($"تعذّر تفريغ ذاكرة الباركود: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        var module = Interlocked.Exchange(ref _module, null);
        if (module is not null)
        {
            try
            {
                await module.InvokeVoidAsync("stop");
            }
            catch
            {
                // JS runtime already gone (app shutdown) — nothing to stop.
            }

            try
            {
                await module.DisposeAsync();
            }
            catch
            {
                // Ignore teardown races.
            }
        }

        Interlocked.Exchange(ref _self, null)?.Dispose();
        _initGate.Dispose();
    }

    private void Report(string message)
    {
        try
        {
            Trace?.Invoke(message);
        }
        catch
        {
            // Diagnostics must never affect scan handling.
        }
    }
}