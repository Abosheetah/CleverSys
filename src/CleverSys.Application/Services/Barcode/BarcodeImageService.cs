using System.Globalization;
using System.Text;
using ZXing;
using ZXing.Common;
using CleverSys.Domain.Entities;

namespace CleverSys.Application.Services.Barcode;

/// <summary>
/// ينتج صورة SVG لباركود (Code128/EAN13/QR/DataMatrix) عبر مكتبة ZXing.Net.
/// تُستخدم الصورة في المعاينة داخل العرض، دون أي اعتماد على System.Drawing.
/// </summary>
public interface IBarcodeImageService
{
    /// <summary>يولّد SVG بمعيار (data URI) جاهز للاستخدام في وسم صورة أو خلفية قالب ملصق.</summary>
    string SvgDataUri(string value, BarcodeSymbology symbology, int height, int moduleWidth = 2);
}

public sealed class BarcodeImageService : IBarcodeImageService
{
    public string SvgDataUri(string value, BarcodeSymbology symbology, int height, int moduleWidth = 2)
    {
        var matrix = Encode(value, symbology, height, moduleWidth);
        var svg = BitMatrixToSvg(matrix, height, moduleWidth);
        var encoded = Uri.EscapeDataString(svg);
        return $"data:image/svg+xml;charset=utf-8,{encoded}";
    }

    private static BitMatrix Encode(string value, BarcodeSymbology symbology, int height, int moduleWidth)
    {
        // EAN13 بياخد 12 أو 13 رقم بصيغة صحيحة بس؛ أي قيمة تانية بترمّز Code128
        // بدل ما ZXing يرمي ArgumentException بالإنجليزي وتفشل المعاينة/الطباعة.
        symbology = BarcodeValuePolicy.Resolve(symbology, value);

        var format = symbology switch
        {
            BarcodeSymbology.EAN13 => BarcodeFormat.EAN_13,
            BarcodeSymbology.QRCode => BarcodeFormat.QR_CODE,
            BarcodeSymbology.DataMatrix => BarcodeFormat.DATA_MATRIX,
            _ => BarcodeFormat.CODE_128
        };

        try
        {
            var writer = new MultiFormatWriter();
            if (symbology == BarcodeSymbology.QRCode)
            {
                var qr = writer.encode(value, BarcodeFormat.QR_CODE, 0, 0);
                return ScaleForHeight(qr, height);
            }

            if (symbology == BarcodeSymbology.DataMatrix)
            {
                var dm = writer.encode(value, BarcodeFormat.DATA_MATRIX, 0, 0);
                return ScaleForHeight(dm, height);
            }

            var width = Math.Max(320, value.Length * 12 + 120);
            var linear = writer.encode(value, format, width, Math.Max(height, 56));
            return linear;
        }
        catch (Exception ex) when (ex is WriterException or ArgumentException)
        {
            // رسالة عربية مفهومة بدل نص ZXing الإنجليزي اللي مش بيقول للمستخدم يعمل إيه.
            throw new InvalidOperationException(
                $"القيمة \"{value}\" مش مناسبة لنوع الترميز المختار — استخدم Code128 أو قيمة صحيحة للترميز. ({ex.Message})", ex);
        }
    }

    private static BitMatrix ScaleForHeight(BitMatrix source, int targetHeight)
    {
        if (source.Height <= 0)
        {
            return source;
        }

        var scale = Math.Max(1, targetHeight / source.Height);
        var width = source.Width * scale;
        var height = source.Height * scale;
        var scaled = new BitMatrix(width, height);
        for (var y = 0; y < source.Height; y++)
        {
            for (var x = 0; x < source.Width; x++)
            {
                if (!source[x, y])
                {
                    continue;
                }

                for (var yy = 0; yy < scale; yy++)
                {
                    for (var xx = 0; xx < scale; xx++)
                    {
                        scaled[x * scale + xx, y * scale + yy] = true;
                    }
                }
            }
        }

        return scaled;
    }

    private static string BitMatrixToSvg(BitMatrix matrix, int targetHeight, int moduleWidth)
    {
        var sb = new StringBuilder(1024);
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" ");
        sb.Append("width=\"").Append(matrix.Width).Append("\" ");
        sb.Append("height=\"").Append(matrix.Height).Append("\" ");
        sb.Append("viewBox=\"0 0 ").Append(matrix.Width).Append(' ').Append(matrix.Height).Append("\">");
        sb.Append("<rect width=\"100%\" height=\"100%\" fill=\"#ffffff\"/>");
        sb.Append("<g fill=\"#000000\">");

        NumberFormatInfo nf = CultureInfo.InvariantCulture.NumberFormat;
        for (var y = 0; y < matrix.Height; y++)
        {
            var runStart = -1;
            for (var x = 0; x <= matrix.Width; x++)
            {
                var isDark = x < matrix.Width && matrix[x, y];
                if (isDark && runStart < 0)
                {
                    runStart = x;
                }
                else if (!isDark && runStart >= 0)
                {
                    sb.Append("<rect x=\"").Append(runStart.ToString(nf))
                        .Append("\" y=\"").Append(y.ToString(nf))
                        .Append("\" width=\"").Append((x - runStart).ToString(nf))
                        .Append("\" height=\"").Append("1").Append("\"/>");
                    runStart = -1;
                }
            }
        }

        sb.Append("</g></svg>");
        return sb.ToString();
    }
}
