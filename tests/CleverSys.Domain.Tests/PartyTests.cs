using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

public sealed class CustomerTests
{
    [Fact]
    public void Create_SetsDefaults()
    {
        var customer = Customer.Create(CustomerType.Retail, "CUS-001", "شركة النور", "أحمد");

        Assert.Equal("CUS-001", customer.Code);
        Assert.Equal("شركة النور", customer.CompanyName);
        Assert.Equal("أحمد", customer.Name);
        Assert.Equal(CustomerType.Retail, customer.CustomerType);
        Assert.True(customer.IsActive);
        Assert.Equal(0m, customer.OpeningBalance);
        Assert.Equal(0m, customer.CreditLimit);
        Assert.Equal(0m, customer.CurrentBalance);
    }

    [Fact]
    public void ChangeType_UpdatesCustomerType()
    {
        var customer = Customer.Create(CustomerType.Retail, "CUS-001", "شركة", "أحمد");
        customer.ChangeType(CustomerType.Wholesale);
        Assert.Equal(CustomerType.Wholesale, customer.CustomerType);
    }

    [Fact]
    public void Edit_UpdatesProfileAndCredit()
    {
        var customer = Customer.Create(CustomerType.Retail, "CUS-001", "شركة", "أحمد");
        var contact = new ContactInfo("شارع النصر", "الجيزة", "02", "01000000000");

        customer.Edit(CustomerType.Company, "CUS-009", "شركة حديثة", "محمود", null, contact, 5000m, null, null);

        Assert.Equal(CustomerType.Company, customer.CustomerType);
        Assert.Equal("CUS-009", customer.Code);
        Assert.Equal("شركة حديثة", customer.CompanyName);
        Assert.Equal("محمود", customer.Name);
        Assert.Equal(5000m, customer.CreditLimit);
        Assert.Equal(contact, customer.Contact);
    }
}

public sealed class SupplierTests
{
    [Fact]
    public void Create_SetsDefaults()
    {
        var supplier = Supplier.Create(SupplierType.Local, "SUP-001", "الهدى التجارية", "مؤسسة الهدى");

        Assert.Equal("SUP-001", supplier.Code);
        Assert.Equal(SupplierType.Local, supplier.SupplierType);
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public void ChangeType_UpdatesSupplierType()
    {
        var supplier = Supplier.Create(SupplierType.Local, "SUP-001", "شركة", "مورد");
        supplier.ChangeType(SupplierType.Importer);
        Assert.Equal(SupplierType.Importer, supplier.SupplierType);
    }
}

public sealed class PartyBaseTests
{
    private static Customer AnyCustomer(decimal creditLimit = 0m) =>
        Customer.Create(CustomerType.Retail, "CUS-001", "شركة", "أحمد", creditLimit: creditLimit);

    [Fact]
    public void SetCreditLimit_Negative_ShouldThrow()
    {
        var customer = AnyCustomer();
        Assert.Throws<ArgumentOutOfRangeException>(() => customer.SetCreditLimit(-1m));
    }

    [Fact]
    public void SetCreditLimit_UpdatesLimit()
    {
        var customer = AnyCustomer(100m);
        customer.SetCreditLimit(250m);
        Assert.Equal(250m, customer.CreditLimit);
    }

    [Fact]
    public void UpdateProfile_WithBlankName_ShouldThrow()
    {
        var customer = AnyCustomer();
        Assert.Throws<ArgumentException>(() =>
            customer.UpdateProfile("شركة", " ", null, new ContactInfo(null, null, null, null)));
    }

    [Fact]
    public void UpdateProfile_UpdatesNameAndContact()
    {
        var customer = AnyCustomer();
        var contact = new ContactInfo("شارع العروبة", "المعادي", "02", "01111111111");

        customer.UpdateProfile("شركة النور", "سارة", "1234", contact);

        Assert.Equal("شركة النور", customer.CompanyName);
        Assert.Equal("سارة", customer.Name);
        Assert.Equal("1234", customer.CardNumber);
        Assert.Equal(contact, customer.Contact);
        Assert.NotNull(customer.ModifiedAt);
    }

    [Fact]
    public void UpdateBalance_AccumulatesCurrentBalance()
    {
        var customer = Customer.Create(CustomerType.Retail, "CUS-001", "شركة", "أحمد");

        customer.UpdateBalance(100m);
        customer.UpdateBalance(-40m);
        customer.UpdateBalance(-60m);

        Assert.Equal(0m, customer.CurrentBalance);
    }

    [Fact]
    public void SetActive_And_SetOpeningBalance_UpdateState()
    {
        var customer = AnyCustomer();
        customer.SetActive(false);
        Assert.False(customer.IsActive);

        customer.SetOpeningBalance(500m);
        Assert.Equal(500m, customer.OpeningBalance);
    }

    [Fact]
    public void SetCurrency_And_SetArea_UpdateState()
    {
        var customer = AnyCustomer();
        var currencyId = Guid.NewGuid();
        var areaId = Guid.NewGuid();

        customer.SetCurrency(currencyId);
        customer.SetArea(areaId);

        Assert.Equal(currencyId, customer.CurrencyId);
        Assert.Equal(areaId, customer.AreaId);
    }

    [Fact]
    public void SoftDelete_MarksDeleted()
    {
        var customer = AnyCustomer();
        customer.SoftDelete("admin");

        Assert.True(customer.IsDeleted);
        Assert.NotNull(customer.ModifiedBy);
    }
}