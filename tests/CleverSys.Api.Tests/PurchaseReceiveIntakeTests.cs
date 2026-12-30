using CleverSys.Api.Endpoints;
using CleverSys.Domain.Enums;

namespace CleverSys.Api.Tests;

/// <summary>
/// استلام مشتريات: نوع الدفع بيتقرأ من نص التطبيق، والكميات والأسعار الغلط
/// بتترفض قبل ما تتحول فاتورة شراء بتزيد المخزن.
/// </summary>
public sealed class PurchaseReceiveIntakeTests
{
    [Theory]
    [InlineData("cash", PaymentType.Cash)]
    [InlineData("Credit", PaymentType.Credit)]
    [InlineData(" installment ", PaymentType.Installment)]
    public void Payment_type_is_read_from_the_app_value(string raw, PaymentType expected)
    {
        Assert.Equal(expected, PurchaseReceiveIntake.ParsePaymentType(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vip")]
    [InlineData("3")]
    public void Unknown_payment_type_falls_back_to_cash(string? raw)
    {
        Assert.Equal(PaymentType.Cash, PurchaseReceiveIntake.ParsePaymentType(raw));
    }

    [Fact]
    public void Accepts_positive_quantities_and_prices()
    {
        Assert.Null(PurchaseReceiveIntake.Validate([(5m, 10m), (1.5m, 0m)]));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    public void Rejects_a_non_positive_quantity(decimal quantity, decimal unitCost)
    {
        Assert.NotNull(PurchaseReceiveIntake.Validate([(quantity, unitCost)]));
    }

    [Fact]
    public void Rejects_a_negative_price()
    {
        Assert.NotNull(PurchaseReceiveIntake.Validate([(5m, -1m)]));
    }
}
