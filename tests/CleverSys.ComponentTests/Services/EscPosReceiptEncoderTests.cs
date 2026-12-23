using System.Text;
using CleverSys.App.Services.Printing;
using Xunit;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// فحوصات على البايتات اللي بتوصل الطابعة الحرارية — مش على النص.
/// </summary>
public class EscPosReceiptEncoderTests
{
    private readonly EscPosReceiptEncoder _encoder = new();

    [Fact]
    public void Encode_StartsWithInitializeAndArabicCodePageSelection()
    {
        var bytes = _encoder.Encode("فاتورة");

        Assert.Equal(new byte[] { 0x1B, 0x40, 0x1B, 0x74, EscPosReceiptEncoder.ArabicCodePageIndex }, bytes.Take(5).ToArray());
    }

    [Fact]
    public void Encode_UsesCp1256BytesForArabicLetters()
    {
        // "فاتورة" بتتبعت معكوسة للطابعة: ة = C9، ر = D1، و = E6، ت = CA، ا = C7، ف = DD
        var expected = new byte[] { 0xC9, 0xD1, 0xE6, 0xCA, 0xC7, 0xDD };

        var bytes = _encoder.Encode("فاتورة");

        Assert.Equal(expected, bytes.Skip(5).ToArray());
    }

    [Fact]
    public void Encode_ReversesArabicWordsButKeepsDigitsInOrder()
    {
        // الطابعة مش بتعمل bidi، فالسطر بيتبعت بترتيب بصري: 123 مقر ةروتاف
        var text = Decode(_encoder.Encode("فاتورة رقم 123"));

        Assert.Equal("123 مقر ةروتاف", text);
    }

    [Fact]
    public void Encode_KeepsDecimalAmountsIntactInsideArabicLines()
    {
        var text = Decode(_encoder.Encode("الإجمالي 120.00"));

        Assert.Equal("120.00 يلامجإلا", text);
    }

    [Fact]
    public void Encode_KeepsThousandsSeparatorsIntact()
    {
        var text = Decode(_encoder.Encode("الإجمالي: 1,500.50 ج.م"));

        Assert.Equal("م.ج 1,500.50: يلامجإلا", text);
    }

    [Fact]
    public void Encode_LeavesLinesWithoutArabicUntouched()
    {
        var text = Decode(_encoder.Encode("Total 120.00"));

        Assert.Equal("Total 120.00", text);
    }

    [Fact]
    public void Encode_ReversesArabicEvenWhenTheLineCarriesEscPosCommands()
    {
        // أمر الخط المضاعف قبل الاسم وبعده — الأوامر بتفضل في مكانها والعربي بيتعكس
        var text = Decode(_encoder.Encode("\u001B\u0021\u0010شركة النور\u001B\u0021\u0000"));

        Assert.Equal("\u001B\u0021\u0010رونلا ةكرش\u001B\u0021\u0000", text);
    }

    [Fact]
    public void Encode_DoesNotReverseCommandLines()
    {
        // سطر فيه أوامر ESC/POS مايتلمسش، وإلا أمر القطع يتقلب ويتعطّل
        var bytes = _encoder.Encode("إيصال\n\u001D\u0056\u0042\u0000");

        Assert.Equal(new byte[] { 0x1D, 0x56, 0x42, 0x00 }, bytes.Skip(bytes.Length - 4).ToArray());
    }

    private static string Decode(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(EscPosReceiptEncoder.ArabicWindowsCodePage).GetString(bytes.Skip(5).ToArray());
    }

    [Fact]
    public void Encode_DoesNotEmitUtf8ForArabicText()
    {
        const string text = "فاتورة";

        var bytes = _encoder.Encode(text);

        Assert.NotEqual(Encoding.UTF8.GetBytes(text), bytes.Skip(5).ToArray());
        Assert.Equal(6, bytes.Length - 5);
    }

    [Fact]
    public void Encode_KeepsEscPosCutCommandAtTheEnd()
    {
        const string text = "إيصال\n\u001D\u0056\u0042\u0000";

        var bytes = _encoder.Encode(text);

        Assert.Equal(new byte[] { 0x1D, 0x56, 0x42, 0x00 }, bytes.Skip(bytes.Length - 4).ToArray());
    }

    [Fact]
    public void Encode_ReplacesCharactersOutsideTheCodePageWithQuestionMark()
    {
        // حرف CJK مش موجود في CP1256 → بديل '?' واحد
        var bytes = _encoder.Encode("漢");

        Assert.Equal(new byte[] { 0x3F }, bytes.Skip(5).ToArray());
    }

    [Fact]
    public void Encode_EmitsOneReplacementPerUtf16CodeUnit()
    {
        // الإيموجي زوج بديل (2 code units) → بديلين
        var bytes = _encoder.Encode("😀");

        Assert.Equal(new byte[] { 0x3F, 0x3F }, bytes.Skip(5).ToArray());
    }

    [Fact]
    public void Encode_KeepsAsciiDigitsAndDecimalPointIntact()
    {
        var bytes = _encoder.Encode("120.00");

        Assert.Equal(Encoding.ASCII.GetBytes("120.00"), bytes.Skip(5).ToArray());
    }
}

/// <summary>
/// اختيار الطابعة: الاسم المطلوب لو مثبت، وإلا الافتراضية، وإلا خطأ واضح.
/// </summary>
public class WindowsRawPrinterTransportTests
{
    [Fact]
    public void ResolveTarget_UsesPreferredPrinterWhenInstalled()
    {
        var target = WindowsRawPrinterTransport.ResolveTarget(" XP-80C ", _ => true, () => "Default");

        Assert.Equal("XP-80C", target);
    }

    [Fact]
    public void ResolveTarget_ThrowsWhenPreferredIsNotInstalled()
    {
        // السقوط الصامت على الافتراضية اتشال: المهمة تفشل باسم الطابعة المطلوبة بدل ما تتطبع في مكان تاني.
        var error = Assert.Throws<InvalidOperationException>(() =>
            WindowsRawPrinterTransport.ResolveTarget("مش موجودة", _ => false, () => "Default"));

        Assert.Contains("مش موجودة", error.Message);
    }

    [Fact]
    public void ResolveTarget_FallsBackToDefaultWhenNoPreferredName()
    {
        var target = WindowsRawPrinterTransport.ResolveTarget(null, _ => true, () => "Default");

        Assert.Equal("Default", target);
    }

    [Fact]
    public void ResolveTarget_ThrowsWhenNoPrinterIsAvailable()
    {
        Assert.Throws<InvalidOperationException>(() =>
            WindowsRawPrinterTransport.ResolveTarget(" ", _ => false, () => null));
    }
}
