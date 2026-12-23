using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يطبع الريسيت الحراري عبر درايفر ويندوز (GDI) بدل أوامر ESC/POS الخام.
///
/// السبب: الطابعات اللي مفيهاش تشكيل عربي بتطبع الحروف مقطّعة ومقلوبة في الوضع الخام.
/// لما نطبع عبر الدرايفر، ويندوز هو اللي بيشكّل الحروف العربية ويرتّبها (Uniscribe)
/// والدرايفر بيرسم الناتج على الورق — فالنتيجة مقروءة على أي طابعة.
/// الرسم بيستخدم DrawTextW مباشرة لأن GDI+ مش بيشكّل النصوص المعقّدة.
/// </summary>
public interface IReceiptDriverPrinter
{
    bool TryPrint(string? printerName, IReadOnlyList<ReceiptDrawLine> lines, out string? error);
}

public sealed class ReceiptDriverPrinter : IReceiptDriverPrinter
{
    /// <summary>عرض الورق 80 مم بوحدات 1/100 بوصة.</summary>
    private const int PaperWidthHundredthsInch = 315;

    private const int MarginHundredthsInch = 8;

    private const int LogPixelsX = 88;
    private const int LogPixelsY = 90;
    private const int TransparentBackground = 1;
    private const int BlackBrush = 4;
    private const int ArabicCharset = 178;
    private const int RegularWeight = 400;
    private const int BoldWeight = 700;

    private const uint DtLeft = 0x00000000;
    private const uint DtCenter = 0x00000001;
    private const uint DtRight = 0x00000002;
    private const uint DtSingleLine = 0x00000020;
    private const uint DtNoPrefix = 0x00000800;
    private const uint DtRtlReading = 0x00020000;

    public bool TryPrint(string? printerName, IReadOnlyList<ReceiptDrawLine> lines, out string? error)
    {
        error = null;
        if (lines.Count == 0)
        {
            error = "لا يوجد محتوى للطباعة.";
            return false;
        }

        try
        {
            using var document = new PrintDocument();
            if (!string.IsNullOrWhiteSpace(printerName))
            {
                document.PrinterSettings.PrinterName = printerName;
            }

            if (!document.PrinterSettings.IsValid)
            {
                error = "الطابعة غير متاحة على الجهاز.";
                return false;
            }

            document.DocumentName = "CleverSys Receipt";
            document.PrintController = new StandardPrintController();
            document.OriginAtMargins = false;
            TrySetPaperSize(document, EstimateHeightHundredthsInch(lines));

            document.PrintPage += (_, e) => DrawPage(e, lines);
            document.Print();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void TrySetPaperSize(PrintDocument document, int height)
    {
        try
        {
            document.DefaultPageSettings.PaperSize =
                new PaperSize("CleverSysReceipt", PaperWidthHundredthsInch, height);
        }
        catch
        {
            // بعض الدرايفرات بترفض مقاسات مخصصة — بنكمل بالمقاس الافتراضي.
        }
    }

    private static void DrawPage(PrintPageEventArgs e, IReadOnlyList<ReceiptDrawLine> lines)
    {
        var graphics = e.Graphics!;
        var hdc = graphics.GetHdc();
        try
        {
            var dpiX = Math.Max(72, GetDeviceCaps(hdc, LogPixelsX));
            var dpiY = Math.Max(72, GetDeviceCaps(hdc, LogPixelsY));
            var pageWidth = e.PageBounds.Width * dpiX / 100;
            var margin = MarginHundredthsInch * dpiX / 100;
            var brush = GetStockObject(BlackBrush);

            SetBkMode(hdc, TransparentBackground);
            SetTextColor(hdc, 0);

            var y = margin;
            foreach (var line in lines)
            {
                var lineHeight = (int)Math.Ceiling(line.FontSize * dpiY / 72f * 1.7f);
                if (lineHeight <= 0)
                {
                    continue;
                }

                if (line.IsRule)
                {
                    var ruleRect = new NativeRect
                    {
                        Left = margin,
                        Top = y + lineHeight / 2,
                        Right = pageWidth - margin,
                        Bottom = y + lineHeight / 2 + 2,
                    };
                    FillRect(hdc, ref ruleRect, brush);
                    y += lineHeight;
                    continue;
                }

                var fontHeight = -(int)Math.Round(line.FontSize * dpiY / 72f);
                var font = CreateFontW(
                    fontHeight, 0, 0, 0,
                    line.Bold ? BoldWeight : RegularWeight,
                    0, 0, 0,
                    ArabicCharset, 0, 0, 0, 0,
                    "Tahoma");

                if (font == IntPtr.Zero)
                {
                    y += lineHeight;
                    continue;
                }

                var previousFont = SelectObject(hdc, font);
                var rect = new NativeRect
                {
                    Left = margin,
                    Top = y,
                    Right = pageWidth - margin,
                    Bottom = y + lineHeight,
                };

                if (line.LeftText is not null)
                {
                    var labelRect = rect;
                    DrawTextW(hdc, line.Text, -1, ref labelRect, DtRight | DtRtlReading | DtSingleLine | DtNoPrefix);
                    var valueRect = rect;
                    DrawTextW(hdc, line.LeftText, -1, ref valueRect, DtLeft | DtSingleLine | DtNoPrefix);
                }
                else
                {
                    var flags = (line.Alignment == ReceiptLineAlignment.Center ? DtCenter : DtRight)
                        | DtRtlReading | DtSingleLine | DtNoPrefix;
                    var textRect = rect;
                    DrawTextW(hdc, line.Text, -1, ref textRect, flags);
                }

                SelectObject(hdc, previousFont);
                DeleteObject(font);
                y += lineHeight;
            }
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }
    }

    private static int EstimateHeightHundredthsInch(IReadOnlyList<ReceiptDrawLine> lines)
    {
        var total = 0f;
        foreach (var line in lines)
        {
            total += line.FontSize * 1.7f / 72f * 100f;
        }

        // هوامش + مساحة تغذية بعد الريسيت
        return (int)Math.Ceiling(total * 1.1f) + (MarginHundredthsInch * 2) + 40;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFontW(
        int height, int width, int escapement, int orientation,
        int weight, uint italic, uint underline, uint strikeOut, uint charSet,
        uint outputPrecision, uint clipPrecision, uint quality, uint pitchAndFamily,
        string faceName);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    private static extern int SetTextColor(IntPtr hdc, int color);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr hdc, int index);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(IntPtr hdc, string text, int length, ref NativeRect rect, uint format);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr hdc, ref NativeRect rect, IntPtr brush);
}
