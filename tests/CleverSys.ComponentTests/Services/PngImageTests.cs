using CleverSys.App.Services.Printing;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// اختبارات قارئ PNG — الصور المضمّنة مولّدة بفلاتر مختلفة (0/1/2/3/4)
/// عشان نتأكد إن كل أنواع الفلترة بتتفك صح قبل ما نعتمد عليها في الطباعة.
/// </summary>
public class PngImageTests
{
    /// <summary>4×2 RGBA بدون فلترة: أحمر، أخضر، أزرق، أبيض / أسود، شفاف، رمادي، لون نصف شفاف.</summary>
    private const string RgbaPng = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAACCAYAAAB/qH1jAAAAIElEQVR4nGP4z8DwHwwZ/oMBAwNIAAgaGhr+c4nINQAADM8OMSw7fxcAAAAASUVORK5CYII=";

    /// <summary>5×5 رمادي، كل صف بفلتر مختلف: 0 ثم 1 ثم 2 ثم 3 ثم 4.</summary>
    private const string FilteredGrayPng = "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAFCAAAAACoBHk5AAAAJ0lEQVR4nGNY6ntKQpXRoDspYBnTH+Wd2zKYJYLd5UVZPn76bbQUAKOyC6jduOkRAAAAAElFTkSuQmCC";

    [Fact]
    public void Decode_RgbaImage_ComputesLuminanceAndFlattensTransparency()
    {
        var image = PngImage.Decode(Convert.FromBase64String(RgbaPng));

        Assert.Equal(4, image.Width);
        Assert.Equal(2, image.Height);
        // أحمر 76، أخضر 149، أزرق 29، أبيض 255 / أسود 0، شفاف = أبيض 255، رمادي 128، نصف شفاف 136
        Assert.Equal(new byte[] { 76, 149, 29, 255, 0, 255, 128, 136 }, image.Luminance);
    }

    [Fact]
    public void Decode_AllPngFilters_ReconstructsExactPixels()
    {
        var image = PngImage.Decode(Convert.FromBase64String(FilteredGrayPng));

        Assert.Equal(5, image.Width);
        Assert.Equal(5, image.Height);
        Assert.Equal(
            new byte[]
            {
                165, 77, 202, 24, 37,
                48, 187, 29, 109, 19,
                44, 222, 214, 35, 123,
                46, 217, 30, 63, 114,
                31, 203, 25, 113, 23,
            },
            image.Luminance);
    }

    [Fact]
    public void Decode_RejectsFilesThatAreNotPng()
    {
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(new byte[] { 0x01, 0x02, 0x03 }));
    }

    [Fact]
    public void Decode_RejectsTruncatedPng()
    {
        var bytes = Convert.FromBase64String(RgbaPng);

        Assert.ThrowsAny<Exception>(() => PngImage.Decode(bytes[..20]));
    }
}
