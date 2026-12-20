using CleverSys.App.Services.Printing;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// اختبارات تحويل الصورة لأمر ESC/POS النقطي (GS v 0) — البايتات بالظبط زي ما الطابعة بتستقبلها.
/// </summary>
public class EscPosRasterEncoderTests
{
    private static PngImage Image(int width, int height, params byte[][] rows)
    {
        var luminance = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            Array.Copy(rows[y], 0, luminance, y * width, width);
        }

        return PngImage.FromLuminance(width, height, luminance);
    }

    [Fact]
    public void EncodeRaster_PacksBlackPixelsAsBitsAndCropsBlankRows()
    {
        // صف أبيض فوق، صف بنمط، صف أبيض تحت — الهوامش لازم تتقص
        var image = Image(
            8,
            3,
            new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 },
            new byte[] { 0, 255, 0, 255, 0, 255, 0, 255 },
            new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 });

        var raster = EscPosRasterEncoder.EncodeRaster(image);

        // 1D 76 30 00، عرض 8 نقاط = بايت واحد، ارتفاع صف واحد، ثم البتات 0xAA
        Assert.Equal(new byte[] { 0x1D, 0x76, 0x30, 0x00, 0x01, 0x00, 0x01, 0x00, 0xAA }, raster);
    }

    [Fact]
    public void EncodeRaster_PadsRowsToWholeBytes()
    {
        // 10 نقاط = بايتين لكل صف، والبتات الزيادة تفضل بيضاء
        var image = Image(
            10,
            1,
            new byte[] { 0, 0, 255, 255, 255, 255, 255, 255, 255, 255 });

        var raster = EscPosRasterEncoder.EncodeRaster(image);

        Assert.Equal(new byte[] { 0x1D, 0x76, 0x30, 0x00, 0x02, 0x00, 0x01, 0x00, 0xC0, 0x00 }, raster);
    }

    [Fact]
    public void WrapForPrinter_InitializesFeedsAndCuts()
    {
        var payload = EscPosRasterEncoder.WrapForPrinter(new byte[] { 0x1D, 0x76, 0x30, 0x00 }, feedLines: 4);

        Assert.Equal(new byte[] { 0x1B, 0x40 }, payload[..2]);
        Assert.Equal(new byte[] { 0x1B, 0x64, 0x04 }, payload[^7..^4]);
        Assert.Equal(new byte[] { 0x1D, 0x56, 0x42, 0x00 }, payload[^4..]);
    }

    [Fact]
    public void EncodeRaster_BlankImageUsesWholeHeight()
    {
        var image = Image(
            8,
            2,
            new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 },
            new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 });

        var raster = EscPosRasterEncoder.EncodeRaster(image);

        Assert.Equal(new byte[] { 0x1D, 0x76, 0x30, 0x00, 0x01, 0x00, 0x02, 0x00, 0x00, 0x00 }, raster);
    }
}
