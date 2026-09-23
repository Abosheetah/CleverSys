using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class LicenseTests
{
    [Fact]
    public void Create_GeneratesUniqueRequestCode_OfExpectedLength()
    {
        var license = License.Create();

        Assert.False(string.IsNullOrWhiteSpace(license.RequestCode));
        Assert.True(license.RequestCode.Length <= License.RequestCodeMaxLength);
        Assert.Equal("perpetual", license.LicenseType);
        Assert.False(license.IsActive);
    }

    [Fact]
    public void Create_DifferentInstances_HaveDifferentRequestCodes()
    {
        var a = License.Create();
        var b = License.Create();

        Assert.NotEqual(a.RequestCode, b.RequestCode);
    }

    [Fact]
    public void Activate_SetsCompanySerialActivatedAt_AndMakesActive()
    {
        var license = License.Create();
        license.Activate("مؤسسة الهدى", "CSL-0001", "<activation>");

        Assert.Equal("مؤسسة الهدى", license.CompanyName);
        Assert.Equal("CSL-0001", license.LicenseSerial);
        Assert.Equal("<activation>", license.ActivationCode);
        Assert.NotNull(license.ActivatedAt);
        Assert.True(license.IsActive);
    }

    [Fact]
    public void SoftDelete_DeactivatesLicense()
    {
        var license = License.Create();
        license.Activate("مؤسسة الهدى", "CSL-0001", "<activation>");
        license.SoftDelete("admin");

        Assert.True(license.IsDeleted);
        Assert.False(license.IsActive);
    }
}