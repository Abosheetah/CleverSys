using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class BranchTests
{
    [Fact]
    public void Create_ValidBranch_AssignsCompany()
    {
        var companyId = Guid.NewGuid();
        var branch = Branch.Create("CAIRO", "فرع القاهرة", companyId);

        Assert.Equal("CAIRO", branch.Code);
        Assert.Equal("فرع القاهرة", branch.Name);
        Assert.Equal(companyId, branch.CompanyProfileId);
        Assert.True(branch.IsActive);
    }

    [Fact]
    public void Create_EmptyCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => Branch.Create("  ", "فرع القاهرة", Guid.NewGuid()));
    }

    [Fact]
    public void Create_EmptyCompanyProfileId_Throws()
    {
        Assert.Throws<ArgumentException>(() => Branch.Create("CAIRO", "فرع القاهرة", Guid.Empty));
    }

    [Fact]
    public void Create_OverlongCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => Branch.Create(new string('X', Branch.CodeMaxLength + 1), "فرع", Guid.NewGuid()));
    }

    [Fact]
    public void SetHeaderOverride_UpsertsAndResolves()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        branch.SetHeaderOverride("ar", "فرع القاهرة الرئيسي");
        branch.SetHeaderOverride("ar", "فرع القاهرة — الروضة");

        Assert.Single(branch.HeaderOverrides);
        Assert.Equal("فرع القاهرة — الروضة", branch.ResolveHeaderOverride("ar"));
    }

    [Fact]
    public void RemoveFooterOverride_RemovesEntry()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());
        branch.SetFooterOverride("ar", "شكراً لزيارتكم");

        branch.RemoveFooterOverride("ar");

        Assert.Empty(branch.FooterOverrides);
        Assert.Equal(string.Empty, branch.ResolveFooterOverride());
    }

    [Fact]
    public void SetTax_OptionalFields_AreStoredNormalized()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        branch.SetTax("987-654-321", "الشركة رقم 12345");

        Assert.Equal("987-654-321", branch.TaxRegistrationNumber);
        Assert.Equal("الشركة رقم 12345", branch.CommercialRegistrationNo);
    }

    [Fact]
    public void SetActive_TogglesFlag()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        branch.SetActive(false);

        Assert.False(branch.IsActive);
    }

    [Fact]
    public void SetAddress_Valid_SetsOwnedAddress()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        branch.SetAddress(Address.Create("القاهرة", "مصر", line1: "شارع التسعين"));

        Assert.NotNull(branch.Address);
        Assert.Equal("شارع التسعين", branch.Address!.Line1);
    }

    [Fact]
    public void SetContact_NullAllowed()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        branch.SetContact(null);

        Assert.Null(branch.Contact);
    }

    [Fact]
    public void LayoutVersion_LayoutMutation_BumpsVersion()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());
        var initial = branch.LayoutVersion;

        branch.SetTax("12345");

        Assert.Equal(initial + 1, branch.LayoutVersion);
    }

    [Fact]
    public void ReplaceHeaderOverrides_ReplacesAllExistingOverrides()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());
        branch.SetHeaderOverride("ar", "ترويسة قديمة");
        branch.ReplaceHeaderOverrides([("ar", "ترويسة جديدة"), ("en", "New Header")]);

        Assert.Equal("ترويسة جديدة", branch.ResolveHeaderOverride("ar"));
        Assert.Equal("New Header", branch.ResolveHeaderOverride("en"));
        Assert.Equal(2, branch.HeaderOverrides.Count);
    }

    [Fact]
    public void ReplaceFooterOverrides_Null_Throws()
    {
        var branch = Branch.Create("CAIRO", "فرع القاهرة", Guid.NewGuid());

        Assert.Throws<ArgumentNullException>(() => branch.ReplaceFooterOverrides(null!));
    }
}