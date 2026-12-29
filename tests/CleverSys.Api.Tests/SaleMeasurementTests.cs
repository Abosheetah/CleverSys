using CleverSys.Api.Endpoints;

namespace CleverSys.Api.Tests;

/// <summary>
/// نوع القياس في شاشة البيع: الكاشير لازم يعرف يكتب وزن (كجم) أو طول (متر) أو عدد،
/// والكمية بتتقرّب بنفس القاعدة اللي في السيرفر قبل الحفظ في الفاتورة.
/// </summary>
public sealed class SaleMeasurementTests
{
    [Theory]
    [InlineData("كجم", false, SaleMeasurement.Weight)]
    [InlineData("كيلو", false, SaleMeasurement.Weight)]
    [InlineData("جرام", false, SaleMeasurement.Weight)]
    [InlineData("Kg", false, SaleMeasurement.Weight)]
    [InlineData("متر", false, SaleMeasurement.Length)]
    [InlineData("سم", false, SaleMeasurement.Length)]
    [InlineData("CM", false, SaleMeasurement.Length)]
    [InlineData("قطعة", false, SaleMeasurement.Count)]
    [InlineData("كرتونة", false, SaleMeasurement.Count)]
    [InlineData("", false, SaleMeasurement.Count)]
    [InlineData(null, false, SaleMeasurement.Count)]
    public void Kind_comes_from_the_unit_name(string? unitName, bool isWeighed, string expected)
    {
        Assert.Equal(expected, SaleMeasurement.Kind(unitName, isWeighed));
    }

    [Theory]
    [InlineData("قطعة")]
    [InlineData("")]
    [InlineData(null)]
    public void Weighed_item_is_weight_even_when_the_unit_name_is_a_piece(string? unitName)
    {
        Assert.Equal(SaleMeasurement.Weight, SaleMeasurement.Kind(unitName, isWeighed: true));
    }

    [Fact]
    public void Weight_keeps_grams_and_length_keeps_centimetres()
    {
        Assert.Equal(1.235m, SaleMeasurement.RoundQuantity(1.2345m, SaleMeasurement.Weight));
        Assert.Equal(2.35m, SaleMeasurement.RoundQuantity(2.345m, SaleMeasurement.Length));
        Assert.Equal(3m, SaleMeasurement.RoundQuantity(3.4m, SaleMeasurement.Count));
    }

    [Fact]
    public void Rounding_does_not_hide_a_quantity_that_is_too_small()
    {
        // ٠٫٠٠٠٤ كجم = أقل من جرام — السيرفر بيرفضها بعد التقريب.
        Assert.Equal(0m, SaleMeasurement.RoundQuantity(0.0004m, SaleMeasurement.Weight));
        Assert.Equal(0.001m, SaleMeasurement.RoundQuantity(0.0006m, SaleMeasurement.Weight));
    }

    [Fact]
    public void Labels_are_the_ones_the_cashier_sees()
    {
        Assert.Equal("كجم", SaleMeasurement.Label(SaleMeasurement.Weight));
        Assert.Equal("متر", SaleMeasurement.Label(SaleMeasurement.Length));
        Assert.Equal("قطعة", SaleMeasurement.Label(SaleMeasurement.Count));
    }
}
