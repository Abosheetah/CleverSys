using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// المورد — المورّد الافتراضي للأصناف، يتبع منطقة/خط، وله عملة مفضلة ورصيد مديونية وحد أقصى للائتمان.
/// </summary>
public class Supplier : Party
{
    public SupplierType SupplierType { get; private set; } = SupplierType.Local;

    public ICollection<SupplierPayment> Payments { get; private set; } = [];

    protected Supplier()
    {
    }

    private Supplier(
        SupplierType supplierType,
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
        SupplierType = supplierType;
    }

    public static Supplier Create(
        SupplierType supplierType,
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
        return new Supplier(
            supplierType,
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

    public void ChangeType(SupplierType supplierType)
    {
        SupplierType = supplierType;
        Touch();
    }
}