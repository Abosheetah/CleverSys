using System.Globalization;

namespace CleverSys.Domain.Common;

/// <summary>
/// باركود EAN-13 في نطاق الاستخدام الداخلي (بادئة 200–299). البادئات دي محجوزة من
/// GS1 للاستخدام الداخلي في المحل نفسه، فباركود مولَّد هنا مستحيل يتعارض مع باركود
/// مصنع حقيقي على منتج بيتشرى — وده الفرق بين باركود آمن وباركود ممكن يقرأ غلط.
/// </summary>
public static class InternalBarcode
{
    /// <summary>طول الباركود الكامل: ١٢ رقم بيانات + رقم تحقق.</summary>
    public const int Length = 13;

    public const int MinPrefix = 200;
    public const int MaxPrefix = 299;

    private const int BodyLength = Length - 1;

    /// <summary>عدد الأرقام العشوائية بعد البادئة الثلاثية.</summary>
    private const int PayloadLength = BodyLength - 3;

    /// <summary>هل الباركود EAN-13 صالح وبادئته داخل نطاق الاستخدام الداخلي؟</summary>
    public static bool IsInternalUse(string? barcode)
    {
        if (barcode is not { Length: Length } || !barcode.All(char.IsAsciiDigit))
        {
            return false;
        }

        var prefix = ((barcode[0] - '0') * 100) + ((barcode[1] - '0') * 10) + (barcode[2] - '0');
        if (prefix is < MinPrefix or > MaxPrefix)
        {
            return false;
        }

        return CheckDigit(barcode[..BodyLength]) == barcode[^1] - '0';
    }

    /// <summary>رقم التحقق EAN-13: الأرقام بالأوزان ١،٣،١،٣… ثم أقرب عشرة أعلى.</summary>
    public static int CheckDigit(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        if (body.Length != BodyLength)
        {
            throw new ArgumentException($"جسم الباركود لازم يكون {BodyLength} رقم.", nameof(body));
        }

        var sum = 0;
        for (var i = 0; i < body.Length; i++)
        {
            var digit = body[i] - '0';
            if (digit is < 0 or > 9)
            {
                throw new ArgumentException("جسم الباركود لازم يكون أرقام فقط.", nameof(body));
            }

            sum += i % 2 == 0 ? digit : digit * 3;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>يبني باركودًا كاملًا من ١٢ رقمًا (بادئة + بيانات) بإضافة رقم التحقق.</summary>
    public static string Create(string twelveDigits)
    {
        var check = CheckDigit(twelveDigits);
        return twelveDigits + (char)('0' + check);
    }

    /// <summary>
    /// يولّد باركودًا داخليًا جديدًا: بادئة عشوائية 200–299 + ١٠ أرقام عشوائية + رقم تحقق.
    /// الفريد مش مضمون هنا — اللي بيتأكد إنه مش مسجّل لأي صنف هو الاستعلام قبل عرضه.
    /// </summary>
    /// <param name="random">مصدر العشوائية؛ الافتراضي عشوائية مشتركة آمنة للتوازي.</param>
    /// <param name="avoidTwoDigitPrefix">
    /// بادئة الميزان الرقمية (مثل «24») اللي بنبعد عنها، عشان الباركود المولَّد
    /// مايتقريش كليبل موزون لو اتمسح.
    /// </param>
    public static string Generate(Random? random = null, string? avoidTwoDigitPrefix = null)
    {
        random ??= Random.Shared;

        var avoid = avoidTwoDigitPrefix is null
            ? null
            : new string(avoidTwoDigitPrefix.Where(char.IsAsciiDigit).ToArray());

        if (avoid is not { Length: 2 })
        {
            avoid = null;
        }

        var prefixes = Enumerable.Range(MinPrefix, MaxPrefix - MinPrefix + 1)
            .Where(prefix => avoid is null
                             || !prefix.ToString("D3", CultureInfo.InvariantCulture).StartsWith(avoid, StringComparison.Ordinal))
            .ToArray();

        var chosen = prefixes[random.Next(prefixes.Length)];
        var body = chosen.ToString("D3", CultureInfo.InvariantCulture) + RandomDigits(random, PayloadLength);

        return Create(body);
    }

    private static string RandomDigits(Random random, int count)
    {
        var digits = new char[count];
        for (var i = 0; i < count; i++)
        {
            digits[i] = (char)('0' + random.Next(0, 10));
        }

        return new string(digits);
    }
}
