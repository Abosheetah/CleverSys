using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// توكنات الأجهزة: كل جهاز توكن واحد، والتوكن القصير أو الفاضي مش توكن،
/// والجهاز بيتوقف لما يخرج من الحساب.
/// </summary>
public sealed class DeviceTokenTests
{
    private const string ValidToken = "fcm-token-0123456789abcdefghijklmnopqrstuvwxyz";

    [Fact]
    public void A_device_token_is_registered_for_the_user()
    {
        var userId = Guid.NewGuid();
        var token = DeviceToken.Create(userId, $"  {ValidToken}  ", "Android");

        Assert.Equal(userId, token.UserId);
        Assert.Equal(ValidToken, token.Token);
        Assert.Equal("android", token.Platform);
        Assert.True(token.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short")]
    public void An_invalid_token_is_refused(string? value)
    {
        Assert.ThrowsAny<ArgumentException>(() => DeviceToken.Create(Guid.NewGuid(), value!, "android"));
    }

    [Fact]
    public void A_token_without_a_user_is_refused()
    {
        Assert.Throws<ArgumentException>(() => DeviceToken.Create(Guid.Empty, ValidToken, "android"));
    }

    [Fact]
    public void Unknown_platform_falls_back_to_android()
    {
        Assert.Equal("android", DeviceToken.NormalizePlatform("symbian"));
        Assert.Equal("ios", DeviceToken.NormalizePlatform(" iOS "));
    }

    [Fact]
    public void Deactivating_a_device_stops_it_receiving_push()
    {
        var token = DeviceToken.Create(Guid.NewGuid(), ValidToken, "android");

        token.Deactivate();

        Assert.False(token.IsActive);
    }
}
