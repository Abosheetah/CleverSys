namespace CleverSys.Api.Endpoints;

/// <summary>
/// حساب الخصم في شاشة البيع من الموبايل: خصم البنود (نزل السعر) + خصم على إجمالي الفاتورة،
/// بسقف للكاشير. القواعد دي كانت جوه نقطة البيع نفسها؛ اتفصلت هنا عشان تتختبر لوحدها.
/// </summary>
public static class SaleDiscountPolicy
{
    /// <summary>أقصى خصم (نزل السعر) مسموح للكاشير من إجمالي التذكرة — أعلى من كده محتاج مدير.</summary>
    public const decimal CashierDiscountPercent = 5m;

    /// <summary>هامش صغير عشان فروق التقريب بالقرش ما تطلبش موافقة مدير.</summary>
    public const decimal Tolerance = 0.01m;

    /// <summary>خصم الفاتورة بيتقرّب لقرشين ومش بيقبل سالب.</summary>
    public static decimal NormalizeInvoiceDiscount(decimal requested) =>
        Math.Round(Math.Max(0m, requested), 2, MidpointRounding.AwayFromZero);

    /// <summary>سقف الخصم بالفلوس من إجمالي التذكرة بسعر الكتالوج.</summary>
    public static decimal Ceiling(decimal catalogueTotal) =>
        Math.Round(catalogueTotal * CashierDiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// إجمالي الخصم اللي بيتحسب على السقف = فرق سعر البنود + خصم الفاتورة،
    /// عشان محدش ينزّل السعر في الطلب ويلف حول السقف.
    /// </summary>
    public static decimal TotalDiscount(decimal catalogueTotal, decimal chargedTotal, decimal invoiceDiscount) =>
        Math.Max(0m, catalogueTotal - chargedTotal) + Math.Max(0m, invoiceDiscount);

    /// <summary>هل الخصم عدّى المسموح للكاشير ويحتاج موافقة مدير؟</summary>
    public static bool NeedsApproval(decimal discountGiven, decimal ceiling) =>
        discountGiven > ceiling + Tolerance;
}
