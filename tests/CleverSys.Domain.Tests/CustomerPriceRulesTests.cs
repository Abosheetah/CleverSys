using CleverSys.Domain.Enums;
using CleverSys.Domain.Rules;

namespace CleverSys.Domain.Tests;

/// <summary>
/// اختيار سعر البيع حسب نوع العميل: الجملة والموزع والتاجر والشركة بياخدوا سعر الجملة
/// لو متسجل، والقطاعي دايماً سعر التجزئة.
/// </summary>
public sealed class CustomerPriceRulesTests
{
    [Theory]
    [InlineData(CustomerType.Wholesale)]
    [InlineData(CustomerType.Distributor)]
    [InlineData(CustomerType.Company)]
    public void WholesaleCustomers_UseWholesalePrice(CustomerType type)
    {
        Assert.Equal(80m, CustomerPriceRules.ResolvePrice(100m, 80m, type));
    }

    [Fact]
    public void RetailCustomer_AlwaysUsesRetailPrice()
    {
        Assert.Equal(100m, CustomerPriceRules.ResolvePrice(100m, 80m, CustomerType.Retail));
    }

    [Fact]
    public void NoWholesalePrice_FallsBackToRetail()
    {
        Assert.Equal(100m, CustomerPriceRules.ResolvePrice(100m, null, CustomerType.Wholesale));
    }

    [Fact]
    public void NoCustomer_FallsBackToRetail()
    {
        Assert.Equal(100m, CustomerPriceRules.ResolvePrice(100m, 80m, null));
    }

    [Fact]
    public void WholesalePriceHigherThanRetail_IsStillUsedAsRecorded()
    {
        // السعر المسجل هو اللي بيتحاسب عليه — مفيش تخمين.
        Assert.Equal(120m, CustomerPriceRules.ResolvePrice(100m, 120m, CustomerType.Wholesale));
    }
}
