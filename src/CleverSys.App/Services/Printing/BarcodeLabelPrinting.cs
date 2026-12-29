using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// الحقول النصية اللي تتطبع على ملصق الباركود — بتتجمّع من الصنف وقت تنفيذ المهمة.
/// الباركود نفسه مش هنا: بيتطبع بأمر الطابعة الأصلي (ZPL أو TSPL) عشان يفضل حاد وقابل للمسح.
/// </summary>
public sealed record LabelContent(
    string BarcodeValue,
    string? Name = null,
    string? Price = null,
    string? Expiry = null,
    string? Warehouse = null,
    string? Location = null)
{
    public string? ValueFor(string field) => field switch
    {
        "name" => Name,
        "price" => Price,
        "expiry" => Expiry,
        "warehouse" => Warehouse,
        "location" => Location,
        _ => null,
    };

    /// <summary>
    /// هل فيه حقل فيه حروف عربية؟ طابعات الملصقات الخام (ZPL/TSPL) مش بتشكّل العربي (الحروف تطلع مقطّعة ومقلوبة)،
    /// فلما يكون فيه عربي بنرسم النص صورة ونبعتها كصورة نقطية.
    /// </summary>
    public bool HasArabicText
    {
        get
        {
            foreach (var value in new[] { Name, Price, Expiry, Warehouse, Location })
            {
                if (!string.IsNullOrEmpty(value) && ContainsArabic(value))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public static bool ContainsArabic(string value)
    {
        foreach (var c in value)
        {
            if (c is >= '\u0600' and <= '\u06FF')
            {
                return true;
            }

            if (c is >= '\u0750' and <= '\u077F')
            {
                return true;
            }

            if (c is >= '\uFB50' and <= '\uFDFF')
            {
                return true;
            }

            if (c is >= '\uFE70' and <= '\uFEFF')
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// صورة الملصق بعد التحويل لأبيض/أسود: بت واحد لكل بكسل، أول بكسل في الصف هو البت الأعلى في أول بايت.
/// نفس اصطلاح ZPL في الأمر <c>^GFA</c>، فالبايتات بتتبعت كما هي.
/// </summary>
public sealed class LabelBitmap
{
    public LabelBitmap(int widthDots, int heightDots, byte[] bits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthDots);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightDots);
        ArgumentNullException.ThrowIfNull(bits);

        WidthDots = widthDots;
        HeightDots = heightDots;
        Bits = bits;

        if (bits.Length != BytesPerRow * heightDots)
        {
            throw new ArgumentException("عدد بايتات الصورة لا يطابق أبعادها.", nameof(bits));
        }
    }

    public int WidthDots { get; }

    public int HeightDots { get; }

    public int BytesPerRow => (WidthDots + 7) / 8;

    public byte[] Bits { get; }

    /// <summary>
    /// يحوّل سطوع صورة PNG اللي رجّعها الرسّام لصورة أحادية اللون،
    /// ويقص الأعمدة/الصفوف الفاضية من الحواف عشان الملصق ما يطلعش بإزاحة.
    /// </summary>
    public static LabelBitmap FromLuminance(PngImage image, byte threshold = 128)
    {
        ArgumentNullException.ThrowIfNull(image);

        var left = image.Width;
        var right = -1;
        var top = image.Height;
        var bottom = -1;

        for (var y = 0; y < image.Height; y++)
        {
            var rowStart = y * image.Width;
            for (var x = 0; x < image.Width; x++)
            {
                if (image.Luminance[rowStart + x] >= threshold)
                {
                    continue;
                }

                if (x < left)
                {
                    left = x;
                }

                if (x > right)
                {
                    right = x;
                }

                if (y < top)
                {
                    top = y;
                }

                bottom = y;
            }
        }

        if (right < 0)
        {
            // صورة فاضية تماماً — صف واحد فاضي بدل استثناء.
            return new LabelBitmap(1, 1, new byte[1]);
        }

        var width = right - left + 1;
        var height = bottom - top + 1;
        var bytesPerRow = (width + 7) / 8;
        var data = new byte[bytesPerRow * height];

        for (var y = 0; y < height; y++)
        {
            var sourceRow = (top + y) * image.Width;
            var targetRow = y * bytesPerRow;
            for (var x = 0; x < width; x++)
            {
                if (image.Luminance[sourceRow + left + x] >= threshold)
                {
                    continue;
                }

                data[targetRow + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }

        return new LabelBitmap(width, height, data);
    }
}

/// <summary>يرسم الحقول النصية للملصق (بالعربي المتصل) كصورة عند دقة الطابعة.</summary>
public interface ILabelImageRenderer
{
    /// <summary>بيرجّع null لو مفيش أي حقل نصي فيه بيانات.</summary>
    LabelBitmap? Render(LabelContent content, LabelTemplateDto template, PrinterConfigurationDto printer, LabelDisplayOptions? display = null);
}

/// <summary>طوابير الطباعة المثبتة على ويندوز — مصدر اختيار الطابعة بدل الاسم المكتوب يدوياً.</summary>
public interface IInstalledPrinterProvider
{
    IReadOnlyList<string> GetInstalledPrinters();

    /// <summary>الاسم الحقيقي للطابور المطابق للاسم المحفوظ (بدون حساسية لحالة الحروف)، أو null لو مش مثبت.</summary>
    string? Resolve(string? configuredName);
}

/// <summary>نتيجة إرسال الملصق — الاسم اللي اتبعت عليه فعلاً، وهل اتبعت كصورة، والحمولة للديباج.</summary>
public sealed record LabelPrintOutcome(string PrinterName, bool UsedGraphic, string Language, byte[] Payload);

public interface IBarcodeLabelPrinter
{
    LabelPrintOutcome Print(PrintJobDto job, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content);
}

/// <summary>
/// يبعت ملصق الباركود لطابعة مثبتة فعلًا عبر نفس مسار الإرسال الخام اللي الريسيت بيستخدمه.
/// لغة الأوامر بتتحدد لكل طابعة من إعداداتها (<see cref="LabelPrinterLanguage"/>):
/// TSPL لطابعات Xprinter/TSC، وZPL لطابعات Zebra.
/// لو فيه عربي: النص بيترسم صورة وتتبعت BITMAP (TSPL) أو ^GFA (ZPL)، والباركود بيفضل أمر الطابعة الأصلي.
/// الإرسال هو آخر خطوة — أي استثناء بيطلع للعامل اللي بيسجّل المهمة فاشلة مع LastError.
/// </summary>
/// <summary>
/// خيارات عرض الملصق (محاذاة/ألوان) — واجهة صغيرة عشان الاختبارات ما تحتاجش
/// تقرا إعدادات الطابعة الحقيقية أو تلمس GDI/COM وقت الرسم.
/// </summary>
public interface ILabelDisplayOptionsProvider
{
    LabelDisplayOptions Get();
}

/// <summary>التنفيذ الحقيقي: بيقرأ إعدادات طباعة الريسيت من الجهاز.</summary>
public sealed class ReceiptPrinterLabelDisplayOptions : ILabelDisplayOptionsProvider
{
    public LabelDisplayOptions Get() => new ReceiptPrinterSetting().GetLabelDisplay();
}

public sealed class BarcodeLabelPrinter(
    ILabelZplBuilder zplBuilder,
    ILabelTsplBuilder tsplBuilder,
    ILabelImageRenderer imageRenderer,
    IRawPrinterTransport transport,
    IInstalledPrinterProvider printers,
    ILabelDisplayOptionsProvider? displayOptions = null) : IBarcodeLabelPrinter
{
    /// <summary>شكل الملصق المحلي (محاذاة/ألوان) من print-settings.json — نفس اللي المعاينة بتستخدمه.</summary>
    private LabelDisplayOptions DisplayOptions =>
        (displayOptions ?? new ReceiptPrinterLabelDisplayOptions()).Get();

    public LabelPrintOutcome Print(PrintJobDto job, LabelTemplateDto template, PrinterConfigurationDto printer, LabelContent content)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentNullException.ThrowIfNull(content);

        var target = printers.Resolve(printer.Name)
            ?? throw new InvalidOperationException(
                $"الطابعة «{printer.Name}» غير مثبتة على الجهاز — اختر طابعة من القائمة في إعدادات ملصقات الباركود.");

        var copies = Math.Clamp(job.Copies, 1, 5);
        var language = LabelPrinterLanguage.Resolve(printer);

        // نوع الترميز بيتحدد من القيمة نفسها: 13 رقم بكود تحقق سليم = EAN13، وغيره Code128،
        // إلا لو القالب متحدد له ترميز صراحةً. وبعد الاختيار بنبعت القيمة بالشكل اللي يليق بالترميز
        // (EAN13 بياخد 12 رقم — الطابعة بتحسب رقم التحقق).
        var (symbology, encodedValue) = LabelBarcodeComposer.Choose(template, content.BarcodeValue);
        template = template with { BarcodeType = symbology };
        content = content with { BarcodeValue = encodedValue };

        if (language == LabelCommandLanguage.EscPos)
        {
            // طابعة في وضع الإيصالات: أوامر TSPL/ZPL بتتطبع عندها كنص، فالملصق بيتبعت صورة نقطية
            // واحدة (باركود مرسوم بمكتبة ZXing + النص) بنفس أمر GS v 0 اللي الإيصالات بتستخدمه.
            LabelBitmap? textBitmap;
            try
            {
                textBitmap = imageRenderer.Render(content, template, printer, DisplayOptions);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"تعذّر تجهيز الملصق كصورة: {ex.Message}", ex);
            }

            var composed = LabelBarcodeComposer.Compose(content, template, printer, textBitmap);
            var image = PngImage.FromLuminance(composed.WidthDots, composed.HeightDots, ToLuminance(composed));
            var raster = EscPosRasterEncoder.WrapForPrinter(
                EscPosRasterEncoder.EncodeRaster(image, maxWidthDots: composed.WidthDots),
                feedLines: 6);

            var rasterTarget = transport.Send(target, raster, $"CleverSys label {job.DocumentNumber}");
            return new LabelPrintOutcome(rasterTarget, true, LabelPrinterLanguage.Name(language), raster);
        }

        var usedGraphic = false;
        byte[] payload;

        if (content.HasArabicText)
        {
            LabelBitmap? bitmap;
            try
            {
                bitmap = imageRenderer.Render(content, template, printer, DisplayOptions);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"تعذّر تجهيز الملصق كصورة: {ex.Message}", ex);
            }

            if (bitmap is not null && bitmap.WidthDots <= 1 && bitmap.HeightDots <= 1)
            {
                // الصورة رجعت بكسل واحد فاضي: الرسم اتم من غير أي محتوى (خط عربي مش متاح على الجهاز
                // مثلًا)، والنتيجة ملصق بباركود بس من غير اسم ولا سعر. بنوقف برسالة واضحة بدل ملصق ناقص.
                throw new InvalidOperationException(
                    "الملصق هيطلع من غير نص: تعذّر رسم اسم الصنف أو السعر على الجهاز. "
                    + "تأكد من وجود خط Tahoma ومن إن الصنف له اسم، أو راجع ترتيب الحقول في قالب الملصق.");
            }

            if (bitmap is null)
            {
                // مفيش حقل نصي فيه بيانات — الباركود لوحده.
                payload = Build(language, template, printer, content, copies);
            }
            else
            {
                payload = language == LabelCommandLanguage.Tspl
                    ? tsplBuilder.BuildGraphicTspl(bitmap, template, printer, content, copies)
                    : zplBuilder.BuildGraphicZpl(bitmap, template, printer, content, copies);
                usedGraphic = true;
            }
        }
        else
        {
            payload = Build(language, template, printer, content, copies);
        }

        var sentTo = transport.Send(target, payload, $"CleverSys label {job.DocumentNumber}");
        return new LabelPrintOutcome(sentTo, usedGraphic, LabelPrinterLanguage.Name(language), payload);
    }

    /// <summary>يحوّل صورة الملصق الأحادية اللون لسطوع (0 أسود / 255 أبيض) لأمر ESC/POS.</summary>
    private static byte[] ToLuminance(LabelBitmap bitmap)
    {
        var pixels = new byte[bitmap.WidthDots * bitmap.HeightDots];
        for (var y = 0; y < bitmap.HeightDots; y++)
        {
            var rowStart = y * bitmap.BytesPerRow;
            for (var x = 0; x < bitmap.WidthDots; x++)
            {
                var isDark = (bitmap.Bits[rowStart + (x >> 3)] & (0x80 >> (x & 7))) != 0;
                pixels[(y * bitmap.WidthDots) + x] = isDark ? (byte)0 : (byte)255;
            }
        }

        return pixels;
    }

    private byte[] Build(
        LabelCommandLanguage language,
        LabelTemplateDto template,
        PrinterConfigurationDto printer,
        LabelContent content,
        int copies) =>
        language == LabelCommandLanguage.Tspl
            ? tsplBuilder.BuildTspl(template, printer, content, copies)
            : zplBuilder.BuildZpl(template, printer, content, copies);
}

/// <summary>
/// قائمة طوابير الطباعة المثبتة من ويندوز (نفس مصدر درايفر الريسيت)،
/// والاختيار بيطابق الاسم المحفوظ على الطابور الحقيقي بدل ما يقع على الافتراضية بصمت.
/// </summary>
public sealed class WindowsInstalledPrinterProvider : IInstalledPrinterProvider
{
    public IReadOnlyList<string> GetInstalledPrinters()
    {
        if (!OperatingSystem.IsWindows())
        {
            return Array.Empty<string>();
        }

        return ListInstalled()
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public string? Resolve(string? configuredName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var name = configuredName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        foreach (var installed in ListInstalled())
        {
            if (string.Equals(installed, name, StringComparison.OrdinalIgnoreCase))
            {
                return installed;
            }
        }

        return null;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static IEnumerable<string> ListInstalled() =>
        System.Drawing.Printing.PrinterSettings.InstalledPrinters
            .Cast<string>()
            .Where(name => !string.IsNullOrWhiteSpace(name));
}
