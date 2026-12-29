using CleverSys.Api.Endpoints;

namespace CleverSys.Api.Tests;

/// <summary>
/// مستند التالف: السبب إلزامي ومقروء — «تلف» لوحدها مش سبب، والتالف من غير سبب
/// بيدفن الخسارة في المخزن من غير ما حد يعرف إيه حصل.
/// </summary>
public sealed class DamageIntakeTests
{
    [Theory]
    [InlineData("كسر في المخزن")]
    [InlineData("  انتهاء صلاحية  ")]
    [InlineData("بلل من المطر")]
    public void Accepts_a_clear_reason(string reason)
    {
        Assert.True(DamageIntake.IsReasonAcceptable(reason));
        Assert.Equal(reason.Trim(), DamageIntake.NormalizeReason(reason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("تلف")]
    [InlineData("كسر")]
    public void Rejects_a_missing_or_too_short_reason(string? reason)
    {
        Assert.False(DamageIntake.IsReasonAcceptable(reason));
    }
}
