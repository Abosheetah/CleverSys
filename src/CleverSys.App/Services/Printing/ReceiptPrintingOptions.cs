namespace CleverSys.App.Services.Printing;

/// <summary>
/// طريقة إرسال الريسيت الحراري للطابعة.
///
/// الافتراضي: عبر درايفر ويندوز (GDI) — الدرايفر بيعمل تشكيل العربي وترتيبه بنفسه،
/// فالرسيت بيطلع مقروء على أي طابعة حتى لو مش بتفهم العربي في وضع ESC/POS الخام.
/// للرجوع للإرسال الخام: متغيّر بيئة <c>CLEVER_RECEIPT_MODE=raw</c>.
/// </summary>
public static class ReceiptPrintingOptions
{
    public const string ModeEnvironmentVariable = "CLEVER_RECEIPT_MODE";

    public const string RawMode = "raw";

    /// <summary>هل نطبع عبر درايفر ويندوز؟ (الافتراضي نعم)</summary>
    public static bool UseDriverPrinting()
    {
        var mode = Environment.GetEnvironmentVariable(ModeEnvironmentVariable);
        return !string.Equals(mode, RawMode, StringComparison.OrdinalIgnoreCase);
    }
}
