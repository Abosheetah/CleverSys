using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using PdfColors = QuestPDF.Helpers.Colors;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يرسم الحقول النصية لملصق الباركود كصورة عند دقة الطابعة.
///
/// نفس سبب صورة الريسيت: طابعة ZPL الخام بتطبع العربي مقطّع ومقلوب لأنها مش بتشكّل الحروف.
/// QuestPDF بيشكّل العربي ويرتّب الاتجاه، وبعدها الصورة بتتحوّل أبيض/أسود وتتبعت في ^GFA.
/// الباركود نفسه مش هنا — بيتطبع بأمر ZPL الأصلي في <see cref="LabelZplBuilder"/>.
/// </summary>
public sealed class LabelImageRenderer : ILabelImageRenderer
{
    /// <summary>Tahoma موجود على كل نسخ ويندوز وبيرسم العربي صح.</summary>
    public const string DefaultFontFamily = "Tahoma";

    private readonly string _fontFamily;

    public LabelImageRenderer(string fontFamily = DefaultFontFamily)
    {
        _fontFamily = string.IsNullOrWhiteSpace(fontFamily) ? DefaultFontFamily : fontFamily;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public LabelBitmap? Render(LabelContent content, LabelTemplateDto template, PrinterConfigurationDto printer, LabelDisplayOptions? display = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);

        var lines = new List<string>();
        foreach (var field in LabelLayoutPolicy.VisibleFields(
                     template.FieldOrder,
                     template.IncludePrice,
                     template.IncludeExpiryDate,
                     template.IncludeWarehouse,
                     template.IncludeLocation))
        {
            if (field == "barcode")
            {
                continue;
            }

            var value = content.ValueFor(field);
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            lines.Add($"{LabelFor(field)}: {value.Trim()}");
        }

        if (lines.Count == 0)
        {
            return null;
        }

        var options = display ?? LabelDisplayOptions.Default;
        var pageColor = options.Background == LabelColor.Black ? PdfColors.Black : PdfColors.White;
        var textColor = options.Foreground == LabelColor.Black ? PdfColors.Black : PdfColors.White;

        var fontSize = Math.Clamp(template.TextFontSize, 6, 72);
        var widthMm = Math.Max(10f, printer.LabelWidth - printer.LeftMargin - printer.RightMargin);
        var heightMm = EstimateHeightMm(lines.Count, fontSize);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(widthMm, heightMm, Unit.Millimetre));
                page.Margin(0.4f, Unit.Millimetre);
                page.PageColor(pageColor);
                page.DefaultTextStyle(style => style
                    .FontFamily(_fontFamily, "Segoe UI", "Arial")
                    .FontSize(fontSize)
                    .FontColor(textColor));
                page.ContentFromRightToLeft();

                // هامش صغير من اليمين (4 نقط ≈ 1.4 مم) عشان النص ما يلزقش في حرف الاستيكر.
                page.Content().PaddingRight(4).Column(col =>
                {
                    col.Spacing(0.4f);
                    foreach (var line in lines)
                    {
                        // ContentFromRightToLeft بيضبط اتجاه النص بس مش المحاذاة — من غير محاذاة صريحة
                        // السطور بتترص على الشمال والملصق بيطلع فاضي من اليمين.
                        var aligned = options.Alignment switch
                        {
                            LabelTextAlignment.Left => col.Item().AlignLeft(),
                            LabelTextAlignment.Center => col.Item().AlignCenter(),
                            _ => col.Item().AlignRight(),
                        };
                        var text = aligned.Text(line).FontSize(fontSize);
                        if (template.TextBold)
                        {
                            text.Bold();
                        }
                    }
                });
            });
        });

        var png = document.GenerateImages(new ImageGenerationSettings { RasterDpi = Math.Clamp(printer.Dpi, 152, 1200) }).First();
        return LabelBitmap.FromLuminance(PngImage.Decode(png));
    }

    /// <summary>ارتفاع مبدئي على قد عدد السطور — الصفوف البيضاء الزيادة بتتقص بعد الرسم.</summary>
    private static float EstimateHeightMm(int lineCount, int fontSize)
    {
        var lineHeightMm = fontSize * 0.3528f * 1.6f;
        return Math.Clamp(lineCount * lineHeightMm + 2f, 5f, 400f);
    }

    private static IEnumerable<string> FieldOrder(string fieldOrder)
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

    private static string LabelFor(string field) => field switch
    {
        "name" => "الصنف",
        "price" => "السعر",
        "expiry" => "ينتهي",
        "warehouse" => "المخزن",
        "location" => "الموقع",
        "lot" => "الدفعة",
        _ => field,
    };
}

