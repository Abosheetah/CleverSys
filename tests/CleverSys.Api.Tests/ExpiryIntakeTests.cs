using CleverSys.Api.Endpoints;

namespace CleverSys.Api.Tests;

/// <summary>
/// الصلاحية: الشاشة والسيرفر بيحسبوا نفس الحالة (منتهي / قرب ينتهي / سليم)
/// من نفس التاريخ، والتواريخ الغلط بتترفض قبل الحفظ.
/// </summary>
public sealed class ExpiryIntakeTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Theory]
    [InlineData(null, 30)]
    [InlineData(0, 30)]
    [InlineData(-5, 30)]
    [InlineData(7, 7)]
    [InlineData(5000, ExpiryIntake.MaxWindowDays)]
    public void Window_is_normalised(int? days, int expected)
    {
        Assert.Equal(expected, ExpiryIntake.NormalizeWindow(days));
    }

    [Theory]
    [InlineData(2026, 12, 25, -5, "expired")]
    [InlineData(2026, 12, 30, 0, "soon")]
    [InlineData(2027, 1, 10, 11, "soon")]
    [InlineData(2027, 6, 1, 153, "ok")]
    public void Status_follows_the_days_left(int y, int m, int d, int daysLeft, string status)
    {
        var expiry = new DateOnly(y, m, d);
        Assert.Equal(daysLeft, ExpiryIntake.DaysLeft(expiry, Today));
        Assert.Equal(status, ExpiryIntake.Status(expiry, Today, 30));
    }

    [Fact]
    public void No_expiry_date_means_no_status()
    {
        Assert.Equal("none", ExpiryIntake.Status(null, Today, 30));
        Assert.Equal(int.MaxValue, ExpiryIntake.DaysLeft(null, Today));
    }

    [Fact]
    public void Expiry_before_production_is_rejected()
    {
        Assert.NotNull(ExpiryIntake.Validate(
            new DateOnly(2026, 12, 20),
            new DateOnly(2026, 12, 10),
            Today));
    }

    [Fact]
    public void Ancient_expiry_date_is_rejected()
    {
        Assert.NotNull(ExpiryIntake.Validate(null, new DateOnly(2015, 1, 1), Today));
    }

    [Fact]
    public void Accepts_a_normal_pair_of_dates()
    {
        Assert.Null(ExpiryIntake.Validate(
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 6, 1),
            Today));
        Assert.Null(ExpiryIntake.Validate(null, null, Today));
    }
}
