using System.Text;
using CleverSys.Domain.Entities;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يبني أوامر ZPL لمستند ملصق باركود انطلاقاً من قالب الملصق وإعدادات الطابعة وقيمة الباركود.
/// يركّب أبعاد الملصق بإحداثيات النقاط (dots) حسب دقة الطابعة، ويضيف معايرة الوسائط
/// (^MN/^PR/^MD) من إعدادات القالب، ثم الباركود وحقول النص.
/// لما النص فيه عربي، الحقول بتيجي من <see cref="BarcodeLabelPrinter"/> كصورة نقطية (^GFA)
/// والباركود بيفضل أمر ZPL أصلي عشان يفضل حاد وقابل للمسح.
/// </summary>
public interface ILabelZplBuilder
{
    byte[] BuildZpl(LabelTemplateDto template, PrinterConfigurationDto printer, string barcodeValue, int copies = 1);

    byte[] BuildZpl(LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1);

    /// <summary>يبني مستند ملصق الباركود كأمر + صورة نقطية للحقول النصية.</summary>
    byte[] BuildGraphicZpl(LabelBitmap bitmap, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1);
}

public sealed class LabelZplBuilder : ILabelZplBuilder
{
    private const double MmPerInch = 25.4;

    /// <summary>المسافة بين آخر الباركود وأول سطر نص، بالنقاط.</summary>
    private const int BarcodeTextGapDots = 6;


    public byte[] BuildZpl(LabelTemplateDto template, PrinterConfigurationDto printer, string barcodeValue, int copies = 1) =>
        BuildZpl(template, printer, new LabelContent(barcodeValue ?? string.Empty), copies);

    public byte[] BuildZpl(LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(content);

        var sb = new StringBuilder();
        var left = MmToDots(printer.LeftMargin, printer.Dpi);

        BeginLabel(sb, template, printer, copies);

        var y = 0;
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

            y += WriteTextLine(sb, printer, template, value, left, y, LineHeightDots(template, printer));
        }

        sb.Append("^PQ").Append(Math.Clamp(copies, 1, 999)).Append("^XZ");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>الباركود بأمر ZPL أصلي (حاد وقابل للمسح)، والنص كصورة نقطية تحته.</summary>
    public byte[] BuildGraphicZpl(LabelBitmap bitmap, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content, int copies = 1)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(content);

        var sb = new StringBuilder();
        var left = MmToDots(printer.LeftMargin, printer.Dpi);

        BeginLabel(sb, template, printer, copies);

        var y = 0;
        if (ContainsField(template, "barcode"))
        {
            // في الملصق اللي فيه صورة نص: الباركود ياخد ~60% من المساحة والباقي للنص.
            var usable = MmToDots(printer.LabelHeight, printer.Dpi) - y;
            var barcodeHeight = LabelLayoutPolicy.PlanGraphicBarcodeHeight(
                usable, bitmap.HeightDots, BarcodeTextGapDots, template.BarcodeHeight);
            y += WriteBarcode(sb, template, content.BarcodeValue, left, y, printer, barcodeHeight);
        }

        sb.Append($"^FO{left},{y + BarcodeTextGapDots}^GFA,")
            .Append(bitmap.Bits.Length).Append(',')
            .Append(bitmap.Bits.Length).Append(',')
            .Append(bitmap.BytesPerRow).Append(',')
            .Append(ToHex(bitmap.Bits))
            .Append("^FS");

        sb.Append("^PQ").Append(Math.Clamp(copies, 1, 999)).Append("^XZ");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>بداية المستند: أبعاد الملصق + معايرة الوسائط من إعدادات الطابعة.</summary>
    private static void BeginLabel(StringBuilder sb, LabelTemplateDto template, PrinterConfigurationDto printer, int copies)
    {
        var widthDots = MmToDots(printer.LabelWidth, printer.Dpi);
        var heightDots = MmToDots(printer.LabelHeight, printer.Dpi);
        var left = MmToDots(printer.LeftMargin, printer.Dpi);
        var top = MmToDots(printer.TopMargin, printer.Dpi);

        sb.Append("^XA^LH0,0");
        sb.Append($"^PW{widthDots}^LL{heightDots}^LS{left}^LT{top}");
        sb.Append($"^MN{MediaTracking(printer)}");
        sb.Append($"^PR{FeedSpeedInchesPerSecond(printer)}");
        sb.Append($"^MD{MediaDarkness(printer)}");
    }

    /// <summary>
    /// نوع تعقّب الوسائط: فيه فجوة بين الملصقات ⇒ ^MNY (ويب)، وإلا ^MNN (مستمر).
    /// </summary>
    private static string MediaTracking(PrinterConfigurationDto printer) => printer.GapSensor > 0 ? "Y" : "N";

    /// <summary>
    /// سرعة التغذية محفوظة مم/ثانية في الإعدادات، و^PR بياخد بوصة/ثانية (1–14).
    /// </summary>
    private static int FeedSpeedInchesPerSecond(PrinterConfigurationDto printer)
    {
        var inchesPerSecond = (int)Math.Round(printer.FeedSpeed / MmPerInch, MidpointRounding.AwayFromZero);
        return Math.Clamp(inchesPerSecond, 1, 14);
    }

    /// <summary>
    /// حرارة الطباعة محفوظة 0–100، و^MD بياخد -30..30 (0 = حرارة الدرايفر الافتراضية).
    /// </summary>
    private static int MediaDarkness(PrinterConfigurationDto printer)
    {
        var darkness = (int)Math.Round((printer.BurnRate - 50) * 0.6, MidpointRounding.AwayFromZero);
        return Math.Clamp(darkness, -30, 30);
    }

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
        sb.Append($"^FO{left},{y}");
        sb.Append(template.BarcodeType switch
        {
            BarcodeSymbology.Code128 => $"^BCN,{height},Y,N{Field(barcodeValue)}",
            BarcodeSymbology.EAN13 => $"^BEN,{height},Y,N{Field(barcodeValue)}",
            BarcodeSymbology.QRCode => $"^BQN,2,{Math.Clamp(template.BarcodeWidth, 2, 10)}{QrField(barcodeValue)}",
            BarcodeSymbology.DataMatrix => $"^BXN,{Math.Clamp(height / 10, 2, 144)},{Math.Clamp(height / 10, 2, 144)}{Field(barcodeValue)}",
            _ => $"^BCN,{height},Y,N{Field(barcodeValue)}",
        });
        return height;
    }

    private static int LineHeightDots(LabelTemplateDto template, PrinterConfigurationDto printer)
    {
        var fontDots = Math.Max(15, template.TextFontSize * printer.Dpi / 72);
        return (int)Math.Round(fontDots * 1.5);
    }

    private static int WriteTextLine(StringBuilder sb, PrinterConfigurationDto printer, LabelTemplateDto template, string value, int left, int y, int lineHeight)
    {
        var fontSize = Math.Max(15, template.TextFontSize * printer.Dpi / 72);
        var style = template.TextBold ? "B" : "N";
        sb.Append($"^FO{left},{y}^A0N,{fontSize},{Math.Max(15, fontSize / 2)}^{style}{Field(value)}");
        return lineHeight;
    }

    /// <summary>
    /// حقل QR: لازم بادئة وضع الإدخال وتصحيح الأخطاء <c>QA,</c> قبل القيمة،
    /// وإلا الطابعة بتقرأ القيمة كأنها معاملات تحكم وتطلع باركود فاضي/غلط.
    /// </summary>
    private static string QrField(string value) => Field("QA," + (value ?? string.Empty));

    private static string ToHex(byte[] bytes)
    {
        const string digits = "0123456789ABCDEF";
        var chars = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            chars[i * 2] = digits[bytes[i] >> 4];
            chars[i * 2 + 1] = digits[bytes[i] & 0x0F];
        }

        return new string(chars);
    }

    /// <summary>
    /// يبني محتوى الحقل <c>^FD</c>. القيم التي تحوي رموز تحكم ZPL (<c>^</c> و<c>~</c>)
    /// لا تُكتب كما هي لأنها تكسر بناء الأمر، فتُهرَّب عبر <c>^FH\</c> بالترميز الست عشري.
    /// القيم النظيفة تُكتب مباشرةً حتى لا يزداد حجم الاستهلاك على أجهزة قديمة.
    /// </summary>
    private static string Field(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "^FD^FS";
        }

        if (value.IndexOfAny(new[] { '^', '~', '\\' }) < 0)
        {
            return $"^FD{value}^FS";
        }

        var escaped = value
            .Replace("\\", "\\5C")
            .Replace("^", "\\5E")
            .Replace("~", "\\7E");

        return $"^FH\\^FD{escaped}^FS";
    }

    private static int MmToDots(int millimeters, int dpi) =>
        (int)Math.Round(millimeters / MmPerInch * dpi, MidpointRounding.AwayFromZero);
}
