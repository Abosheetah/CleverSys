using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// العميل — يتبع منطقة/خط، وله عملة مفضلة ورصيد مديونية وحد أقصى للائتمان.
/// </summary>
public class Customer : Party
{
    public CustomerType CustomerType { get; private set; } = CustomerType.Retail;

    public ICollection<CustomerPayment> Payments { get; private set; } = [];

    protected Customer()
    {
    }

    private Customer(
        CustomerType customerType,
        string code,
        string companyName,
        string name,
        string? cardNumber,
        ContactInfo contact,
        decimal openingBalance,
        decimal creditLimit,
        Guid? currencyId,
        Guid? areaId)
        : base(code, companyName, name, cardNumber, contact, openingBalance, creditLimit, currencyId, areaId)
    {
        CustomerType = customerType;
    }

    public static Customer Create(
        CustomerType customerType,
        string code,
        string companyName,
        string name,
        string? cardNumber = null,
        ContactInfo? contact = null,
        decimal openingBalance = 0,
        decimal creditLimit = 0,
        Guid? currencyId = null,
        Guid? areaId = null)
    {
        return new Customer(
            customerType,
            code,
            companyName,
            name,
            cardNumber,
            contact ?? new ContactInfo(null, null, null, null),
            openingBalance,
            creditLimit,
            currencyId,
            areaId);
    }

    public void ChangeType(CustomerType customerType)
    {
        CustomerType = customerType;
        Touch();
    }

    public void Edit(
        CustomerType customerType,
        string code,
        string companyName,
        string name,
        string? cardNumber,
        ContactInfo contact,
        decimal creditLimit,
        Guid? currencyId,
        Guid? areaId)
    {
        CustomerType = customerType;
        Code = code;
        UpdateProfile(companyName, name, cardNumber, contact);
        SetCreditLimit(creditLimit);
        SetCurrency(currencyId);
        SetArea(areaId);
        Touch();
    }
}