using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إعدادات الطابعة الحرارية — تحدد طريقة الاتصال والأبعاد ومعلومات المستشعر.
/// تُستخدم لطباعة باركودات الملصقات المخصصة (ZPL / EPL).
/// </summary>
public class PrinterConfiguration : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;

    public string ConnectionType { get; private set; } = string.Empty; // "ZPL", "EPL", "HTTP", "USB"

    public string PortOrAddress { get; private set; } = string.Empty;

    public int Dpi { get; private set; } = 203;

    public int LabelWidth { get; private set; } = 104; // mm (default 4 inch = 101.6mm rounded)

    public int LabelHeight { get; private set; } = 38; // mm (default 1.5 inch)

    public int LeftMargin { get; private set; } = 5; // mm

    public int TopMargin { get; private set; } = 5; // mm

    public int RightMargin { get; private set; } = 5; // mm

    public int BottomMargin { get; private set; } = 5; // mm

    /// <summary>
    /// فجوة المستشعر (Gap) أوmarker الأسود (Black Mark) بين الملصقات بالمليمترات.
    /// قيمة 0 تعني عدم وجود فجوة (طباعة مستمرة).
    /// </summary>
    public int GapSensor { get; private set; } = 0;

    /// <summary>
    /// سرعة التغذية (Feed speed) بالمليمترات الثانية.
    /// </summary>
    public int FeedSpeed { get; private set; } = 50;

    /// <summary>
    /// حرارة الطباعة (Burn rate) - pertinent for thermal printers.
    /// </summary>
    public int BurnRate { get; private set; } = 80;

    public bool IsActive { get; private set; } = true;

    public PrinterConfiguration()
    {
    }

    private PrinterConfiguration(
        string name,
        string connectionType,
        string portOrAddress,
        int dpi,
        int labelWidth,
        int labelHeight,
        int leftMargin,
        int topMargin,
        int rightMargin,
        int bottomMargin,
        int gapSensor,
        int feedSpeed,
        int burnRate)
    {
        Name = name;
        ConnectionType = connectionType;
        PortOrAddress = portOrAddress;
        Dpi = dpi;
        LabelWidth = labelWidth;
        LabelHeight = labelHeight;
        LeftMargin = leftMargin;
        TopMargin = topMargin;
        RightMargin = rightMargin;
        BottomMargin = bottomMargin;
        GapSensor = gapSensor;
        FeedSpeed = feedSpeed;
        BurnRate = burnRate;
    }

    public static PrinterConfiguration Create(
        string name,
        string connectionType,
        string portOrAddress,
        int dpi = 203,
        int labelWidth = 104,
        int labelHeight = 38,
        int leftMargin = 5,
        int topMargin = 5,
        int rightMargin = 5,
        int bottomMargin = 5,
        int gapSensor = 0,
        int feedSpeed = 50,
        int burnRate = 80)
    {
        return new PrinterConfiguration(
            name,
            connectionType,
            portOrAddress,
            dpi,
            labelWidth,
            labelHeight,
            leftMargin,
            topMargin,
            rightMargin,
            bottomMargin,
            gapSensor,
            feedSpeed,
            burnRate);
    }

    public void Update(
        string name,
        string connectionType,
        string portOrAddress,
        int dpi,
        int labelWidth,
        int labelHeight,
        int leftMargin,
        int topMargin,
        int rightMargin,
        int bottomMargin,
        int gapSensor,
        int feedSpeed,
        int burnRate)
    {
        Name = NormalizeName(name);
        ConnectionType = string.IsNullOrWhiteSpace(connectionType) ? "ZPL" : connectionType.Trim();
        PortOrAddress = string.IsNullOrWhiteSpace(portOrAddress) ? string.Empty : portOrAddress.Trim();
        Dpi = Math.Clamp(dpi, 152, 1200);
        LabelWidth = Math.Clamp(labelWidth, 20, 400);
        LabelHeight = Math.Clamp(labelHeight, 20, 400);
        LeftMargin = Math.Clamp(leftMargin, 0, 40);
        TopMargin = Math.Clamp(topMargin, 0, 40);
        RightMargin = Math.Clamp(rightMargin, 0, 40);
        BottomMargin = Math.Clamp(bottomMargin, 0, 40);
        GapSensor = Math.Clamp(gapSensor, 0, 50);
        FeedSpeed = Math.Clamp(feedSpeed, 0, 300);
        BurnRate = Math.Clamp(burnRate, 0, 100);
        Touch();
    }

    public void ToggleActive()
    {
        IsActive = !IsActive;
        Touch();
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("اسم الطابعة مطلوب.", nameof(name));
        }

        var trimmed = name.Trim();
        return trimmed.Length > 100 ? trimmed[..100] : trimmed;
    }
}