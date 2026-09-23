namespace CleverSys.App.Services.BarcodeScanning;

/// <summary>
/// A completed scanner burst handed over from the JavaScript interceptor.
/// Also serves as the interop payload, so property names map the JS object
/// <c>{ code, durationMs, byTerminator }</c> onto this record.
/// </summary>
public sealed record BarcodeScanResult(string Code, double DurationMs, bool ByTerminator)
{
    /// <summary>Number of decoded characters.</summary>
    public int Length => Code?.Length ?? 0;
}