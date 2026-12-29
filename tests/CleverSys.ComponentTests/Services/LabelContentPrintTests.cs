using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// الملصق لازم يطبع الاسم والسعر والصلاحية فعلياً — قبل كده كانت الحقول
/// بتطلع نصاً فارغاً والملصق بيخرج ناقص بدون أي تحذير.
/// الحقول النصية في ZPL بتتحكم فيها علامات القالب (سعر/صلاحية/مخزن)، فكل اختبار
/// بيفعّل اللي بيختبره بدل ما يفترض إنه مفعّل.
/// </summary>
public sealed class LabelContentPrintTests
{
    private readonly LabelZplBuilder _builder = new();

    [Fact]
    public void BuildZpl_WithContent_PrintsNameAndPrice()
    {
        var zpl = Build(new LabelContent("1234567", Name: "Tea 250g", Price: "125.50"));

        Assert.Contains("Tea 250g", zpl);
        Assert.Contains("125.50", zpl);
    }

    [Fact]
    public void BuildZpl_WithExpiryAndWarehouseEnabled_PrintsBothFields()
    {
        var template = TestData.LabelTemplate(includeExpiryDate: true, includeWarehouse: true);

        var zpl = Build(
            new LabelContent("1234567", Name: "Tea", Expiry: "2027-03-31", Warehouse: "Main store"),
            template);

        Assert.Contains("2027-03-31", zpl);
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
    public void BuildGraphicZpl_WithArabicName_SendsTextAsBitmapNotAsRawText()
    {
        var template = TestData.LabelTemplate();
        var printer = TestData.PrinterConfiguration();
        var content = new LabelContent("1234567", Name: "شاي العروسة 250 جم");

        // العربي بيترسم صورة (^GFA) لأن ZPL مفيش فيه تشكيل عربي، والباركود بيفضل أمر أصلي.
        var bitmap = new LabelBitmap(8, 2, new byte[] { 0x80, 0x01 });
        var zpl = Encoding.UTF8.GetString(_builder.BuildGraphicZpl(bitmap, template, printer, content));

        Assert.Contains("^GFA", zpl);
        Assert.Contains("^BCN", zpl);
        Assert.DoesNotContain("شاي العروسة", zpl);
    }

    private string Build(LabelContent content, LabelTemplateDto? template = null)
    {
        var printer = TestData.PrinterConfiguration();

        var bytes = _builder.BuildZpl(template ?? TestData.LabelTemplate(), printer, content, copies: 1);
        return Encoding.UTF8.GetString(bytes);
    }
}
