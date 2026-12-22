using System.Text;
using CleverSys.Domain.Entities;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يبني أوامر TSPL (لغة TSC — وهي اللغة الافتراضية في طابعات Xprinter الملصقات) لمستند ملصق باركود.
///
/// نفس تقسيم ZPL: الباركود بأمر الطابعة الأصلي (حاد وقابل للمسح)، والنص العربي بيترسم صورة
/// وتتبعت كـ <c>BITMAP</c> لأن TSPL مفيها تشكيل عربي ولا ترميز عربي في خطوطها المدمجة.
/// أبعاد الملصق من إعدادات الطابعة (عرض/ارتفاع الملصق بالمليمتر × الدقة)، وعرض الصورة بيتظبط
/// على عرض الملصق المعلن في <c>SIZE</c> عشان الملصق ما يطلعش مزحوط أو مقطوع.
/// </summary>
public interface ILabelTsplBuilder
{
    byte[] BuildTspl(LabelTemplateDto template, PrinterConfigurationDto printer, string barcodeValue, int copies = 1);

    byte[] BuildTspl(LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1);

    /// <summary>يبني مستند الملصق كأمر TSPL + صورة نقطية للحقول النصية.</summary>
    byte[] BuildGraphicTspl(LabelBitmap bitmap, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1);
}

public sealed class LabelTsplBuilder : ILabelTsplBuilder
{
    private const double MmPerInch = 25.4;

    /// <summary>المسافة بين آخر الباركود وأول صورة نص، بالنقاط.</summary>
    private const int BarcodeTextGapDots = 6;


    /// <summary>خط TSPL المدمج اللي بيطبع الحروف اللاتينية (24×24 نقطة).</summary>
    public const string DefaultFont = "TSS24.BF2";

    public byte[] BuildTspl(LabelTemplateDto template, PrinterConfigurationDto printer, string barcodeValue, int copies = 1) =>
        BuildTspl(template, printer, new LabelContent(barcodeValue ?? string.Empty), copies);

    public byte[] BuildTspl(LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(content);

        var sb = new StringBuilder();
        var left = MmToDots(printer.LeftMargin, printer.Dpi);

        BeginLabel(sb, printer);

        var y = MmToDots(printer.TopMargin, printer.Dpi);
        foreach (var field in ParseFieldOrder(template))
        {
            if (field == "barcode")
            {
                y += WriteBarcode(sb, template, content.BarcodeValue, left, y, printer);
                continue;
            }

            var value = content.ValueFor(field);
            if (string.IsNullOrWhiteSpace(value))
            {
                // حقل مفعّل في الترتيب بس مفيش له بيانات — ما نطبعش سطر فاضي.
                continue;
            }

            y += WriteTextLine(sb, printer, template, value, left, y);
        }

        EndLabel(sb, copies);
        return Encoding.ASCII.GetBytes(sb.ToString());
    }

    /// <summary>الباركود بأمر TSPL أصلي (حاد وقابل للمسح)، والنص كصورة نقطية تحته.</summary>
    public byte[] BuildGraphicTspl(LabelBitmap bitmap, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(content);

        var sb = new StringBuilder();
        var left = MmToDots(printer.LeftMargin, printer.Dpi);

        BeginLabel(sb, printer);

        var y = MmToDots(printer.TopMargin, printer.Dpi);
        if (ContainsField(template, "barcode"))
        {
            // في الملصق اللي فيه صورة نص: الباركود ياخد ~60% من المساحة والباقي للنص.
            var usable = MmToDots(printer.LabelHeight, printer.Dpi) - y;
            var barcodeHeight = LabelLayoutPolicy.PlanGraphicBarcodeHeight(
                usable, bitmap.HeightDots, BarcodeTextGapDots, template.BarcodeHeight);
            y += WriteBarcode(sb, template, content.BarcodeValue, left, y, printer, barcodeHeight);
        }

        // TSPL بياخد بيانات الصورة بايتات خام (raw bytes) مش نص سداسي. إرسالها hex كان بيطبع
        // كل حرف كتمانية نقط (0x30 = أعمدة منتظمة) — اللي بيبان «باركود صغير» مكان النص.
        using var stream = new MemoryStream();
        var head = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(head, 0, head.Length);
        WriteBitmap(stream, bitmap, printer, 0, y + BarcodeTextGapDots);
        var tail = Encoding.ASCII.GetBytes(EndLabelText(copies));
        stream.Write(tail, 0, tail.Length);
        return stream.ToArray();
    }

    /// <summary>بداية المستند: أبعاد الملصق وفجوة المستشعر ومسح الذاكرة.</summary>
    private static void BeginLabel(StringBuilder sb, PrinterConfigurationDto printer)
    {
        sb.Append("SIZE ").Append(Mm(printer.LabelWidth)).Append(" mm,").Append(Mm(printer.LabelHeight)).Append(" mm\r\n");
        // فجوة 0 مم = ورق مستمر (نفس معنى ^MNN في مسار ZPL).
        sb.Append("GAP ").Append(Mm(Math.Max(0, printer.GapSensor))).Append(" mm,0 mm\r\n");
        sb.Append("CLS\r\n");
    }

    private static void EndLabel(StringBuilder sb, int copies) => sb.Append(EndLabelText(copies));

    private static string EndLabelText(int copies) =>
        "PRINT 1," + Math.Clamp(copies, 1, 999) + "\r\n";

    /// <summary>
    /// ارتفاع الباركود لازم يسيب مكان للنص جوه الملصق. القالب ممكن يطلب ارتفاع أكبر من الملصق نفسه
    /// (300 نقطة على ملصق 40 مم)، وكان الباركود بياخد الملصق كله والنص بيتحسب بره الحدود —
    /// يعني ملصق بباركود كبير من غير اسم ولا سعر، واللي تحته من الاستيكر اللي بعده.
    /// </summary>
    private static int FitBarcodeHeight(LabelTemplateDto template, PrinterConfigurationDto printer, int y) =>
        LabelLayoutPolicy.FitBarcodeHeight(
            MmToDots(printer.LabelHeight, printer.Dpi),
            y,
            template.BarcodeHeight);

    private static int WriteBarcode(StringBuilder sb, LabelTemplateDto template, string barcodeValue, int left, int y, PrinterConfigurationDto printer, int? heightOverride = null)
    {
        var height = heightOverride ?? FitBarcodeHeight(template, printer, y);
        var value = Quote(barcodeValue);

        switch (template.BarcodeType)
        {
            case BarcodeSymbology.QRCode:
                // QR في TSPL أمر مستقل: ECC level, حجم الخلية, وضع الإدخال, الدوران.
                sb.Append("QRCODE ").Append(left).Append(',').Append(y)
                    .Append(",M,").Append(Math.Clamp(template.BarcodeWidth, 1, 10))
                    .Append(",A,0,").Append(value).Append("\r\n");
                break;

            case BarcodeSymbology.DataMatrix:
                sb.Append("BARCODE ").Append(left).Append(',').Append(y)
                    .Append(",\"DATAMATRIX\",").Append(height).Append(",0,0,2,4,")
                    .Append(value).Append("\r\n");
                break;

            case BarcodeSymbology.EAN13:
                sb.Append("BARCODE ").Append(left).Append(',').Append(y)
                    .Append(",\"EAN13\",").Append(height).Append(",1,0,2,4,")
                    .Append(value).Append("\r\n");
                break;

            default:
                sb.Append("BARCODE ").Append(left).Append(',').Append(y)
                    .Append(",\"128\",").Append(height).Append(",1,0,2,4,")
                    .Append(value).Append("\r\n");
                break;
        }

        return height;
    }

    /// <summary>سطر نص بأمر TEXT — للحروف اللاتينية فقط؛ العربي بيتبعت صورة.</summary>
    private static int WriteTextLine(StringBuilder sb, PrinterConfigurationDto printer, LabelTemplateDto template, string value, int left, int y)
    {
        var fontDots = Math.Max(15, template.TextFontSize * printer.Dpi / 72);
        var multiplier = Math.Max(1, (int)Math.Round(fontDots / 24.0, MidpointRounding.AwayFromZero));

        sb.Append("TEXT ").Append(left).Append(',').Append(y)
            .Append(",\"").Append(DefaultFont).Append("\",0,")
            .Append(multiplier).Append(',').Append(multiplier).Append(',')
            .Append(Quote(value)).Append("\r\n");

        return Math.Max(15, (int)Math.Round(fontDots * 1.5));
    }

    /// <summary>
    /// صورة أحادية اللون: <c>BITMAP x,y,عرض بالبايت,ارتفاع بالنقاط,0,بيانات hex</c>.
    /// عرض الصورة بيتمّد لعرض الملصق المعلن في <c>SIZE</c> (بصفوف فاضية) عشان العرضين يتطابقوا،
    /// ولو الصورة أعرض من الملصق بنسيب العرض الحقيقي وما نقصّش بيانات.
    /// </summary>
    /// <summary>
    /// BITMAP x,y,width_bytes,height,mode + بيانات خام (بايت لكل 8 نقط، الأكثر أهمية أولًا).
    /// الأمر نفسه نص، لكن البيانات اللي بعده بايتات مش نص سداسي.
    /// </summary>
    private static void WriteBitmap(Stream stream, LabelBitmap bitmap, PrinterConfigurationDto printer, int x, int y)
    {
        var labelWidthDots = MmToDots(printer.LabelWidth, printer.Dpi);
        var widthDots = Math.Max(labelWidthDots, bitmap.WidthDots);
        var bytesPerRow = (widthDots + 7) / 8;
        var sourceBytesPerRow = bitmap.BytesPerRow;

        var header = Encoding.ASCII.GetBytes(
            $"BITMAP {x},{y},{bytesPerRow},{bitmap.HeightDots},0,");
        stream.Write(header, 0, header.Length);

        var row = new byte[bytesPerRow];
        for (var index = 0; index < bitmap.HeightDots; index++)
        {
            Array.Clear(row, 0, row.Length);
            var sourceRow = index * sourceBytesPerRow;
            for (var column = 0; column < bytesPerRow; column++)
            {
                // طابعات TSPL (زي Xprinter XP-235B) بتعتبر 0 = أسود، عكس ZPL.
                // النقطة السودا في صورة الملصق (1) لازم تتبعت 0 عشان تطلع سودا على الورق.
                row[column] = column < sourceBytesPerRow ? (byte)~bitmap.Bits[sourceRow + column] : (byte)0xFF;
            }

            stream.Write(row, 0, row.Length);
        }

        var ending = Encoding.ASCII.GetBytes("\r\n");
        stream.Write(ending, 0, ending.Length);
    }


    /// <summary>
    /// نص داخل أمر TSPL: بين علامتي تنصيص، والعلامة نفسها والشرطة المائلة العكسية بيتهرّبوا،
    /// وأي سطر جديد بيتحوّل مسافة عشان ما يكسرش الأمر.
    /// </summary>
    private static string Quote(string? value)
    {
        var text = (value ?? string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"");

        return "\"" + text + "\"";
    }

    /// <summary>عرض/ارتفاع بالمليمتر بأرقام إنجليزي وبلا كسور زايدة.</summary>
    private static string Mm(int millimeters) =>
        millimeters.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>ترتيب الحقول بعد ما نشيل اللي المستخدم شال علامته في شاشة القالب.</summary>
    private static IEnumerable<string> ParseFieldOrder(LabelTemplateDto template) =>
        LabelLayoutPolicy.VisibleFields(
            template.FieldOrder,
            template.IncludePrice,
            template.IncludeExpiryDate,
            template.IncludeWarehouse,
            template.IncludeLocation);

    private static bool ContainsField(LabelTemplateDto template, string field) =>
        ParseFieldOrder(template).Contains(field, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> ParseFieldOrder(string fieldOrder)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fieldOrder.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var key = field.ToLowerInvariant();
            if (seen.Add(key))
            {
                yield return key;
            }
        }
    }

    private static bool ContainsField(string fieldOrder, string field) =>
        ParseFieldOrder(fieldOrder).Contains(field, StringComparer.OrdinalIgnoreCase);

    private static int MmToDots(int millimeters, int dpi) =>
        (int)Math.Round(millimeters / MmPerInch * dpi, MidpointRounding.AwayFromZero);
}
