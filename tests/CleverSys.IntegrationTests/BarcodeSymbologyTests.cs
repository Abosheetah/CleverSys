using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Entities;

namespace CleverSys.IntegrationTests;

/// <summary>
/// قيم الباركود القصيرة (زي كود صنف «42») كانت بتفشل على قالب EAN13، لأن ZXing بيرفض
/// أي قيمة مش 12 أو 13 رقم ويرمي ArgumentException. المطلوب: رجوع تلقائي لـCode128
/// بدل الاستثناء، في المعاينة وفي الطباعة.
/// </summary>
public sealed class BarcodeSymbologyTests
{
    [Theory]
    [InlineData("42")]
    [InlineData("1234567")]
    [InlineData("")]
    [InlineData("ABC-42")]
    [InlineData("6291041500214")] // 13 رقم بس كود التحقق غلط (الصح 3)
    public void Resolve_InvalidEan13Value_FallsBackToCode128(string value)
    {
        Assert.Equal(BarcodeSymbology.Code128, BarcodeValuePolicy.Resolve(BarcodeSymbology.EAN13, value));
    }

    [Theory]
    [InlineData("629104150021")]  // 12 رقم
    [InlineData("6291041500213")] // 13 رقم بكود تحقق صحيح
    public void Resolve_ValidEan13Value_KeepsEan13(string value)
    {
        Assert.Equal(BarcodeSymbology.EAN13, BarcodeValuePolicy.Resolve(BarcodeSymbology.EAN13, value));
    }

    [Fact]
    public void Resolve_QrAndDataMatrix_KeepTheirSymbology()
    {
        Assert.Equal(BarcodeSymbology.QRCode, BarcodeValuePolicy.Resolve(BarcodeSymbology.QRCode, "42"));
        Assert.Equal(BarcodeSymbology.DataMatrix, BarcodeValuePolicy.Resolve(BarcodeSymbology.DataMatrix, "42"));
    }

    /// <summary>الحالة اللي كسرت جهاز العميل: كود «42» مع قالب EAN13 كان بيرمي استثناء.</summary>
    [Fact]
    public void SvgDataUri_ShortValueWithEan13Template_RendersAsCode128()
    {
        var service = new BarcodeImageService();

        var svg = service.SvgDataUri("42", BarcodeSymbology.EAN13, 50);

        Assert.StartsWith("data:image/svg+xml", svg);
    }

    [Fact]
    public void SvgDataUri_ValidEan13_Renders()
    {
        var service = new BarcodeImageService();

        var svg = service.SvgDataUri("6291041500213", BarcodeSymbology.EAN13, 50);

        Assert.StartsWith("data:image/svg+xml", svg);
    }
}
