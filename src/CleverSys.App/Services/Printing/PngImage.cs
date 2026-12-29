using System.IO.Compression;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// قارئ PNG بسيط (8 بت لكل قناة، بدون تداخل) بيرجّع سطوع كل بكسل.
/// محتاجينه عشان نحوّل صورة الريسيت اللي QuestPDF بيطلعها لصورة أبيض/أسود
/// من غير أي مكتبة رسم إضافية.
/// </summary>
public sealed class PngImage
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private PngImage(int width, int height, byte[] luminance)
    {
        Width = width;
        Height = height;
        Luminance = luminance;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>سطوع البكسل صف ورا صف: 0 أسود، 255 أبيض.</summary>
    public byte[] Luminance { get; }

    /// <summary>بناء صورة من سطوع جاهز — بيستخدم في الاختبارات وفي التحويل المباشر.</summary>
    public static PngImage FromLuminance(int width, int height, byte[] luminance)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(luminance);

        if (luminance.Length != width * height)
        {
            throw new ArgumentException("عدد قيم السطوع لا يطابق أبعاد الصورة.", nameof(luminance));
        }

        return new PngImage(width, height, luminance);
    }

    public static PngImage Decode(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);

        if (png.Length < Signature.Length || !png.AsSpan(0, Signature.Length).SequenceEqual(Signature))
        {
            throw new InvalidDataException("الملف ليس صورة PNG صالحة.");
        }

        var width = 0;
        var height = 0;
        var bitDepth = 0;
        var colorType = 0;
        var interlace = 0;
        using var idat = new MemoryStream();

        var offset = Signature.Length;
        while (offset + 8 <= png.Length)
        {
            var length = ReadInt32BigEndian(png, offset);
            var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
            var dataStart = offset + 8;
            if (length < 0 || dataStart + length + 4 > png.Length)
            {
                throw new InvalidDataException("ملف PNG مقطوع أو تالف.");
            }

            switch (type)
            {
                case "IHDR":
                    width = ReadInt32BigEndian(png, dataStart);
                    height = ReadInt32BigEndian(png, dataStart + 4);
                    bitDepth = png[dataStart + 8];
                    colorType = png[dataStart + 9];
                    interlace = png[dataStart + 12];
                    break;
                case "IDAT":
                    idat.Write(png, dataStart, length);
                    break;
            }

            if (type == "IEND")
            {
                break;
            }

            offset = dataStart + length + 4;
        }

        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("ملف PNG بدون أبعاد صالحة.");
        }

        if (bitDepth != 8 || interlace != 0)
        {
            throw new NotSupportedException($"صيغة PNG غير مدعومة (عمق {bitDepth}، تداخل {interlace}).");
        }

        var channels = colorType switch
        {
            0 => 1, // رمادي
            2 => 3, // RGB
            4 => 2, // رمادي + شفافية
            6 => 4, // RGBA
            _ => throw new NotSupportedException($"نوع ألوان PNG غير مدعوم ({colorType})."),
        };

        idat.Position = 0;
        var stride = width * channels;
        var raw = new byte[(stride + 1) * height];
        using (var zlib = new ZLibStream(idat, CompressionMode.Decompress))
        {
            var read = 0;
            while (read < raw.Length)
            {
                var chunk = zlib.Read(raw, read, raw.Length - read);
                if (chunk == 0)
                {
                    throw new InvalidDataException("بيانات صورة PNG غير مكتملة.");
                }

                read += chunk;
            }
        }

        var pixels = Unfilter(raw, width, height, channels);
        var luminance = new byte[width * height];
        for (var i = 0; i < luminance.Length; i++)
        {
            var index = i * channels;
            byte r, g, b, a = 255;
            switch (channels)
            {
                case 1:
                    r = g = b = pixels[index];
                    break;
                case 2:
                    r = g = b = pixels[index];
                    a = pixels[index + 1];
                    break;
                case 3:
                    r = pixels[index];
                    g = pixels[index + 1];
                    b = pixels[index + 2];
                    break;
                default:
                    r = pixels[index];
                    g = pixels[index + 1];
                    b = pixels[index + 2];
                    a = pixels[index + 3];
                    break;
            }

            // الشفافية بتتحسب على خلفية بيضاء — الورق الحراري أبيض.
            var gray = (byte)((r * 299 + g * 587 + b * 114) / 1000);
            luminance[i] = a == 255 ? gray : (byte)((gray * a + 255 * (255 - a)) / 255);
        }

        return new PngImage(width, height, luminance);
    }

    private static byte[] Unfilter(byte[] raw, int width, int height, int channels)
    {
        var stride = width * channels;
        var pixels = new byte[stride * height];
        var prior = new byte[stride];

        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var source = y * (stride + 1) + 1;
            var target = y * stride;

            for (var x = 0; x < stride; x++)
            {
                int value = raw[source + x];
                int left = x >= channels ? pixels[target + x - channels] : 0;
                int up = prior[x];
                int upLeft = x >= channels ? prior[x - channels] : 0;

                pixels[target + x] = filter switch
                {
                    0 => (byte)value,
                    1 => (byte)(value + left),
                    2 => (byte)(value + up),
                    3 => (byte)(value + (left + up) / 2),
                    4 => (byte)(value + Paeth(left, up, upLeft)),
                    _ => throw new InvalidDataException($"فلتر PNG غير معروف ({filter})."),
                };
            }

            Array.Copy(pixels, target, prior, 0, stride);
        }

        return pixels;
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        var toLeft = Math.Abs(estimate - left);
        var toUp = Math.Abs(estimate - up);
        var toUpLeft = Math.Abs(estimate - upLeft);

        if (toLeft <= toUp && toLeft <= toUpLeft)
        {
            return left;
        }

        return toUp <= toUpLeft ? up : upLeft;
    }

    private static int ReadInt32BigEndian(byte[] buffer, int offset) =>
        (buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];
}
