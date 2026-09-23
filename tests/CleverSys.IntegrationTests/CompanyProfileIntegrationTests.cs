using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class CompanyProfileIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task GetCompanyProfile_LoadsSeededProfileAndBranch()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetCompanyProfileQuery());

        Assert.True(result.IsSuccess, result.Error);
        var bundle = result.Value!;
        Assert.NotNull(bundle.Profile);
        Assert.NotEmpty(bundle.Branches);
        Assert.Contains(bundle.Branches, b => b.Code == "MAIN");
    }

    [Fact]
    public async Task UpdateCompanyProfile_WithBothLogos_SavesAndReloads()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var standardLogo = new ImageAssetDto(
            new byte[] { 1, 2, 3, 4 }, "logo.png", "image/png", 200, 100, HasAlpha: false);
        var thermalLogo = new ImageAssetDto(
            new byte[] { 9, 8, 7, 6 }, "thermal.png", "image/bmp", 384, 64, HasAlpha: true);

        var command = new UpdateCompanyProfileCommand(
            PrimaryLanguage: "ar",
            Names: [new LocalizedTextDto("ar", "شركة الاختبار")],
            LegalFooters: [],
            ReturnPolicies: [],
            TaxRegistrationNumber: "123456789",
            CommercialRegistrationNo: null,
            TaxAuthorityIssueDate: null,
            EInvoiceEnabled: true,
            EInvoiceInternalCode: null,
            Contact: new ContactInfoDto("مصر", "القاهرة", "01000000000", null),
            Address: new AddressDto("شارع 1", null, "القاهرة", null, null, "مصر"),
            StandardLogo: standardLogo,
            ThermalLogo: thermalLogo,
            PrintDefaults: new PrintConfigurationDto(
                PrintTrigger.PromptBeforePrint,
                ReceiptTemplateType.Thermal80,
                1));

        var save = await sender.Send(command);
        Assert.True(save.IsSuccess, save.Error);

        var reload = await sender.Send(new GetCompanyProfileQuery());
        Assert.True(reload.IsSuccess, reload.Error);
        var profile = reload.Value!.Profile;
        Assert.Equal("شركة الاختبار", profile.Names.Single(n => n.Language == "ar").Text);
        Assert.Equal("123456789", profile.TaxRegistrationNumber);
        Assert.NotNull(profile.StandardLogo);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, profile.StandardLogo!.Content);
        Assert.NotNull(profile.ThermalLogo);
        Assert.Equal("image/bmp", profile.ThermalLogo!.ContentType);
    }
}
