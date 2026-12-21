
namespace CleverSys.App.Services.Printing;

/// <summary>
/// يحوّل صورة الريسيت (سطوع) لصورة نقطية أحادية اللون بصيغة ESC/POS (GS v 0)
/// وبيلفّها مع أوامر التهيئة والتغذية والقطع.
/// الأبيض = بت 0، الأسود = بت 1، وأول بكسل في الصف هو البت الأعلى في أول بايت.
/// </summary>
public static class EscPosRasterEncoder
{
    /// <summary>عرض الورق المطبوع في طابعة 80 مم عند 203 نقطة/بوصة.</summary>
    public const int DefaultMaxWidthDots = 576;

    private static readonly byte[] InitializeCommand = { 0x1B, 0x40 };
    private static readonly byte[] CutCommand = { 0x1D, 0x56, 0x42, 0x00 };

    /// <summary>يبني أمر GS v 0 لصورة أبيض/أسود مقصوصة من أعلى ومن أسفل.</summary>
    public static byte[] EncodeRaster(PngImage image, byte threshold = 128, int maxWidthDots = DefaultMaxWidthDots)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWidthDots);

        var width = Math.Min(image.Width, maxWidthDots);
        var (top, bottom) = FindContentRows(image, threshold);
        var height = bottom - top + 1;

        var bytesPerRow = (width + 7) / 8;
        var data = new byte[bytesPerRow * height];

        for (var y = 0; y < height; y++)
        {
            var sourceRow = (top + y) * image.Width;
            var targetRow = y * bytesPerRow;
            for (var x = 0; x < width; x++)
            {
                if (image.Luminance[sourceRow + x] >= threshold)
                {
                    continue;
                }

                data[targetRow + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }

        var header = new byte[]
        {
            0x1D, 0x76, 0x30, 0x00,
            (byte)(bytesPerRow & 0xFF), (byte)((bytesPerRow >> 8) & 0xFF),
            (byte)(height & 0xFF), (byte)((height >> 8) & 0xFF),
        };

        var result = new byte[header.Length + data.Length];
        header.CopyTo(result, 0);
        data.CopyTo(result, header.Length);
        return result;
    }

    /// <summary>يغلّف الصورة بأوامر الطابعة: تهيئة، الصورة، تغذية، ثم قطع.</summary>
    public static byte[] WrapForPrinter(byte[] rasterBlock, int feedLines = 4)
    {
        ArgumentNullException.ThrowIfNull(rasterBlock);
        ArgumentOutOfRangeException.ThrowIfNegative(feedLines);

        var feed = new byte[] { 0x1B, 0x64, (byte)Math.Clamp(feedLines, 0, 255) };
        var result = new byte[InitializeCommand.Length + rasterBlock.Length + feed.Length + CutCommand.Length];

        var offset = 0;
        InitializeCommand.CopyTo(result, offset);
        offset += InitializeCommand.Length;
        rasterBlock.CopyTo(result, offset);
        offset += rasterBlock.Length;
        feed.CopyTo(result, offset);
        offset += feed.Length;
        CutCommand.CopyTo(result, offset);

        return result;
    }

    /// <summary>أول وآخر صف فيه بكسل أسود — عشان ما نطبعش هوامش بيضاء طويلة.</summary>
    private static (int Top, int Bottom) FindContentRows(PngImage image, byte threshold)
    {
        var top = -1;
        var bottom = -1;

        for (var y = 0; y < image.Height; y++)
        {
            var rowStart = y * image.Width;
            var hasContent = false;
            for (var x = 0; x < image.Width; x++)
            {
                if (image.Luminance[rowStart + x] < threshold)
                {
                    hasContent = true;
                    break;
                }
            }

            if (!hasContent)
            {
                continue;
            }

            if (top < 0)
            {
                top = y;
            }

            bottom = y;
        }

        return top < 0 ? (0, image.Height - 1) : (top, bottom);
    }
}
