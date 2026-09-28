using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// قواعد العملة وسعر الصرف — الأساس المنطقي لأي تحويل بين العملات في القيود.
/// </summary>
public sealed class CurrencyTests
{
    [Fact]
    public void Create_WithValidData_DefaultsToActiveRateOneAndTwoDecimals()
    {
        var currency = Currency.Create("USD", "دولار أمريكي", "$", isBase: false);

        Assert.Equal("USD", currency.Code);
        Assert.Equal(1m, currency.ExchangeRate);
        Assert.True(currency.IsActive);
        Assert.Equal(2, currency.DecimalPlaces);
        Assert.False(currency.IsBase);
    }

    [Fact]
    public void Create_WithBlankCodeOrName_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => Currency.Create(" ", "دولار", "$", false));
        Assert.Throws<ArgumentException>(() => Currency.Create("USD", " ", "$", false));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.0001)]
    public void SetExchangeRate_WithNonPositiveRate_ShouldThrow(decimal rate)
    {
        var currency = Currency.Create("EUR", "يورو", "€", false);

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => currency.SetExchangeRate(rate));
        Assert.Contains("أكبر من صفر", ex.Message);
        Assert.Equal(1m, currency.ExchangeRate);
    }

    [Fact]
    public void SetExchangeRate_WithPositiveRate_UpdatesRate()
    {
        var currency = Currency.Create("USD", "دولار أمريكي", "$", false);

        currency.SetExchangeRate(48.25m);

        Assert.Equal(48.25m, currency.ExchangeRate);
    }

    [Fact]
    public void SetAsBase_AlwaysForcesExchangeRateToOne()
    {
        var currency = Currency.Create("USD", "دولار أمريكي", "$", false);
        currency.SetExchangeRate(48.25m);

        currency.SetAsBase(true);

        Assert.True(currency.IsBase);
        Assert.Equal(1m, currency.ExchangeRate);
    }

    [Fact]
    public void SetActive_TogglesCurrencyAvailability()
    {
        var currency = Currency.Create("SAR", "ريال سعودي", "﷼", false);

        currency.SetActive(false);
        Assert.False(currency.IsActive);

        currency.SetActive(true);
        Assert.True(currency.IsActive);
    }

    [Fact]
    public void ExchangeRates_AreIndependentPerCurrency()
    {
        var dollar = Currency.Create("USD", "دولار أمريكي", "$", false);
        var euro = Currency.Create("EUR", "يورو", "€", false);

        dollar.SetExchangeRate(48m);
        euro.SetExchangeRate(52m);

        Assert.Equal(48m, dollar.ExchangeRate);
        Assert.Equal(52m, euro.ExchangeRate);
    }
}
