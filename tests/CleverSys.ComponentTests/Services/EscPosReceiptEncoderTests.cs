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
        // ف = DD، ا = C7، ت = CA، و = E6، ر = D1، ة = C9 في CP1256
        var expected = new byte[] { 0xDD, 0xC7, 0xCA, 0xE6, 0xD1, 0xC9 };

        var bytes = _encoder.Encode("فاتورة");

        Assert.Equal(expected, bytes.Skip(5).ToArray());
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
    public void ResolveTarget_FallsBackToDefaultWhenPreferredIsNotInstalled()
    {
        var target = WindowsRawPrinterTransport.ResolveTarget("مش موجودة", _ => false, () => "Default");

        Assert.Equal("Default", target);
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
