using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Rules;

/// <summary>
/// اختيار سعر البيع حسب نوع العميل: الجملة والموزع والتاجر والشركة بياخدوا سعر الجملة
/// لو متسجل للوحدة، وإلا سعر التجزئة. القطاعي دايماً سعر التجزئة.
/// </summary>
public static class CustomerPriceRules
{
    public static bool UsesWholesalePrice(CustomerType customerType) => customerType switch
    {
        CustomerType.Wholesale => true,
        CustomerType.Distributor => true,
        CustomerType.Company => true,
        CustomerType.Other => true,
        _ => false,
    };

    /// <summary>
    /// السعر الفعلي للوحدة حسب نوع العميل. <paramref name="retailPrice"/> هو سعر الرف،
    /// و<paramref name="wholesalePrice"/> سعر الجملة (لو null بيرجع التجزئة).
    /// </summary>
    public static decimal ResolvePrice(decimal retailPrice, decimal? wholesalePrice, CustomerType? customerType)
    {
        if (wholesalePrice is null || customerType is null)
        {
            return retailPrice;
        }

        return UsesWholesalePrice(customerType.Value) ? wholesalePrice.Value : retailPrice;
    }
}
