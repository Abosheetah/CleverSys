using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Domain.Entities;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Services;

public class LabelBarcodeComposerTests
{
    private static PrinterConfigurationDto Printer(int widthMm = 38, int heightMm = 25, int dpi = 203) =>
        new(Guid.NewGuid(), "Xprinter XP-235B", "ESCPOS", "USB", dpi, widthMm, heightMm, 2, 2, 2, 2, 0, 50, 80, true);

    [Fact]
    public void Choose_ThirteenDigitsWithValidCheckDigit_UsesEan13AndDropsCheckDigit()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128);

        var (symbology, value) = LabelBarcodeComposer.Choose(template, "6291041500213");

        Assert.Equal(BarcodeSymbology.EAN13, symbology);
        Assert.Equal("629104150021", value);
    }

    [Fact]
    public void Choose_ThirteenDigitsWithWrongCheckDigit_StaysCode128()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128);

        var (symbology, value) = LabelBarcodeComposer.Choose(template, "6291041500219");

        Assert.Equal(BarcodeSymbology.Code128, symbology);
        Assert.Equal("6291041500219", value);
    }

    [Fact]
    public void Choose_ShortNumber_StaysCode128()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128);

        var (symbology, value) = LabelBarcodeComposer.Choose(template, "15");

        Assert.Equal(BarcodeSymbology.Code128, symbology);
        Assert.Equal("15", value);
    }

    [Fact]
    public void Choose_ExplicitQrTemplate_IsHonoured()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.QRCode);

        var (symbology, value) = LabelBarcodeComposer.Choose(template, "6291041500213");

        Assert.Equal(BarcodeSymbology.QRCode, symbology);
        Assert.Equal("6291041500213", value);
    }

    [Fact]
    public void Choose_ExplicitEan13Template_TrimsToTwelveDigits()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.EAN13);

        var (symbology, value) = LabelBarcodeComposer.Choose(template, "6291041500213");

        Assert.Equal(BarcodeSymbology.EAN13, symbology);
        Assert.Equal("629104150021", value);
    }

    [Theory]
    [InlineData("629104150021", 3)]
    [InlineData("400638133393", 1)]
    public void Ean13CheckDigit_MatchesKnownValues(string twelve, int expected) =>
        Assert.Equal(expected, LabelBarcodeComposer.Ean13CheckDigit(twelve));

    [Fact]
    public void Compose_LabelMatchesPrinterResolution()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128, barcodeHeight: 50);
        var content = new LabelContent("6291041500213");

        var bitmap = LabelBarcodeComposer.Compose(content, template, Printer(), textBitmap: null);

        Assert.Equal(304, bitmap.WidthDots);   // 38 مم عند 203 dpi
        Assert.Equal(200, bitmap.HeightDots);  // 25 مم عند 203 dpi
    }

    /// <summary>
    /// أهم اختبار: الأعمدة لازم تكون بعروض مختلفة (1..4 وحدة). الأعمدة المتساوية معناها
    /// إن اللي اترسم مش باركود حقيقي — وده اللي كان بيطلع على الورق.
    /// </summary>
    [Fact]
    public void Compose_DrawsBarcodeWithVariableWidthBars()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128, barcodeHeight: 50);
        var content = new LabelContent("6291041500213");

        var bitmap = LabelBarcodeComposer.Compose(content, template, Printer(), textBitmap: null);

        // الصف الثابت 4 بقى جوه الهامش العلوي (2 مم ≈ 16 نقطة) بعد ما الرسم بقى يحترم الهوامش،
        // فبنقرأ أول صف فيه باركود فعلاً — وده كمان بيتأكد إن الملصق مش فاضي.
        var row = FirstDarkRow(bitmap);
        Assert.True(row >= 0, "الملصق فاضي — مفيش أي باركود مرسوم");

        var runs = RunLengths(bitmap, row);
        Assert.True(runs.Count >= 10, $"عدد الأعمدة قليل جدًا: {runs.Count}");
        Assert.True(runs.Distinct().Count() >= 3, $"كل الأعمدة بنفس العرض: {string.Join(',', runs.Distinct())}");
    }

    [Fact]
    public void Compose_Ean13BarcodeFitsInsideLabelAndUsesAtLeastTwoDotsPerModule()
    {
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.Code128, barcodeHeight: 50);
        var content = new LabelContent("6291041500213");

        var bitmap = LabelBarcodeComposer.Compose(content, template, Printer(), textBitmap: null);

        // آخر عمود مطبوع لازم يكون جوه عرض الملصق — بنقيسه على صف فيه باركود فعلاً.
        var row = FirstDarkRow(bitmap);
        Assert.True(row >= 0, "الملصق فاضي — مفيش أي باركود مرسوم");

        var lastDark = LastDarkColumn(bitmap, row);
        Assert.InRange(lastDark, 1, bitmap.WidthDots - 1);

        var runs = RunLengths(bitmap, row);
        Assert.True(runs.Min() >= LabelBarcodeComposer.MinModuleDots - 1, $"وحدة أرفع من اللازم: {runs.Min()}");
    }

    private static List<int> RunLengths(LabelBitmap bitmap, int row)
    {
        var runs = new List<int>();
        var current = false;
        var length = 0;
        for (var x = 0; x < bitmap.WidthDots; x++)
        {
            var isDark = (bitmap.Bits[(row * bitmap.BytesPerRow) + (x >> 3)] & (0x80 >> (x & 7))) != 0;
            if (isDark == current)
            {
                length++;
                continue;
            }

            if (length > 0)
            {
                runs.Add(length);
            }

            current = isDark;
            length = 1;
        }

        if (length > 0)
        {
            runs.Add(length);
        }

        return runs;
    }

    /// <summary>أول صف فيه بكسل أسود — الباركود مش بالضرورة بيبدأ من أول الملصق (هامش علوي).</summary>
    private static int FirstDarkRow(LabelBitmap bitmap)
    {
        for (var y = 0; y < bitmap.HeightDots; y++)
        {
            for (var x = 0; x < bitmap.WidthDots; x++)
            {
                if ((bitmap.Bits[(y * bitmap.BytesPerRow) + (x >> 3)] & (0x80 >> (x & 7))) != 0)
                {
                    return y;
                }
            }
        }

        return -1;
    }

    private static int LastDarkColumn(LabelBitmap bitmap, int row)
    {
        for (var x = bitmap.WidthDots - 1; x >= 0; x--)
        {
            var isDark = (bitmap.Bits[(row * bitmap.BytesPerRow) + (x >> 3)] & (0x80 >> (x & 7))) != 0;
            if (isDark)
            {
                return x;
            }
        }

        return -1;
    }
}
