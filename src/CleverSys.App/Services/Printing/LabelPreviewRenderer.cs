using System.Runtime.Versioning;
using CleverSys.Application.Features.Printing.Dtos;
// MAUI بيضيف Microsoft.Maui.Graphics تلقائيًا، فـ Color وImageFormat بيبقوا غامضين
// لو استخدمنا using System.Drawing — بنستوردهم بأسماء مختصرة صريحة.
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingColor = System.Drawing.Color;
using DrawingImageFormat = System.Drawing.Imaging.ImageFormat;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// معاينة الملصق: بتستخدم نفس مكوّنات الطباعة — النص من LabelImageRenderer والباركود
/// من LabelBarcodeComposer — بنفس دقة الطابعة، فالصورة اللي بتعرض هي نفس التخطيط
/// اللي بيتبعت للطابعة. (أعمدة الباركود في الطباعة بيرسمها فيرموير الطابعة نفسه.)
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class LabelPreviewRenderer(ILabelImageRenderer imageRenderer)
{
    public byte[] BuildPng(
        LabelContent content,
        LabelTemplateDto template,
        PrinterConfigurationDto printer,
        LabelDisplayOptions display)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);

        var textBitmap = imageRenderer.Render(content, template, printer, display);
        var composed = LabelBarcodeComposer.Compose(content, template, printer, textBitmap);
        return ToPng(composed);
    }

    /// <summary>LabelBitmap (1 = أسود) → PNG أبيض/أسود بنفس أبعاد الملصق بالنقاط.</summary>
    private static byte[] ToPng(LabelBitmap bitmap)
    {
        using var image = new DrawingBitmap(bitmap.WidthDots, bitmap.HeightDots, DrawingPixelFormat.Format24bppRgb);

        for (var y = 0; y < bitmap.HeightDots; y++)
        {
            var rowStart = y * bitmap.BytesPerRow;
            for (var x = 0; x < bitmap.WidthDots; x++)
            {
                var isBlack = ((bitmap.Bits[rowStart + (x / 8)] >> (7 - (x % 8))) & 1) == 1;
                image.SetPixel(x, y, isBlack ? DrawingColor.Black : DrawingColor.White);
            }
        }

        using var stream = new MemoryStream();
        image.Save(stream, DrawingImageFormat.Png);
        return stream.ToArray();
    }
}
