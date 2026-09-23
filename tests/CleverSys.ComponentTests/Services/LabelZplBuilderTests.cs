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
        var zpl = Zpl(includePrice: true);

        Assert.Contains("^A0N", zpl);
    }

    private string Zpl(string value = "1234567", bool includePrice = true) =>
        AsString(_builder.BuildZpl(
            TestData.LabelTemplate(includePrice: includePrice),
            TestData.PrinterConfiguration(),
            value));

    private static string AsString(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}