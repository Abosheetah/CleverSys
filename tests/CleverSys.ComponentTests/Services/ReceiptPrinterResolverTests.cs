using CleverSys.App.Services.Printing;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// ترتيب اختيار طابعة الريسيت: المطلوب مع المهمة ← الإعداد المحلي ← الافتراضية في ويندوز (null).
/// </summary>
public sealed class ReceiptPrinterResolverTests
{
    [Fact]
    public void Resolve_PrefersJobPrinter()
    {
        Assert.Equal("Job Printer", ReceiptPrinterResolver.Resolve("  Job Printer ", () => "Local Printer"));
    }

    [Fact]
    public void Resolve_FallsBackToLocalSetting()
    {
        Assert.Equal("Local Printer", ReceiptPrinterResolver.Resolve(null, () => "  Local Printer  "));
    }

    [Fact]
    public void Resolve_EmptyLocalSetting_MeansWindowsDefault()
    {
        Assert.Null(ReceiptPrinterResolver.Resolve("   ", () => "   "));
    }

    [Fact]
    public void Resolve_NoLocalSetting_MeansWindowsDefault()
    {
        Assert.Null(ReceiptPrinterResolver.Resolve(null, () => null));
    }

    [Fact]
    public void Resolve_WithoutSettingReader_MeansWindowsDefault()
    {
        Assert.Null(ReceiptPrinterResolver.Resolve(null, null));
    }
}
