using CleverSys.Application.Features.Printing.Dtos;

namespace CleverSys.App.Services.Printing;

/// <summary>لغة أوامر طابعة الملصقات.</summary>
public enum LabelCommandLanguage
{
    /// <summary>ZPL — طابعات Zebra (وTSC في وضع التوافق).</summary>
    Zpl = 0,

    /// <summary>TSPL — لغة TSC، وهي الافتراضية في طابعات Xprinter الملصقات.</summary>
    Tspl = 1,
}

/// <summary>
/// اختيار لغة أوامر الطابعة من إعدادات الطابعة نفسها (<see cref="PrinterConfigurationDto.ConnectionType"/>).
///
/// الإعداد بيتظبط لكل طابعة من شاشة «إعدادات طباعة الباركود»: TSPL لطابعات Xprinter/TSC،
/// وZPL لطابعات Zebra. القيمة الفاضية معناها طابعة جديدة لسه ما اتظبطتش — والافتراضي TSPL
/// لأن طابعة العميل Xprinter. أي قيمة تانية (ZPL/EPL/HTTP/USB) بتفضل على مسار ZPL
/// عشان سلوك الطابعات القديمة ما يتغيّرش لوحده.
/// </summary>
public static class LabelPrinterLanguage
{
    public const string Zpl = "ZPL";

    public const string Tspl = "TSPL";

    public static LabelCommandLanguage Resolve(PrinterConfigurationDto printer)
    {
        ArgumentNullException.ThrowIfNull(printer);

        var value = (printer.ConnectionType ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return LabelCommandLanguage.Tspl;
        }

        return value.StartsWith(Tspl, StringComparison.OrdinalIgnoreCase)
            ? LabelCommandLanguage.Tspl
            : LabelCommandLanguage.Zpl;
    }

    public static string Name(LabelCommandLanguage language) =>
        language == LabelCommandLanguage.Tspl ? Tspl : Zpl;
}
