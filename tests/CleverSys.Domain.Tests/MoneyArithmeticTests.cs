using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// اختبارات الحساب النقدي والدقة: الدقة الكاملة لـ decimal عبر بنود متعددة،
/// وحساب سطر البند مع الخصم، والخصم الذي يتجاوز قيمة البند (نقطة تحقق حدية).
/// </summary>
public sealed class MoneyArithmeticTests
{
    [Fact]
    public void SalesInvoiceItem_LineTotal_AppliesQuantityAndDiscount()
    {
        var line = SalesInvoiceItem.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity: 2m, defaultPrice: 9.99m, finalPrice: 9.99m, discountAmount: 1.50m);

        Assert.Equal(18.48m, line.LineTotal);
    }

    [Fact]
    public void SalesInvoiceItem_NegativeQuantity_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesInvoiceItem.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity: -1m, defaultPrice: 10m, finalPrice: 10m));
    }

    [Fact]
    public void SalesInvoiceItem_ZeroQuantity_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesInvoiceItem.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity: 0m, defaultPrice: 10m, finalPrice: 10m));
    }

    /// <summary>
    /// 999 بند كل منها 0.99 — مجموع محدّد بمقدار 989.01 بدون أي انحراف عشري
    /// (لأن كل الحسابات تتم عبر decimal وليس float/double).
    /// </summary>
    [Fact]
    public void SalesInvoice_ManyFractionalItems_TotalIsExact()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = SalesInvoice.Create("SI-SUM", DateTime.Today, customerId: null, warehouseId: null, PaymentType.Cash);

        for (var i = 0; i < 999; i++)
        {
            invoice.AddItem(itemId, unitId, 1m, 0.99m, 0.99m);
        }

        Assert.Equal(989.01m, invoice.SubTotal);
        Assert.Equal(0m, invoice.DiscountAmount);
        Assert.Equal(989.01m, invoice.Total);
    }

    /// <summary>
    /// GOLDEN — الخصم لا يقيد بأنه <= قيمة البند/الفاتورة؛ فخصم 15 على سعر 10
    /// يعطي إجمالي فاتورة سالباً (-5). هذا سلوك حدّي حالي يستوجب قرار عمل
    /// (منع أو اعتراض في واجهة المستخدم)، انظر docs/qa/test-strategy.md §الملاحظات.
    /// </summary>
    [Fact]
    public void SalesInvoice_DiscountExceedingSubTotal_ProducesNegativeTotal()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = SalesInvoice.Create("SI-DISC", DateTime.Today, customerId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 1m, 10m, 10m, discountAmount: 15m);

        Assert.Equal(-5m, invoice.Total);
        Assert.Equal(InvoicePaymentState.Paid, invoice.PaymentState);
    }

    [Fact]
    public void SalesInvoice_TaxAdjacentInvariants_PricesAndDiscountsAreNonNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesInvoiceItem.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, defaultPrice: 10m, finalPrice: -5m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesInvoiceItem.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, defaultPrice: 10m, finalPrice: 10m, discountAmount: -1m));
    }
}