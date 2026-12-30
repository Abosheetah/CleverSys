using CleverSys.Domain.Enums;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// قواعد استلام المشتريات من الموبايل: نوع الدفع اللي جاي من التطبيق،
/// والتحقق إن اللي وصل فعلاً أرقام معقولة قبل ما تتحول فاتورة شراء.
/// </summary>
public static class PurchaseReceiveIntake
{
    /// <summary>نوع الدفع من نص التطبيق — الافتراضي كاش لو النص مش معروف.</summary>
    public static PaymentType ParsePaymentType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return PaymentType.Cash;
        }

        var trimmed = value.Trim();
        if (trimmed.All(char.IsDigit))
        {
            return PaymentType.Cash;
        }

        return Enum.TryParse<PaymentType>(trimmed, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : PaymentType.Cash;
    }

    /// <summary>رسالة الخطأ الأولى في بنود الاستلام، أو null لو كلها سليمة.</summary>
    public static string? Validate(IEnumerable<(decimal Quantity, decimal UnitCost)> lines)
    {
        foreach (var (quantity, unitCost) in lines)
        {
            if (quantity <= 0m)
            {
                return "الكمية المستلمة لازم تكون أكبر من صفر.";
            }

            if (unitCost < 0m)
            {
                return "سعر الشراء لا يمكن يكون بالسالب.";
            }
        }

        return null;
    }
}
