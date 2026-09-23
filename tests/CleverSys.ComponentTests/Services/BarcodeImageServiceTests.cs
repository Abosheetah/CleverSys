using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Entities;
using Xunit;

namespace CleverSys.ComponentTests.Services;

public class BarcodeImageServiceTests
{
    private readonly BarcodeImageService _service = new();

    [Fact]
    public void SvgDataUri_Code128_ProducesDataUriSvgWithBars()
    {
        var uri = _service.SvgDataUri("ABC-123", BarcodeSymbology.Code128, 60);

        Assert.StartsWith("data:image/svg+xml;charset=utf-8,", uri);
        var svg = Uri.UnescapeDataString(uri[(uri.IndexOf(',') + 1)..]);
        Assert.Contains("<svg", svg);
        Assert.Contains("<rect", svg);
    }

    [Fact]
    public void SvgDataUri_QRCode_ProducesSettableDataUri()
    {
        var uri = _service.SvgDataUri("1001", BarcodeSymbology.QRCode, 80);

        Assert.StartsWith("data:image/svg+xml;charset=utf-8,", uri);
        Assert.Contains("%3Csvg", uri);
    }

    [Fact]
    public void SvgDataUri_EAN13_RequiresTwelveOrThirteenDigits()
    {
        Assert.ThrowsAny<Exception>(() => _service.SvgDataUri("NOT-A-BARCODE", BarcodeSymbology.EAN13, 60));
    }
}