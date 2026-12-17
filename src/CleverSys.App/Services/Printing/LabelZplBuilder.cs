using System.Globalization;
using System.Text;
using CleverSys.Domain.Entities;
using CleverSys.Application.Features.Printing.Dtos;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يبني أوامر ZPL لمستند ملصق باركود انطلاقاً من قالب الملصق وإعدادات الطابعة وقيمة الباركود.
/// يركّب أبعاد الملصق بإحداثيات النقاط (dots) حسب دقة الطابعة ثم يضيف الباركود وحقول النص المختارة.
/// </summary>
public interface ILabelZplBuilder
{
    byte[] BuildZpl(
        LabelTemplateDto template,
        PrinterConfigurationDto printer,
        string barcodeValue,
        int copies = 1,
        LabelContent? content = null);
}

public sealed class LabelZplBuilder : ILabelZplBuilder
{
    private const double MmPerInch = 25.4;

    public byte[] BuildZpl(
        LabelTemplateDto template,
        PrinterConfigurationDto printer,
        string barcodeValue,
        int copies = 1,
        LabelContent? content = null)
    {
        var nameText = content?.Name ?? string.Empty;
        var priceText = content?.Price is { } price
            ? price.ToString("0.00", CultureInfo.InvariantCulture)
            : string.Empty;
        var expiryText = content?.ExpiryDate is { } expiry
            ? expiry.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : string.Empty;
        var lotText = content?.LotNumber ?? string.Empty;
        var sb = new StringBuilder();
        sb.Append("^XA");

        var widthDots = MmToDots(printer.LabelWidth, printer.Dpi);
        var heightDots = MmToDots(printer.LabelHeight, printer.Dpi);
        var left = MmToDots(printer.LeftMargin, printer.Dpi);
        var top = MmToDots(printer.TopMargin, printer.Dpi);

        sb.Append($"^PW{widthDots}^LL{heightDots}^LS{left}^LT{top}");

        var y = 0;
        foreach (var field in ParseFieldOrder(template.FieldOrder))
        {
            switch (field)
            {
                case "barcode":
                    y += WriteBarcode(sb, printer, template, barcodeValue, left, y);
                    break;
                case "name":
                    y += WriteTextLine(sb, printer, template, nameText, left, y, 24);
                    break;
                case "price":
                    y += WriteTextLine(sb, printer, template, priceText, left, y, 24);
                    break;
                case "expiry":
                    y += WriteTextLine(sb, printer, template, expiryText, left, y, 24);
                    break;
                case "warehouse":
                    y += WriteTextLine(sb, printer, template, lotText, left, y, 24);
                    break;
                case "location":
                    y += WriteTextLine(sb, printer, template, lotText, left, y, 24);
                    break;
            }
        }

        sb.Append($"^PQ{Math.Clamp(copies, 1, 999)}^XZ");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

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

    private static int WriteBarcode(StringBuilder sb, PrinterConfigurationDto printer, LabelTemplateDto template, string barcodeValue, int left, int y)
    {
        var height = Math.Max(10, template.BarcodeHeight);
        sb.Append($"^FO{left},{y}");
        sb.Append(template.BarcodeType switch
        {
            BarcodeSymbology.Code128 => $"^BCN,{height},Y,N{Field(barcodeValue)}^FS",
            BarcodeSymbology.EAN13 => $"^BEN,{height},Y,N{Field(barcodeValue)}^FS",
            BarcodeSymbology.QRCode => $"^BQN,2,{Math.Clamp(template.BarcodeWidth, 2, 10)}{Field(barcodeValue)}^FS",
            BarcodeSymbology.DataMatrix => $"^BXN,{Math.Clamp(height / 10, 2, 144)},{Math.Clamp(height / 10, 2, 144)}{Field(barcodeValue)}^FS",
            _ => $"^BCN,{height},Y,N{Field(barcodeValue)}^FS",
        });
        return height;
    }

    private static int WriteTextLine(StringBuilder sb, PrinterConfigurationDto printer, LabelTemplateDto template, string label, int left, int y, int lineHeight)
    {
        var fontSize = Math.Max(15, template.TextFontSize * printer.Dpi / 72);
        var style = template.TextBold ? "B" : "N";
        sb.Append($"^FO{left},{y}^A0N,{fontSize},{Math.Max(15, fontSize / 2)}^{style}{Field(label)}^FS");
        return lineHeight;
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
