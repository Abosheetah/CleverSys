using CleverSys.Domain.Rules;

namespace CleverSys.Domain.Tests;

/// <summary>حد مصروف الكاشير: ٥٠٠ جنيه للسجل الواحد (قرار الخطة ٢٩/١٢).</summary>
public sealed class ExpenseLimitRulesTests
{
    [Theory]
    [InlineData(0.01)]
    [InlineData(100)]
    [InlineData(499.99)]
    [InlineData(500)]
    public void AtOrBelowLimit_IsAllowed(decimal amount)
    {
        Assert.False(ExpenseLimitRules.IsOverCashierLimit(amount));
    }

    [Theory]
    [InlineData(500.01)]
    [InlineData(600)]
    [InlineData(5000)]
    public void AboveLimit_IsRejected(decimal amount)
    {
        Assert.True(ExpenseLimitRules.IsOverCashierLimit(amount));
    }

    [Fact]
    public void LimitMessage_StatesTheLimitAndTheAmount()
    {
        var message = ExpenseLimitRules.CashierLimitMessage(700m);

        Assert.Contains("500", message);
        Assert.Contains("700", message);
    }
}
