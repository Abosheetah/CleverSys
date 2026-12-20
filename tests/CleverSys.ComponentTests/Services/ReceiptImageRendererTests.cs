using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// اختبارات رسم الريسيت كصورة — الهدف: صورة PNG بعرض ورق 80 مم فيها محتوى فعلي.
/// </summary>
public class ReceiptImageRendererTests
{
    private static readonly DateTime DocumentDate = new(2026, 9, 28, 14, 30, 0);

    private readonly ReceiptImageRenderer _renderer = new();

    private static ReceiptDocumentData Document() =>
        new(
            new List<KeyValuePair<string, decimal>>
            {
                new("شامبو × 2", 40m),
                new("مياه × 1", 15m),
            },
            DocumentDate,
            "أحمد علي",
            60m,
            5m,
            null,
            55m,
            "نقدي",
            60m,
            5m);

    private static PrintJobDto Job() =>
        TestData.PrintJob(number: "SALE-100", docType: ReceiptDocumentType.SaleReceipt);

    [Fact]
    public void BuildPng_ProducesPngWithReceiptWidth()
    {
        var png = _renderer.BuildPng(
            Job(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.Thermal80, paperWidthMm: 80),
            TestData.CompanyProfile(),
            TestData.Branch(),
            Document());

        Assert.True(png.Length > 1000, "الصورة صغيرة جداً — قد تكون فاضية.");
        var image = PngImage.Decode(png);
        // 72 مم عند 203 نقطة/بوصة ≈ 576 نقطة
        Assert.InRange(image.Width, 560, 590);
        Assert.True(image.Height > 100, "ارتفاع الصورة أقل من المتوقع.");
    }

    [Fact]
    public void BuildPng_RendersDarkPixelsForText()
    {
        var png = _renderer.BuildPng(
            Job(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.Thermal80, paperWidthMm: 80),
            TestData.CompanyProfile(),
            TestData.Branch(),
            Document());

        var image = PngImage.Decode(png);
        var darkPixels = image.Luminance.Count(value => value < 128);

        Assert.True(darkPixels > 500, $"عدد البكسلات السوداء قليل جداً ({darkPixels}) — النص مش بيترسم.");
    }

    [Fact]
    public void BuildPng_RasterEncodesWithoutError()
    {
        var png = _renderer.BuildPng(
            Job(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.Thermal80, paperWidthMm: 80),
            TestData.CompanyProfile(),
            TestData.Branch(),
            Document());

        var payload = EscPosRasterEncoder.WrapForPrinter(
            EscPosRasterEncoder.EncodeRaster(PngImage.Decode(png)));

        Assert.Equal(new byte[] { 0x1B, 0x40 }, payload[..2]);
        Assert.Equal(new byte[] { 0x1D, 0x56, 0x42, 0x00 }, payload[^4..]);
        Assert.True(payload.Length > 5000, "بيانات الصورة المرسلة للطابعة صغيرة جداً.");
    }
}
