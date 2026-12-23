using CleverSys.Domain.Entities;

namespace CleverSys.Application.Services.Barcode;

/// <summary>
/// قاعدة اختيار نوع الترميز للباركود: EAN13 بيتقبل بس لما القيمة تصلح له فعلاً
/// (12 رقم، أو 13 رقم وكود التحقق بتاعها صح). أي قيمة تانية بتترمّز Code128.
///
/// السبب: ZXing بيرفض أي قيمة مش 12/13 رقم لـEAN13 ويرمي ArgumentException بالإنجليزي،
/// فالقالب المضبوط على EAN13 كان بيفشل مع أكواد الأصناف القصيرة (زي «42») في المعاينة
/// وفي الطباعة. الرجوع لـCode128 بيخلّي الباركود يتطبع ويتقرأ عادي بدل ما العملية تفشل.
/// </summary>
public static class BarcodeValuePolicy
{
    /// <summary>نوع الترميز الفعلي اللي هيستخدم للقيمة دي.</summary>
    public static BarcodeSymbology Resolve(BarcodeSymbology requested, string? value)
    {
        if (requested is BarcodeSymbology.QRCode or BarcodeSymbology.DataMatrix)
        {
            return requested;
        }

        if (requested == BarcodeSymbology.EAN13 && !IsEan13(value))
        {
            return BarcodeSymbology.Code128;
        }

        return requested;
    }

    /// <summary>هل القيمة تصلح لـEAN13: 12 رقم، أو 13 رقم وكود التحقق سليم.</summary>
    public static bool IsEan13(string? value)
    {
        var raw = (value ?? string.Empty).Trim();

        if (raw.Length == 12)
        {
            return raw.All(char.IsAsciiDigit);
        }

        if (raw.Length == 13 && raw.All(char.IsAsciiDigit))
        {
            return Ean13CheckDigit(raw[..12]) == raw[12] - '0';
        }

        return false;
    }

    /// <summary>كود التحقق لأول 12 رقم في EAN13.</summary>
    public static int Ean13CheckDigit(string twelveDigits)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var digit = twelveDigits[i] - '0';
            sum += i % 2 == 0 ? digit : digit * 3;
        }

        return (10 - (sum % 10)) % 10;
    }
}
