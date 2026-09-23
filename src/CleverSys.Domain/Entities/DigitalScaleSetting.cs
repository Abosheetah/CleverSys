using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إعدادات الميزان الرقمي — صف واحد يحمل تصريح تشغيل الميزة (IsEnabled)،
/// ومنفذ قراءة الوزن (Serial/RS-232)، ومنفذ طابعة الليبل الحرارية (ESC/POS)،
/// وبادئة باركود الأصناف الموزونة. تُدار من شاشة الإعدادات.
/// </summary>
public class DigitalScaleSetting : AuditableEntity
{
    public const string DefaultBarcodePrefix = WeighingBarcode.DefaultPrefix;
    public const int DefaultBaudRate = 9600;
    public const int DefaultDataBits = 8;
    public const int DefaultLabelWidthMm = 58;

    /// <summary>تصريح تفعيل الميزان الرقمي في النظام (يتحكم في ظهور الشاشة).</summary>
    public bool IsEnabled { get; private set; }

    public string? ScalePortName { get; private set; }

    public int ScaleBaudRate { get; private set; } = DefaultBaudRate;

    public int ScaleDataBits { get; private set; } = DefaultDataBits;

    public ScaleParity ScaleParity { get; private set; } = ScaleParity.None;

    public ScaleStopBits ScaleStopBits { get; private set; } = ScaleStopBits.One;

    /// <summary>منفذ طابعة الليبل: منفذ تسلسلي مثل COM4 أو عنوان شبكة مثل 192.168.1.50:9100.</summary>
    public string? LabelPrinterPort { get; private set; }

    public string BarcodePrefix { get; private set; } = DefaultBarcodePrefix;

    public int LabelWidthMm { get; private set; } = DefaultLabelWidthMm;

    protected DigitalScaleSetting()
    {
    }

    private DigitalScaleSetting(
        bool isEnabled,
        string? scalePortName,
        int scaleBaudRate,
        int scaleDataBits,
        ScaleParity scaleParity,
        ScaleStopBits scaleStopBits,
        string? labelPrinterPort,
        string? barcodePrefix,
        int labelWidthMm)
    {
        IsEnabled = isEnabled;
        ScalePortName = NormalizePort(scalePortName);
        ScaleBaudRate = NormalizeBaudRate(scaleBaudRate);
        ScaleDataBits = NormalizeDataBits(scaleDataBits);
        ScaleParity = scaleParity;
        ScaleStopBits = scaleStopBits;
        LabelPrinterPort = NormalizePort(labelPrinterPort);
        BarcodePrefix = WeighingBarcode.NormalizePrefix(barcodePrefix);
        LabelWidthMm = NormalizeLabelWidth(labelWidthMm);
    }

    public static DigitalScaleSetting Create(
        bool isEnabled = false,
        string? scalePortName = null,
        int scaleBaudRate = DefaultBaudRate,
        int scaleDataBits = DefaultDataBits,
        ScaleParity scaleParity = ScaleParity.None,
        ScaleStopBits scaleStopBits = ScaleStopBits.One,
        string? labelPrinterPort = null,
        string? barcodePrefix = null,
        int labelWidthMm = DefaultLabelWidthMm)
    {
        return new DigitalScaleSetting(
            isEnabled,
            scalePortName,
            scaleBaudRate,
            scaleDataBits,
            scaleParity,
            scaleStopBits,
            labelPrinterPort,
            barcodePrefix,
            labelWidthMm);
    }

    public void Update(
        bool isEnabled,
        string? scalePortName,
        int scaleBaudRate,
        int scaleDataBits,
        ScaleParity scaleParity,
        ScaleStopBits scaleStopBits,
        string? labelPrinterPort,
        string? barcodePrefix,
        int labelWidthMm)
    {
        IsEnabled = isEnabled;
        ScalePortName = NormalizePort(scalePortName);
        ScaleBaudRate = NormalizeBaudRate(scaleBaudRate);
        ScaleDataBits = NormalizeDataBits(scaleDataBits);
        ScaleParity = scaleParity;
        ScaleStopBits = scaleStopBits;
        LabelPrinterPort = NormalizePort(labelPrinterPort);
        BarcodePrefix = WeighingBarcode.NormalizePrefix(barcodePrefix);
        LabelWidthMm = NormalizeLabelWidth(labelWidthMm);
        Touch();
    }

    private static string? NormalizePort(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int NormalizeBaudRate(int value) =>
        value is 1200 or 2400 or 4800 or 9600 or 19200 or 38400 or 57600 or 115200 ? value : DefaultBaudRate;

    private static int NormalizeDataBits(int value) =>
        value is 7 or 8 ? value : DefaultDataBits;

    private static int NormalizeLabelWidth(int value) =>
        value is >= 40 and <= 120 ? value : DefaultLabelWidthMm;
}
