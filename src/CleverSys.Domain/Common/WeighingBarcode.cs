namespace CleverSys.Domain.Common;

/// <summary>
/// بناء وتحليل باركود الصنف الموزون (EAN-13) الذي تطبعه الميزان الرقمية:
/// بادئة النظام (رقمان) + كود الوزن للصنف (5 أرقام) + السعر الإجمالي بالقرش (5 أرقام)
/// + رقم التحقق (رقم واحد) = 13 رقمًا. عند مسح الليبل في نقطة البيع يُستخرج كود الوزن
/// والسعر المدفوع مباشرةً من الباركود دون الرجوع لسعر الصنف الأساسي.
/// </summary>
public static class WeighingBarcode
{
    public const int Length = 13;
    public const int PrefixLength = 2;
    public const int ItemCodeLength = 5;
    public const int PriceLength = 5;
    public const decimal PriceScale = 100m;
    public const string DefaultPrefix = "24";

    public static bool IsWellFormed(string? barcode) =>
        barcode is { Length: Length } && barcode.All(char.IsAsciiDigit);

    /// <summary>يبني باركود EAN-13 كاملًا (13 رقمًا) من بادئة النظام وكود الوزن والسعر.</summary>
    public static string Build(string? prefix, string? itemCode, decimal price)
    {
        var body = BuildBody(prefix, itemCode, price);
        return body + CheckDigit(body);
    }

    /// <summary>يبني الأرقام الاثني عشر الأولى (بدون رقم التحقق) — مفيد للمعاينة.</summary>
    public static string BuildBody(string? prefix, string? itemCode, decimal price) =>
        NormalizePrefix(prefix) + NormalizeItemCode(itemCode) + ToPriceUnits(price);

    /// <summary>
    /// يحاول تحليل باركود ليبل موزون: يتحقق من الطول والبادئة ورقم التحقق،
    /// ثم يستخرج كود الوزن والسعر المدفوع.
    /// </summary>
    public static bool TryParse(string? barcode, string? prefix, out string itemCode, out decimal price)
    {
        itemCode = string.Empty;
        price = 0m;

        if (!IsWellFormed(barcode))
        {
            return false;
        }

        var normalizedPrefix = NormalizePrefix(prefix);
        if (!barcode!.StartsWith(normalizedPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var body = barcode[..(Length - 1)];
        if (CheckDigit(body) != barcode[Length - 1] - '0')
        {
            return false;
        }

        itemCode = barcode.Substring(PrefixLength, ItemCodeLength);
        price = int.Parse(barcode.Substring(PrefixLength + ItemCodeLength, PriceLength)) / PriceScale;
        return true;
    }

    /// <summary>رقم التحقق وفق خوارزمية EAN-13 (الفردي ×1 والزوجي ×3).</summary>
    public static int CheckDigit(string body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);

        var sum = 0;
        for (var i = 0; i < body.Length; i++)
        {
            var digit = body[i] - '0';
            sum += i % 2 == 0 ? digit : digit * 3;
        }

        return (10 - sum % 10) % 10;
    }

    public static string NormalizePrefix(string? prefix)
    {
        var digits = Digits(prefix);
        if (digits.Length == 0)
        {
            digits = DefaultPrefix;
        }

        if (digits.Length > PrefixLength)
        {
            digits = digits[..PrefixLength];
        }

        return digits.PadLeft(PrefixLength, '0');
    }

    public static string NormalizeItemCode(string? itemCode)
    {
        var digits = Digits(itemCode);
        if (digits.Length == 0)
        {
            digits = "0";
        }

        if (digits.Length > ItemCodeLength)
        {
            digits = digits[^ItemCodeLength..];
        }

        return digits.PadLeft(ItemCodeLength, '0');
    }

    private static string ToPriceUnits(decimal price)
    {
        var units = (int)Math.Round(price * PriceScale, MidpointRounding.AwayFromZero);
        units = Math.Clamp(units, 0, (int)Math.Pow(10, PriceLength) - 1);
        return units.ToString(new string('0', PriceLength));
    }

    private static string Digits(string? value) =>
        value is null ? string.Empty : new string(value.Where(char.IsAsciiDigit).ToArray());
}
