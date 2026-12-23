using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Entities;
using ZXing;
using ZXing.Common;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يرسم الباركود بنفسه جوه صورة الملصق، بدل ما يسلّم الرسم للطابعة.
///
/// السبب: أمر BARCODE في طابعة الملصقات بيعتمد على فيرموير الطابعة في عرض الوحدة،
/// ولو الطابعة في وضع الإيصالات (ESC/POS) الأمر بيتطبع كنص. الرسم هنا بمكتبة ZXing
/// (نفس اللي بترسم المعاينة) بيدّي أعمدة بعرض وحدة ثابت ومعروف، وصورة واحدة بتتبعت
/// للطابعة زي ما هي بدون أي تكبير بعد الرسم.
///
/// نوع الترميز: EAN13 لما القيمة 13 رقم وكود التحقق سليم (أمر EAN13 في TSPL بياخد 12 رقم
/// والطابعة بتحسب الـ13)، وCode128 لأي حاجة تانية. لو القالب فيه ترميز متحدد صراحةً
/// (QR أو DataMatrix أو EAN13) بنحترمه.
/// </summary>
public static class LabelBarcodeComposer
{
    private const double MmPerInch = 25.4;

    /// <summary>أقل عرض مقبول للوحدة الواحدة بالنقاط — أقل من كده الأعمدة بتلتحم ومش بتتمسح.</summary>
    public const int MinModuleDots = 2;

    /// <summary>المسافة بين آخر الباركود وأول سطر نص، بالنقاط.</summary>
    public const int BarcodeTextGapDots = 6;

    /// <summary>يختار نوع الترميز والقيمة اللي هتتبعت للمكتبة.</summary>
    public static (BarcodeSymbology Symbology, string Value) Choose(LabelTemplateDto template, string? value)
    {
        ArgumentNullException.ThrowIfNull(template);

        var raw = (value ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return (BarcodeSymbology.Code128, raw);
        }

        if (template.BarcodeType is BarcodeSymbology.QRCode or BarcodeSymbology.DataMatrix)
        {
            return (template.BarcodeType, raw);
        }

        if (template.BarcodeType == BarcodeSymbology.EAN13)
        {
            // القالب متحدد EAN13، بس الترميز ده بياخد 12 أو 13 رقم بصيغة صحيحة بس.
            // أي قيمة تانية (أكواد أصناف قصيرة زي «42») بترمّز Code128 عشان الملصق
            // ما يفشلش في الطباعة بعد ما المعاينة عدّت.
            return BarcodeValuePolicy.IsEan13(raw)
                ? (BarcodeSymbology.EAN13, ToEan13Payload(raw))
                : (BarcodeSymbology.Code128, raw);
        }

        // القالب على الافتراضي (Code128): لو القيمة 13 رقم بكود تحقق سليم فهي باركود مصنّع EAN13.
        if (IsEan13(raw))
        {
            return (BarcodeSymbology.EAN13, raw[..12]);
        }

        return (BarcodeSymbology.Code128, raw);
    }

    /// <summary>أمر EAN13 بياخد 12 رقم؛ لو القيمة 13 رقم بنشيل رقم التحقق ونسيبه للطابعة/المكتبة.</summary>
    public static string ToEan13Payload(string value)
    {
        var raw = (value ?? string.Empty).Trim();
        return raw.Length == 13 && raw.All(char.IsAsciiDigit) ? raw[..12] : raw;
    }

    public static bool IsEan13(string value) =>
        value.Length == 13
        && value.All(char.IsAsciiDigit)
        && Ean13CheckDigit(value[..12]) == value[12] - '0';

    /// <summary>رقم التحقق القياسي لباركود EAN13 من أول 12 رقم.</summary>
    public static int Ean13CheckDigit(string twelveDigits)
    {
        ArgumentNullException.ThrowIfNull(twelveDigits);
        if (twelveDigits.Length < 12)
        {
            return -1;
        }

        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var digit = twelveDigits[i] - '0';
            if (digit is < 0 or > 9)
            {
                return -1;
            }

            sum += i % 2 == 0 ? digit : digit * 3;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>يحوّل القيمة لنقاط الباركود (وحدة واحدة = بكسل واحد).</summary>
    public static BitMatrix Encode(BarcodeSymbology symbology, string value)
    {
        var format = symbology switch
        {
            BarcodeSymbology.EAN13 => BarcodeFormat.EAN_13,
            BarcodeSymbology.QRCode => BarcodeFormat.QR_CODE,
            BarcodeSymbology.DataMatrix => BarcodeFormat.DATA_MATRIX,
            _ => BarcodeFormat.CODE_128,
        };

        var hints = new Dictionary<EncodeHintType, object>
        {
            [EncodeHintType.MARGIN] = 4,
        };

        try
        {
            return new MultiFormatWriter().encode(value, format, 0, 0, hints);
        }
        catch (WriterException) when (format != BarcodeFormat.CODE_128)
        {
            // قيمة مش مناسبة لـEAN13 (مثلاً 12 رقم بكود تحقق مش مطابق) — نرجع Code128 بدل ما نفشل المهمة.
            return new MultiFormatWriter().encode(value, BarcodeFormat.CODE_128, 0, 0, hints);
        }
    }

    /// <summary>يرسم الباركود + صورة النص في صورة ملصق واحدة بمقاس الطابعة بالنقاط.</summary>
    public static LabelBitmap Compose(
        LabelContent content,
        LabelTemplateDto template,
        PrinterConfigurationDto printer,
        LabelBitmap? textBitmap)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);

        var widthDots = Math.Max(8, MmToDots(printer.LabelWidth, printer.Dpi));
        var heightDots = Math.Max(8, MmToDots(printer.LabelHeight, printer.Dpi));
        var bytesPerRow = (widthDots + 7) / 8;
        var bits = new byte[bytesPerRow * heightDots];

        var left = Math.Max(0, MmToDots(printer.LeftMargin, printer.Dpi));
        var top = Math.Max(0, MmToDots(printer.TopMargin, printer.Dpi));
        var right = Math.Max(0, MmToDots(printer.RightMargin, printer.Dpi));
        var availableWidth = Math.Max(8, widthDots - left - right);

        var (symbology, value) = Choose(template, content.BarcodeValue);
        var is2D = symbology is BarcodeSymbology.QRCode or BarcodeSymbology.DataMatrix;

        var barcodeHeight = 0;
        if (value.Length > 0)
        {
            var matrix = Encode(symbology, value);
            var moduleDots = Math.Max(MinModuleDots, template.BarcodeWidth);
            if (matrix.Width * moduleDots > availableWidth)
            {
                // ما نكبّرش ولا نصغّر بعد الرسم — بنقلّل عرض الوحدة لعدد صحيح يناسب الملصق.
                moduleDots = Math.Max(1, availableWidth / Math.Max(1, matrix.Width));
            }

            barcodeHeight = is2D ? matrix.Height * moduleDots : Math.Max(10, template.BarcodeHeight);

            for (var mx = 0; mx < matrix.Width; mx++)
            {
                var columnStart = left + (mx * moduleDots);
                var rows = is2D ? matrix.Height : 1;
                for (var my = 0; my < rows; my++)
                {
                    if (!matrix[mx, my])
                    {
                        continue;
                    }

                    var blockTop = top + (my * moduleDots);
                    var blockHeight = is2D ? moduleDots : barcodeHeight;
                    Fill(bits, bytesPerRow, widthDots, heightDots, columnStart, blockTop, moduleDots, blockHeight);
                }
            }
        }

        if (textBitmap is not null)
        {
            var textTop = top + (barcodeHeight > 0 ? barcodeHeight + BarcodeTextGapDots : 0);
            Blit(bits, bytesPerRow, widthDots, heightDots, textBitmap, left, textTop);
        }

        return new LabelBitmap(widthDots, heightDots, bits);
    }

    private static void Fill(byte[] bits, int bytesPerRow, int width, int height, int x, int y, int w, int h)
    {
        for (var dy = 0; dy < h; dy++)
        {
            var row = y + dy;
            if (row < 0 || row >= height)
            {
                continue;
            }

            for (var dx = 0; dx < w; dx++)
            {
                var column = x + dx;
                if (column < 0 || column >= width)
                {
                    continue;
                }

                bits[(row * bytesPerRow) + (column >> 3)] |= (byte)(0x80 >> (column & 7));
            }
        }
    }

    private static void Blit(byte[] bits, int bytesPerRow, int width, int height, LabelBitmap source, int x, int y)
    {
        for (var sy = 0; sy < source.HeightDots; sy++)
        {
            var row = y + sy;
            if (row < 0 || row >= height)
            {
                continue;
            }

            for (var sx = 0; sx < source.WidthDots; sx++)
            {
                var column = x + sx;
                if (column < 0 || column >= width)
                {
                    continue;
                }

                var sourceByte = source.Bits[(sy * source.BytesPerRow) + (sx >> 3)];
                if ((sourceByte & (0x80 >> (sx & 7))) == 0)
                {
                    continue;
                }

                bits[(row * bytesPerRow) + (column >> 3)] |= (byte)(0x80 >> (column & 7));
            }
        }
    }

    private static int MmToDots(int millimeters, int dpi) =>
        (int)Math.Round(millimeters / MmPerInch * dpi, MidpointRounding.AwayFromZero);
}

