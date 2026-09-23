namespace CleverSys.App.Services.BarcodeScanning;

/// <summary>
/// Tuning for the global barcode interceptor. All durations are milliseconds.
/// The defaults target commodity USB HID guns (≈1–10ms per key) while leaving
/// enough headroom for the fastest human typing (≈60ms+).
/// </summary>
public sealed record BarcodeScanOptions
{
    /// <summary>Maximum gap between two keys to still count as one scanner burst.</summary>
    public int MaxInterKeyDelayMs { get; init; } = 40;

    /// <summary>Buffer is discarded if no terminator arrives within this window.</summary>
    public int TerminatorTimeoutMs { get; init; } = 350;

    /// <summary>
    /// Consecutive fast keys required before a burst is treated as a scan. This is
    /// the primary guard against swallowing manual typing — lower it only for
    /// short PLU barcodes.
    /// </summary>
    public int MinLength { get; init; } = 5;

    /// <summary>Upper bound on buffered characters (runaway/memory protection).</summary>
    public int MaxLength { get; init; } = 128;

    /// <summary>Keys most scanners emit as the suffix.</summary>
    public string[] Terminators { get; init; } = ["Enter", "Tab"];

    /// <summary>Input that receives the scanned code.</summary>
    public string TargetSelector { get; init; } = "[data-barcode-target]";

    /// <summary>
    /// While any of these is visible the listener is inert — modal dialogs and
    /// confirmation prompts must never be disturbed by a scanner.
    /// </summary>
    public string[] BlockSelectors { get; init; } =
    [
        ".modal-backdrop",
        "[role=\"dialog\"]",
        "[data-scan-block=\"true\"]",
    ];

    /// <summary>
    /// Focus inside an element carrying this attribute (or a descendant of one)
    /// disables capture entirely, e.g. <c>data-ignore-barcode="true"</c> on forms.
    /// </summary>
    public string IgnoreAttribute { get; init; } = "data-ignore-barcode";

    /// <summary>Restore focus to the target input once a scan completes.</summary>
    public bool AutoRefocus { get; init; } = true;
}