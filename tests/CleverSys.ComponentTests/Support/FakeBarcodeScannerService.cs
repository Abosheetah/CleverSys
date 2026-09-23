using CleverSys.App.Services.BarcodeScanning;
using Microsoft.JSInterop;

namespace CleverSys.ComponentTests.Support;

/// <summary>
/// Test double for the global scanner: records interop calls and lets a test
/// raise a scan as if the hardware gun had fired.
/// </summary>
public sealed class FakeBarcodeScannerService : IBarcodeScannerService
{
    public BarcodeScanOptions Options { get; } = new();

    public bool IsEnabled { get; private set; } = true;

    public bool IsInitialized { get; private set; }

    public Action<string>? Trace { get; set; }

    public int InitializeCount { get; private set; }

    public int ClearCount { get; private set; }

    public string? LastFocusedSelector { get; private set; }

    public List<BarcodeScanResult> Scans { get; } = [];

    public event Func<BarcodeScanResult, Task>? Scanned;

    public Task InitializeAsync(IJSRuntime js, BarcodeScanOptions? options = null)
    {
        InitializeCount++;
        IsInitialized = true;
        return Task.CompletedTask;
    }

    public Task SetEnabledAsync(bool enabled)
    {
        IsEnabled = enabled;
        return Task.CompletedTask;
    }

    public Task FocusTargetAsync(string? selector = null)
    {
        LastFocusedSelector = selector ?? Options.TargetSelector;
        return Task.CompletedTask;
    }

    public Task ClearBufferAsync()
    {
        ClearCount++;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Simulates a completed hardware scan and awaits every subscriber.</summary>
    public async Task Raise(string code, bool byTerminator = true, double durationMs = 12)
    {
        var scan = new BarcodeScanResult(code, durationMs, byTerminator);
        Scans.Add(scan);

        var handlers = Scanned;
        if (handlers is null)
        {
            return;
        }

        foreach (var subscriber in handlers.GetInvocationList())
        {
            await ((Func<BarcodeScanResult, Task>)subscriber).Invoke(scan);
        }
    }
}