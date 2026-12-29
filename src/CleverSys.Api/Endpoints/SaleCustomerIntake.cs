using CleverSys.Domain.Enums;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// تجهيز بيانات العميل الجديد اللي الكاشير بيفتحه من شاشة البيع:
/// تنظيف رقم الموبايل (مسافات وشرطات وأرقام عربية) وقراءة نوع العميل.
/// </summary>
public static class SaleCustomerIntake
{
    /// <summary>أقل طول لاسم العميل المقبول — اسم من حرف واحد غالبًا ضغطة زر بالغلط.</summary>
    public const int MinimumNameLength = 2;

    /// <summary>
    /// تنظيف رقم الموبايل: الأرقام العربية بتتحول إنجليزي، والمسافات والشرطات والأقواس بتتشال،
    /// وعلامة + بتفضل في الأول لو موجودة. رقم مش أرقام بس بيرجع فاضي.
    /// </summary>
    public static string? NormalizeMobile(string? mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile))
        {
            return null;
        }

        var builder = new System.Text.StringBuilder(mobile.Length);
        foreach (var raw in mobile.Trim())
        {
            var ch = raw switch
            {
                >= '\u0660' and <= '\u0669' => (char)('0' + (raw - '\u0660')),
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (raw - '\u06F0')),
                _ => raw,
            };

            if (char.IsDigit(ch))
            {
                builder.Append(ch);
            }
            else if (ch == '+' && builder.Length == 0)
            {
                builder.Append(ch);
            }
        }

        var digits = builder.ToString();
        return digits.TrimStart('+').Length == 0 ? null : digits;
    }

    /// <summary>نوع العميل من نص التطبيق — الافتراضي تجزئة لو مش معروف.</summary>
    public static CustomerType ParseType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return CustomerType.Retail;
        }

        var trimmed = value.Trim();

        // التطبيق بيبعت الاسم (Retail / Wholesale ...). أي رقم جاي (زي "99") مش نوع عميل
        // حتى لو رقمه موجود في الـ enum — بنعتبره تجزئة بدل ما نفترض حاجة.
        if (trimmed.All(char.IsDigit))
        {
            return CustomerType.Retail;
        }

        return Enum.TryParse<CustomerType>(trimmed, ignoreCase: true, out var parsed) &&
               Enum.IsDefined(parsed)
            ? parsed
            : CustomerType.Retail;
    }
}
