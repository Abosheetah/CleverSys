using CleverSys.Application.Features.Notifications;

namespace CleverSys.Api.Tests;

/// <summary>
/// إرسال FCM بالطريقة الحديثة (HTTP v1): قراءة ملف حساب الخدمة، والـJWT claims،
/// وشكل رسالة الإشعار. أي غلط هنا معناه إشعارات مش بتوصل وحد مش عارف ليه.
/// </summary>
public sealed class FcmPayloadBuilderTests
{
    private const string ValidJson = """
        {
          "type": "service_account",
          "project_id": "cleversys-app",
          "client_email": "push@cleversys-app.iam.gserviceaccount.com",
          "private_key": "-----BEGIN PRIVATE KEY-----\nMIIB\n-----END PRIVATE KEY-----\n",
          "token_uri": "https://oauth2.googleapis.com/token"
        }
        """;

    [Fact]
    public void A_service_account_file_is_parsed()
    {
        var account = FcmPayloadBuilder.TryParseServiceAccount(ValidJson);

        Assert.NotNull(account);
        Assert.Equal("cleversys-app", account!.ProjectId);
        Assert.Equal("push@cleversys-app.iam.gserviceaccount.com", account.ClientEmail);
        Assert.Contains("BEGIN PRIVATE KEY", account.PrivateKeyPem);
        Assert.Contains("\n", account.PrivateKeyPem);
        Assert.Equal("https://oauth2.googleapis.com/token", account.TokenUri);
    }

    [Fact]
    public void A_missing_token_uri_falls_back_to_the_default()
    {
        var account = FcmPayloadBuilder.TryParseServiceAccount(
            """{"project_id":"p","client_email":"e@x","private_key":"k"}""");

        Assert.NotNull(account);
        Assert.Equal(FcmPayloadBuilder.DefaultTokenUri, account!.TokenUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("""{"project_id":"p"}""")]
    [InlineData("""{"project_id":"p","client_email":"e@x"}""")]
    public void A_broken_or_incomplete_file_is_refused(string? json)
    {
        Assert.Null(FcmPayloadBuilder.TryParseServiceAccount(json));
    }

    [Fact]
    public void The_jwt_claims_carry_scope_audience_and_expiry()
    {
        var account = FcmPayloadBuilder.TryParseServiceAccount(ValidJson)!;
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

        var claims = FcmPayloadBuilder.JwtClaims(account, now, TimeSpan.FromHours(1));

        Assert.Equal(account.ClientEmail, claims["iss"]);
        Assert.Equal(FcmPayloadBuilder.MessagingScope, claims["scope"]);
        Assert.Equal(account.TokenUri, claims["aud"]);
        Assert.Equal(1_800_000_000L, claims["iat"]);
        Assert.Equal(1_800_003_600L, claims["exp"]);
    }

    [Fact]
    public void The_send_endpoint_names_the_project()
    {
        var account = FcmPayloadBuilder.TryParseServiceAccount(ValidJson)!;

        Assert.Equal(
            "https://fcm.googleapis.com/v1/projects/cleversys-app/messages:send",
            FcmPayloadBuilder.SendEndpoint(account));
    }

    [Fact]
    public void The_message_carries_the_device_token_and_the_notification()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(
            FcmPayloadBuilder.Message("device-token", "عنوان", "نص"));

        // بنقرا الـJSON ونقارن القيم، مش النص الخام: السيريالايزر بيهرّب العربي \uXXXX.
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var message = document.RootElement.GetProperty("message");

        Assert.Equal("device-token", message.GetProperty("token").GetString());
        Assert.Equal("عنوان", message.GetProperty("notification").GetProperty("title").GetString());
        Assert.Equal("نص", message.GetProperty("notification").GetProperty("body").GetString());
    }

    [Fact]
    public void Base64_url_encoding_has_no_padding_and_no_plus_or_slash()
    {
        var encoded = FcmPayloadBuilder.Base64Url([0xFB, 0xFF, 0x3E, 0x01]);

        Assert.DoesNotContain("=", encoded);
        Assert.DoesNotContain("+", encoded);
        Assert.DoesNotContain("/", encoded);
    }
}
