using CleverSys.Api.Endpoints;

namespace CleverSys.Api.Tests;

/// <summary>
/// قواعد الخصم في شاشة البيع من الموبايل: خصم البنود + خصم الفاتورة على نفس السقف.
/// </summary>
public sealed class SaleDiscountPolicyTests
{
    [Fact]
    public void NormalizeInvoiceDiscount_RejectsNegativeAndRoundsToPiasters()
    {
        Assert.Equal(0m, SaleDiscountPolicy.NormalizeInvoiceDiscount(-15m));
        Assert.Equal(12.35m, SaleDiscountPolicy.NormalizeInvoiceDiscount(12.345m));
        Assert.Equal(7m, SaleDiscountPolicy.NormalizeInvoiceDiscount(7m));
    }

    [Fact]
    public void Ceiling_IsFivePercentOfCatalogueTotal()
    {
        Assert.Equal(5m, SaleDiscountPolicy.Ceiling(100m));
        Assert.Equal(0m, SaleDiscountPolicy.Ceiling(0m));
        Assert.Equal(2.5m, SaleDiscountPolicy.Ceiling(50m));
    }

    [Fact]
    public void TotalDiscount_AddsInvoiceDiscountOnTopOfPriceReduction()
    {
        // كتالوج 100، الكاشير باع بـ 95 (خصم بنود 5)، وخصم فاتورة 3 → الإجمالي 8.
        Assert.Equal(8m, SaleDiscountPolicy.TotalDiscount(100m, 95m, 3m));
        Assert.Equal(3m, SaleDiscountPolicy.TotalDiscount(100m, 100m, 3m));
        Assert.Equal(5m, SaleDiscountPolicy.TotalDiscount(100m, 95m, 0m));
    }

    [Fact]
    public void TotalDiscount_NeverGoesNegativeWhenTheTicketIsSoldAboveCatalogue()
    {
        Assert.Equal(0m, SaleDiscountPolicy.TotalDiscount(100m, 120m, 0m));
    }

    [Fact]
    public void NeedsApproval_IgnoresPiasterRounding()
    {
        Assert.False(SaleDiscountPolicy.NeedsApproval(5.01m, 5m));
        Assert.False(SaleDiscountPolicy.NeedsApproval(5m, 5m));
        Assert.True(SaleDiscountPolicy.NeedsApproval(5.02m, 5m));
        Assert.True(SaleDiscountPolicy.NeedsApproval(8m, 5m));
    }
}
