namespace CleverSys.App.Services.Printing;

/// <summary>طريقة إرسال الريسيت الحراري للطابعة.</summary>
public enum ReceiptPrintMode
{
    /// <summary>رسم الريسيت كصورة وإرسالها كصورة نقطية (الافتراضي — العربي بيطلع متصل وصحيح).</summary>
    Image = 0,

    /// <summary>الطباعة عبر درايفر ويندوز (GDI).</summary>
    Driver = 1,

    /// <summary>إرسال نص ESC/POS خام بترميز CP1256.</summary>
    Raw = 2,
}

/// <summary>
/// اختيار طريقة طباعة الريسيت الحراري.
///
/// الافتراضي: صورة — لأن أغلب طابعات ESC/POS في مصر مفيهاش تشكيل عربي، فالنص الخام
/// بيطلع حروفه مقطّعة ومقلوبة. الصورة بتطلع العربي صح على أي طابعة.
/// للتحويل: متغيّر بيئة <c>CLEVER_RECEIPT_MODE</c> بقيمة <c>image</c> أو <c>driver</c> أو <c>raw</c>.
/// </summary>
public static class ReceiptPrintingOptions
{
    public const string ModeEnvironmentVariable = "CLEVER_RECEIPT_MODE";

    public static ReceiptPrintMode Resolve()
    {
        var mode = Environment.GetEnvironmentVariable(ModeEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(mode))
        {
            return ReceiptPrintMode.Image;
        }

        return mode.Trim().ToLowerInvariant() switch
        {
            "raw" or "text" => ReceiptPrintMode.Raw,
            "driver" or "gdi" => ReceiptPrintMode.Driver,
            _ => ReceiptPrintMode.Image,
        };
    }

    /// <summary>هل نطبع عبر درايفر ويندوز؟</summary>
    public static bool UseDriverPrinting() => Resolve() == ReceiptPrintMode.Driver;
}
