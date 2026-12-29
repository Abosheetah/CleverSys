using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// الملصق لازم يطبع الاسم والسعر والصلاحية فعلياً — قبل كده كانت الحقول
/// بتطلع نصاً فارغاً والملصق بيخرج ناقص بدون أي تحذير.
/// النص العربي بيتحول صورة (تشكيل ZPL مبيعرفوش)، فالتأكيدات هنا على نص لاتيني
/// عشان نتأكد إن السطر نفسه اتبني بالحقول الصح.
/// </summary>
public sealed class LabelContentPrintTests
{
    private readonly LabelZplBuilder _builder = new();

    [Fact]
    public void BuildZpl_WithContent_PrintsNamePriceAndExpiry()
    {
        var zpl = Build(new LabelContent(
            "1234567",
            Name: "Tea 250g",
            Price: "125.50",
            Expiry: "2027-03-31"));

        Assert.Contains("Tea 250g", zpl);
        Assert.Contains("125.50", zpl);
        Assert.Contains("2027-03-31", zpl);
    }

    [Fact]
    public void BuildZpl_WithWarehouse_PrintsWarehouseLine()
    {
        var zpl = Build(new LabelContent("1234567", Name: "Tea", Warehouse: "Main store"));

        Assert.Contains("Main store", zpl);
    }

    [Fact]
    public void BuildZpl_WithoutContent_StaysValidAndPrintsNoValues()
    {
        var zpl = Build(new LabelContent("1234567"));

        Assert.Contains("^XA", zpl);
        Assert.Contains("^XZ", zpl);
        Assert.Contains("^BCN", zpl);
        Assert.DoesNotContain("125.50", zpl);
    }

    [Fact]
    public void BuildZpl_WithArabicName_SendsTextAsGraphicNotAsRawZplText()
    {
        var zpl = Build(new LabelContent("1234567", Name: "شاي العروسة 250 جم"));

        // العربي بيترسم صورة (^GFA) لأن ZPL مفيش فيه تشكيل عربي.
        Assert.Contains("^GFA", zpl);
        Assert.DoesNotContain("شاي العروسة", zpl);
    }

    private string Build(LabelContent content)
    {
        var template = TestData.LabelTemplate();
        var printer = TestData.PrinterConfiguration();

        var bytes = _builder.BuildZpl(template, printer, content, copies: 1);
        return Encoding.UTF8.GetString(bytes);
    }
}
