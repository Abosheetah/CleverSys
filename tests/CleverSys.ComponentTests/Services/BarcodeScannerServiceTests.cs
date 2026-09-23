using CleverSys.App.Services.BarcodeScanning;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// Regression coverage for the scan pipeline's serialization contract: a scan
/// arriving while the previous one is still being handled must be queued and
/// processed in arrival order, never silently dropped (cashiers scan fast).
/// </summary>
public sealed class BarcodeScannerServiceTests
{
    private static BarcodeScanResult Scan(string code) => new(code, 12, true);

    [Fact]
    public async Task OnScan_WhilePreviousStillHandling_QueuesNextInsteadOfDropping()
    {
        await using var service = new BarcodeScannerService();
        var handled = new List<string>();
        var firstHandled = new TaskCompletionSource();

        service.Scanned += async scan =>
        {
            if (scan.Code == "11111")
            {
                // Simulate a slow handler (e.g. DB lookup) that leaves the
                // pipeline busy while further scans arrive.
                await firstHandled.Task;
            }

            lock (handled)
            {
                handled.Add(scan.Code);
            }
        };

        var first = service.OnScan(Scan("11111"));
        // Let the first scan acquire the gate and start its (blocked) handler.
        await Task.Delay(50);

        // Fire two more scans while the first is still in flight.
        var second = service.OnScan(Scan("22222"));
        var third = service.OnScan(Scan("33333"));
        await Task.Delay(50);

        // Unblock and wait for the whole queue to drain.
        firstHandled.SetResult();
        await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(5));

        lock (handled)
        {
            Assert.Equal(new[] { "11111", "22222", "33333" }, handled);
        }
    }

    [Fact]
    public async Task OnScan_SameCodeScannedTwice_IsProcessedTwice()
    {
        await using var service = new BarcodeScannerService();
        var handled = new List<string>();

        service.Scanned += scan =>
        {
            lock (handled)
            {
                handled.Add(scan.Code);
            }

            return Task.CompletedTask;
        };

        await service.OnScan(Scan("6291041100017"));
        await service.OnScan(Scan("6291041100017"));

        lock (handled)
        {
            Assert.Equal(new[] { "6291041100017", "6291041100017" }, handled);
        }
    }

    [Fact]
    public async Task OnScan_ThrowingHandler_DoesNotStopRemainingHandlersOrQueue()
    {
        await using var service = new BarcodeScannerService();
        var handled = new List<string>();

        service.Scanned += _ => throw new InvalidOperationException("boom");
        service.Scanned += scan =>
        {
            lock (handled)
            {
                handled.Add(scan.Code);
            }

            return Task.CompletedTask;
        };

        await service.OnScan(Scan("10001"));
        await service.OnScan(Scan("10002"));

        lock (handled)
        {
            Assert.Equal(new[] { "10001", "10002" }, handled);
        }
    }

    [Fact]
    public async Task OnScan_WhenDisabled_DoesNotProcess()
    {
        await using var service = new BarcodeScannerService();
        var handled = 0;

        await service.SetEnabledAsync(false);
        service.Scanned += _ =>
        {
            Interlocked.Increment(ref handled);
            return Task.CompletedTask;
        };

        await service.OnScan(Scan("99999"));

        Assert.Equal(0, handled);
    }
}
