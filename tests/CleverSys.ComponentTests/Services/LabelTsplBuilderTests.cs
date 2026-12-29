using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Entities;
using Xunit;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// أوامر TSPL لملصق الباركود: الأبعاد من إعدادات الطابعة، الباركود بأمر TSPL،
/// والنص العربي كصورة BITMAP بعرض مطابق لعرض الملصق المعلن في SIZE.
/// </summary>
public class LabelTsplBuilderTests
{
    private readonly LabelTsplBuilder _builder = new();

    private static PrinterConfigurationDto Xprinter(
        int labelWidth = 56,
        int labelHeight = 40,
        int gap = 2,
        string connectionType = "TSPL") =>
        new(Guid.NewGuid(), "Xprinter XP-235B", connectionType, "USB", 203,
            labelWidth, labelHeight, 5, 5, 5, 5, gap, 50, 80, true);

    [Fact]
    public void BuildTspl_StartsWithSizeGapCls_AndEndsWithPrintCopies()
    {
        var tspl = Text(_builder.BuildTspl(TestData.LabelTemplate(), Xprinter(), "629100000001", copies: 2));

        Assert.StartsWith("SIZE 56 mm,40 mm\r\n", tspl);
        Assert.Contains("GAP 2 mm,0 mm\r\n", tspl);
        Assert.Contains("CLS\r\n", tspl);
        Assert.EndsWith("PRINT 1,2\r\n", tspl);
    }

    [Fact]
    public void BuildTspl_ContinuousMedia_DeclaresZeroGap()
    {
        var tspl = Text(_builder.BuildTspl(TestData.LabelTemplate(), Xprinter(gap: 0), "629100000001"));

        Assert.Contains("GAP 0 mm,0 mm\r\n", tspl);
        Assert.EndsWith("PRINT 1,1\r\n", tspl);
    }

    [Fact]
    public void BuildTspl_Code128_WritesNativeBarcodeCommandAtLeftAndTopMargin()
    {
        // القالب فيه اسم وسعر بعد الباركود، فلازم المحتوى يحملهم عشان سطر النص يترسم أصلًا.
        var content = new LabelContent("629100000001", Name: "Milk 1L", Price: "25.00");
        var tspl = Text(_builder.BuildTspl(TestData.LabelTemplate(), Xprinter(), content));

        // 5 مم × 203 dpi = 40 نقطة لكل من الهامش الأيسر والأعلى.
        // الارتفاع بيتحسب من سياسة توزيع الملصق (الباركود ~60% والنص الباقي)،
        // فبنتأكد من الشكل والأرقام المهمة بدل رقم ثابت بيكسر مع كل تعديل توزيع.
        var barcode = System.Text.RegularExpressions.Regex.Match(
            tspl, @"^BARCODE 40,40,""128"",(\d+),1,0,2,4,""629100000001""\r?$",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        Assert.True(barcode.Success, "أمر BARCODE الأصلي مش موجود بالشكل المتوقع:\n" + tspl);

        var height = int.Parse(barcode.Groups[1].Value);
        Assert.InRange(height, 10, 319);

        // النص تحت الباركود مباشرة
        Assert.Contains($"TEXT 40,{40 + height},\"TSS24.BF2\",0,", tspl);
    }

    [Fact]
    public void BuildTspl_QrCode_UsesQrCodeCommandWithEccLevel()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.QRCode);

        var tspl = Text(_builder.BuildTspl(template, Xprinter(), "1001"));

        Assert.Contains("QRCODE 40,40,M,", tspl);
        Assert.Contains(",A,0,\"1001\"\r\n", tspl);
        Assert.DoesNotContain("BARCODE", tspl);
    }

    [Fact]
    public void BuildTspl_EscapesQuotesAndBackslashesInFieldValues()
    {
        var content = new LabelContent("629100000001", Name: "Milk \"1L\" \\ extra");

        var tspl = Text(_builder.BuildTspl(TestData.LabelTemplate(), Xprinter(), content));

        Assert.Contains("\\\"1L\\\"", tspl);
        Assert.Contains("\\\\ extra", tspl);
    }

    [Fact]
    public void BuildGraphicTspl_PadsBitmapRowsToTheDeclaredLabelWidth()
    {
        // صورة 8 نقطة عرض وصفّين — لازم تتبعت بعرض الملصق 56 بايت (448 نقطة) وصفوف مكمّلة بأصفار
        var bitmap = new LabelBitmap(8, 2, new byte[] { 0x80, 0x01 });

        var tspl = Text(_builder.BuildGraphicTspl(bitmap, TestData.LabelTemplate(), Xprinter(), new LabelContent("629100000001")));

        // الموضع الرأسي بيتحسب من توزيع الملصق، والمهم: العرض 56 بايت (عرض الملصق) والارتفاع 2.
        var header = System.Text.RegularExpressions.Regex.Match(tspl, "BITMAP 0,(\\d+),56,2,0,", System.Text.RegularExpressions.RegexOptions.Multiline);
        Assert.True(header.Success, "أمر BITMAP مش موجود بالشكل المتوقع:\n" + tspl);

        var data = tspl.Substring(header.Index + header.Length);
        data = data.Substring(0, data.IndexOf("\r\n", StringComparison.Ordinal));
        // البيانات بقت بايتات خام (مش نص سداسي): 56 بايت لكل صف × صفّين.
        Assert.Equal(56 * 2, data.Length);

        // أول بايت = عكس أول 8 نقط (TSPL بتعتبر 0 أسود)، فـ0x80 بتتبعت 0x7F.
        Assert.Equal((char)0x7F, data[0]);
    }

    [Fact]
    public void Resolve_EmptyConnectionType_DefaultsToTspl()
    {
        var printer = Xprinter(connectionType: string.Empty);

        Assert.Equal(LabelCommandLanguage.Tspl, LabelPrinterLanguage.Resolve(printer));
    }

    [Theory]
    [InlineData("ZPL")]
    [InlineData("EPL")]
    [InlineData("USB")]
    public void Resolve_LegacyConnectionTypes_KeepTheZplPath(string connectionType)
    {
        var printer = Xprinter(connectionType: connectionType);

        Assert.Equal(LabelCommandLanguage.Zpl, LabelPrinterLanguage.Resolve(printer));
    }

    [Theory]
    [InlineData("TSPL")]
    [InlineData("tspl")]
    public void Resolve_TsplConnectionType_SelectsTspl(string connectionType)
    {
        var printer = Xprinter(connectionType: connectionType);

        Assert.Equal(LabelCommandLanguage.Tspl, LabelPrinterLanguage.Resolve(printer));
    }

    private static string Text(byte[] payload) => Encoding.ASCII.GetString(payload);
}
