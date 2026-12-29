using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Entities;
using Xunit;

namespace CleverSys.ComponentTests.Services;

public class LabelZplBuilderTests
{
    private readonly LabelZplBuilder _builder = new();

    [Fact]
    public void BuildZpl_StartsWithLabelStartAndEndsWithPrintQuantity()
    {
        var zpl = Zpl();

        Assert.Contains("^XA", zpl);
        Assert.Contains("^XZ", zpl);
        Assert.Contains("^PQ", zpl);
    }

    [Fact]
    public void BuildZpl_Code128_RendersCode128CommandWithValue()
    {
        var zpl = Zpl(value: "SKU-2026");

        Assert.Contains("^BCN,50,Y,N", zpl);
        Assert.Contains("^FDSKU-2026^FS", zpl);
    }

    [Fact]
    public void BuildZpl_QRCode_RendersQrCommand()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.QRCode);
        var zpl = AsString(_builder.BuildZpl(template, TestData.PrinterConfiguration(), "1001"));

        Assert.Contains("^BQN", zpl);
        Assert.DoesNotContain("^BCN", zpl);
    }

    [Fact]
    public void BuildZpl_IncludesLabelSizingFromPrinterDpi()
    {
        // 104mm * 203dpi / 25.4 ≈ 831 dots
        var zpl = Zpl();

        Assert.Contains("^PW831", zpl);
        Assert.Contains("^LL304", zpl);
    }

    [Fact]
    public void BuildZpl_TemplateWithPrice_IncludesTextField()
    {
        var zpl = AsString(_builder.BuildZpl(
            TestData.LabelTemplate(includePrice: true),
            TestData.PrinterConfiguration(),
            new LabelContent("1234567", Name: "Milk 1L", Price: "12.50")));

        Assert.Contains("^A0N", zpl);
        Assert.Contains("^FD12.50^FS", zpl);
    }

    [Fact]
    public void BuildZpl_QrCode_PrefixesErrorCorrectionAndInputMode()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.QRCode);
        var zpl = AsString(_builder.BuildZpl(template, TestData.PrinterConfiguration(), "1001"));

        Assert.Contains("^FDQA,1001^FS", zpl);
    }

    [Fact]
    public void BuildZpl_EmitsCalibrationFromPrinterSettings()
    {
        var printer = TestData.PrinterConfiguration() with { GapSensor = 3, FeedSpeed = 76, BurnRate = 60 };

        var zpl = AsString(_builder.BuildZpl(TestData.LabelTemplate(), printer, "1001"));

        Assert.Contains("^MNY", zpl);   // فيه فجوة ⇒ تعقّب ويب
        Assert.Contains("^PR3", zpl);   // 76 مم/ث ≈ 3 بوصة/ث
        Assert.Contains("^MD6", zpl);   // 60 من 0..100 ⇒ +6
    }

    [Fact]
    public void BuildZpl_WithoutGap_UsesContinuousMediaTracking()
    {
        var zpl = AsString(_builder.BuildZpl(TestData.LabelTemplate(), TestData.PrinterConfiguration(), "1001"));

        Assert.Contains("^MNN", zpl);
    }

    [Fact]
    public void BuildZpl_FillsTextFieldsFromLabelContent()
    {
        var content = new LabelContent("629100000001", Name: "Milk 1L", Price: "12.50", Expiry: "2027-03-01", Warehouse: "Main");

        // الطباعة بقت تحترم علامات الحقول في القالب، فلازم القالب يفعّل الصلاحية والمخزن
        // قبل ما نتوقع ظهورهم — الاختبار القديم كان بيفترض إنهم بيتطبعوا دايمًا.
        var template = TestData.LabelTemplate(includeExpiryDate: true, includeWarehouse: true);
        var zpl = AsString(_builder.BuildZpl(template, TestData.PrinterConfiguration(), content));

        Assert.Contains("^FDMilk 1L^FS", zpl);
        Assert.Contains("^FD12.50^FS", zpl);
        Assert.Contains("^FD2027-03-01^FS", zpl);
        Assert.Contains("^FDMain^FS", zpl);
    }

    [Fact]
    public void BuildZpl_SkipsFieldsWithoutData()
    {
        var content = new LabelContent("629100000001", Name: "Milk 1L");

        var zpl = AsString(_builder.BuildZpl(TestData.LabelTemplate(), TestData.PrinterConfiguration(), content));

        // حقل فاضي في ترتيب القالب ما يطلعش سطر ^FD فاضي
        Assert.DoesNotContain("^FD^FS", zpl);
    }

    [Fact]
    public void BuildGraphicZpl_EmitsBitmapAndNativeBarcode()
    {
        var bitmap = new LabelBitmap(8, 2, new byte[] { 0x80, 0x40 });
        var content = new LabelContent("629100000001", Name: "لبن");

        var zpl = AsString(_builder.BuildGraphicZpl(
            bitmap,
            TestData.LabelTemplate(),
            TestData.PrinterConfiguration(),
            content));

        Assert.Contains("^GFA,2,2,1,8040", zpl);
        Assert.Contains("^BCN", zpl);
        Assert.Contains("^FD629100000001^FS", zpl);
        Assert.DoesNotContain("^A0N", zpl);
    }

    private string Zpl(string value = "1234567", bool includePrice = true) =>
        AsString(_builder.BuildZpl(
            TestData.LabelTemplate(includePrice: includePrice),
            TestData.PrinterConfiguration(),
            value));

    private static string AsString(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}