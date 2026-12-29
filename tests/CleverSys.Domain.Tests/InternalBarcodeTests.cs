using CleverSys.Domain.Common;

namespace CleverSys.Domain.Tests;

/// <summary>
/// باركود التوليد الداخلي: EAN-13 صالح، بادئته داخل نطاق الاستخدام الداخلي 200–299،
/// ورقم تحققه صح — أي خطأ هنا معناه ملصق مش بيتقرأ على الكاشير.
/// </summary>
public sealed class InternalBarcodeTests
{
    [Theory]
    [InlineData("400638133393", 1)] // EAN-13 معروف: 4006381333931
    [InlineData("978030640615", 7)] // ISBN معروف: 9780306406157
    [InlineData("200000000000", 8)]
    [InlineData("299999999999", 1)]
    public void CheckDigit_MatchesKnownEan13Values(string body, int expected) =>
        Assert.Equal(expected, InternalBarcode.CheckDigit(body));

    [Fact]
    public void Create_AppendsCheckDigit() =>
        Assert.Equal("4006381333931", InternalBarcode.Create("400638133393"));

    [Fact]
    public void CheckDigit_RejectsWrongLength() =>
        Assert.Throws<ArgumentException>(() => InternalBarcode.CheckDigit("123"));

    [Fact]
    public void CheckDigit_RejectsNonDigits() =>
        Assert.Throws<ArgumentException>(() => InternalBarcode.CheckDigit("40063813339X"));

    [Fact]
    public void Generate_ProducesValidInternalEan13()
    {
        var random = new Random(2026);

        for (var i = 0; i < 500; i++)
        {
            var code = InternalBarcode.Generate(random);

            Assert.Equal(13, code.Length);
            Assert.True(code.All(char.IsAsciiDigit));
            Assert.InRange(int.Parse(code[..3]), InternalBarcode.MinPrefix, InternalBarcode.MaxPrefix);
            Assert.True(InternalBarcode.IsInternalUse(code), $"باركود غير صالح: {code}");
        }
    }

    [Fact]
    public void Generate_AvoidsScalePrefix()
    {
        var random = new Random(7);

        for (var i = 0; i < 500; i++)
        {
            var code = InternalBarcode.Generate(random, "24");

            Assert.False(code.StartsWith("24", StringComparison.Ordinal), $"باركود بيتلخبط مع الميزان: {code}");
            Assert.True(InternalBarcode.IsInternalUse(code));
        }
    }

    [Fact]
    public void Generate_IsDeterministicForASeed() =>
        Assert.Equal(InternalBarcode.Generate(new Random(99)), InternalBarcode.Generate(new Random(99)));

    [Theory]
    [InlineData("4006381333931")] // بادئة 400 — باركود مصنع، مش داخلي
    [InlineData("9780306406157")]
    [InlineData("2000000000000")] // ١٣ رقم لكن رقم التحقق غلط
    [InlineData("20000000000")]
    [InlineData("")]
    [InlineData(null)]
    public void IsInternalUse_RejectsForeignOrMalformedCodes(string? code) =>
        Assert.False(InternalBarcode.IsInternalUse(code));

    [Fact]
    public void IsInternalUse_AcceptsGeneratedCode()
    {
        var code = InternalBarcode.Generate(new Random(5));

        Assert.True(InternalBarcode.IsInternalUse(code));
    }
}
