using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using CleverSys.Application.Features.Printing.Dtos;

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
        using var image = new Bitmap(bitmap.WidthDots, bitmap.HeightDots, PixelFormat.Format24bppRgb);

        for (var y = 0; y < bitmap.HeightDots; y++)
        {
            var rowStart = y * bitmap.BytesPerRow;
            for (var x = 0; x < bitmap.WidthDots; x++)
            {
                var isBlack = ((bitmap.Bits[rowStart + (x / 8)] >> (7 - (x % 8))) & 1) == 1;
                image.SetPixel(x, y, isBlack ? Color.Black : Color.White);
            }
        }

        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}
