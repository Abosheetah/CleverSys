using Microsoft.JSInterop;

namespace CleverSys.App.Services.BarcodeScanning;

/// <summary>
/// Registers a single, app-wide keyboard-wedge barcode interceptor and raises an
/// event for every completed scan. The listener is global: it works no matter
/// where focus sits, and never leaks the scanned characters into other fields.
/// </summary>
public interface IBarcodeScannerService : IAsyncDisposable
{
    /// <summary>Effective tuning options.</summary>
    BarcodeScanOptions Options { get; }

    /// <summary>Whether the interceptor currently captures keystrokes.</summary>
    bool IsEnabled { get; }

    /// <summary>Whether the JavaScript module has been imported and started.</summary>
    bool IsInitialized { get; }

    /// <summary>Optional diagnostic sink (never throws into the caller).</summary>
    Action<string>? Trace { get; set; }

    /// <summary>
    /// Raised for each finalized scan. Handlers are awaited in registration order,
    /// so a slow handler naturally coalesces overlapping scans.
    /// </summary>
    event Func<BarcodeScanResult, Task>? Scanned;

    /// <summary>
    /// Imports and starts the interceptor. Idempotent and safe to call from the
    /// render loop — subsequent calls are no-ops.
    /// </summary>
    Task InitializeAsync(IJSRuntime js, BarcodeScanOptions? options = null);

    /// <summary>Turns capture on/off (e.g. while a destructive flow is running).</summary>
    Task SetEnabledAsync(bool enabled);

    /// <summary>Focuses the designated barcode input, optionally overriding its selector.</summary>
    Task FocusTargetAsync(string? selector = null);

    /// <summary>Discards any partially buffered scan.</summary>
    Task ClearBufferAsync();
}