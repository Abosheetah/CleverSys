using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class CompanyProfileTests
{
    [Fact]
    public void Create_DefaultProfile_HasArabicPrimaryAndInitialLayout()
    {
        var profile = CompanyProfile.Create();

        Assert.Equal("ar", profile.PrimaryLanguage);
        Assert.Equal(1, profile.LayoutVersion);
        Assert.Contains("ar", profile.EnabledLanguages);
        Assert.Equal("image/png", profile.StandardLogo.ContentType);
        Assert.True(profile.StandardLogo.IsEmpty);
    }

    [Fact]
    public void SetName_AddsTranslation_AndResolvesWithCountryFallback()
    {
        var profile = CompanyProfile.Create();
        profile.SetName("ar", "شركة النور") ;
        profile.SetName("en", "Al-Noor Co.");

        Assert.Equal("شركة النور", profile.ResolveName("ar"));
        Assert.Equal("Al-Noor Co.", profile.ResolveName("en"));
        Assert.Equal("شركة النور", profile.ResolveName("fr"));
        Assert.Equal(2, profile.Names.Count);
    }

    [Fact]
    public void SetName_UpdatesExistingLanguage_InPlace()
    {
        var profile = CompanyProfile.Create();
        profile.SetName("ar", "شركة النور");

        profile.SetName("ar", "شركة البدر");

        Assert.Single(profile.Names);
        Assert.Equal("شركة البدر", profile.ResolveName("ar"));
    }

    [Fact]
    public void SetName_EmptyText_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<ArgumentException>(() => profile.SetName("ar", "   "));
    }

    [Theory]
    [InlineData("123-456-789", "123456789")]
    [InlineData("vat 123456789 ", "VAT123456789")]
    public void SetTax_NormalizesNumber_ToUppercaseAlphanumeric(string raw, string expected)
    {
        var profile = CompanyProfile.Create();

        profile.SetTax(raw);

        Assert.Equal(expected, profile.TaxRegistrationNumber);
        Assert.True(profile.EInvoiceEnabled);
    }

    [Fact]
    public void SetTax_EmptyNumber_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<ArgumentException>(() => profile.SetTax("  ", eInvoiceEnabled: true));
    }

    [Fact]
    public void SetTax_ShortNumber_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<ArgumentException>(() => profile.SetTax("12345"));
    }

    [Fact]
    public void SetTax_FutureIssueDate_Throws()
    {
        var profile = CompanyProfile.Create();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        Assert.Throws<ArgumentException>(() => profile.SetTax("123456789", taxAuthorityIssueDate: tomorrow));
    }

    [Fact]
    public void SetEnabledLanguages_WithoutPrimary_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<InvalidOperationException>(() => profile.SetEnabledLanguages(["en", "fr"]));
    }

    [Fact]
    public void SetEnabledLanguages_ReplacesSet_IncludingPrimary()
    {
        var profile = CompanyProfile.Create();
        profile.SetEnabledLanguages(["ar", "en"]);

        Assert.Equal(["ar", "en"], profile.EnabledLanguages);
        Assert.DoesNotContain("fr", profile.EnabledLanguages);
    }

    [Fact]
    public void SetAddress_NullCity_Throws()
    {
        var profile = CompanyProfile.Create();
        var invalid = () => profile.SetAddress(Address.Create("", "مصر"));

        Assert.Throws<ArgumentException>(invalid);
    }

    [Fact]
    public void SetAddress_Valid_SetsOwnedAddress()
    {
        var profile = CompanyProfile.Create();
        var expected = Address.Create("القاهرة", "مصر", line1: "شارع التسعين", governorate: "القاهرة");

        profile.SetAddress(expected);

        Assert.NotNull(profile.Address);
        Assert.Equal("شارع التسعين", profile.Address!.Line1);
        Assert.Equal("القاهرة", profile.Address.City);
    }

    [Fact]
    public void SetStandardLogo_EmptyContent_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<ArgumentException>(() => profile.SetStandardLogo(ImageAsset.Create([], "logo.png", "image/png", 100, 100, false)));
    }

    [Fact]
    public void SetStandardLogo_TooLarge_Throws()
    {
        var profile = CompanyProfile.Create();
        var oversized = new byte[ImageAsset.MaxSizeBytes + 1];

        Assert.Throws<ArgumentException>(() => profile.SetStandardLogo(ImageAsset.Create(oversized, "logo.png", "image/png", 100, 100, false)));
    }

    [Fact]
    public void SetPrintDefaults_InvalidCopies_Throws()
    {
        var profile = CompanyProfile.Create();

        Assert.Throws<ArgumentException>(() => profile.SetPrintDefaults(PrintConfiguration.Create(PrintTrigger.PromptBeforePrint, ReceiptTemplateType.Thermal80, 0)));
    }

    [Fact]
    public void SetPrintDefaults_Valid_UpdatesDefaults()
    {
        var profile = CompanyProfile.Create();

        profile.SetPrintDefaults(PrintConfiguration.Create(PrintTrigger.AutoPrint, ReceiptTemplateType.Thermal58, 2));

        Assert.Equal(PrintTrigger.AutoPrint, profile.PrintDefaults.DefaultPrintTrigger);
        Assert.Equal(2, profile.PrintDefaults.DefaultCopies);
    }

    [Fact]
    public void LayoutChange_BumpsVersion_AndRaisesDomainEvent()
    {
        var profile = CompanyProfile.Create();

        profile.SetName("ar", "التغيير الأول");
        var versionAfterChange = profile.LayoutVersion;

        Assert.Equal(2, versionAfterChange);
        Assert.Contains(profile.DomainEvents, e => e is CompanyProfileChangedDomainEvent changed && changed.ProfileId == profile.Id && changed.LayoutVersion == 2);
    }

    [Fact]
    public void RemoveReturnPolicy_RemovesOnlyRequestedLanguage()
    {
        var profile = CompanyProfile.Create();
        profile.SetReturnPolicy("ar", "الاستبدال خلال 14 يوماً");

        profile.RemoveReturnPolicy("ar");

        Assert.Empty(profile.ReturnPolicies);
        Assert.Equal(string.Empty, profile.ResolveReturnPolicy());
    }

    [Fact]
    public void ResolveLegalFooter_PrefersPrimaryWhenFallback()
    {
        var profile = CompanyProfile.Create();
        profile.SetLegalFooter("ar", "فاتورة إلكترونية صادرة وفقاً للقانون");
        profile.SetLegalFooter("en", "E-invoice issued per law");

        Assert.Equal("فاتورة إلكترونية صادرة وفقاً للقانون", profile.ResolveLegalFooter("fr"));
    }

    [Fact]
    public void ReplaceNames_ReplacesAllAndSyncsLanguages()
    {
        var profile = CompanyProfile.Create();
        profile.SetName("ar", "الشركة القديمة");

        profile.ReplaceNames([("ar", "شركة مصر للتجارة"), ("en", "Misr Trading Co.")]);

        Assert.Equal(2, profile.Names.Count);
        Assert.Equal("شركة مصر للتجارة", profile.ResolveName("ar"));
        Assert.Contains("en", profile.EnabledLanguages);
    }

    [Fact]
    public void ReplaceReturnPolicies_Empty_ClearsAll()
    {
        var profile = CompanyProfile.Create();
        profile.SetReturnPolicy("ar", "الاستبدال خلال 14 يوماً");

        profile.ReplaceReturnPolicies([]);

        Assert.Empty(profile.ReturnPolicies);
    }
}