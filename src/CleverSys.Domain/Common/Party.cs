using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Common;

/// <summary>
/// الأساس المشترك بين العميل والمورد — يحمل بيانات التواصل والرصيد الافتتاحي والحد الأقصى للمديونية.
/// </summary>
public abstract class Party : AuditableEntity
{
    public string Code { get; protected set; } = string.Empty;
    public string CompanyName { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? CardNumber { get; private set; }
    public ContactInfo Contact { get; private set; } = new(null, null, null, null);
    public decimal OpeningBalance { get; private set; }
    public decimal CreditLimit { get; private set; }
    public Guid? CurrencyId { get; private set; }
    public Currency? Currency { get; private set; }
    public Guid? AreaId { get; private set; }
    public Area? Area { get; private set; }
    public bool IsActive { get; private set; } = true;
    /// <summary>
    /// رصيد تمهيدي قديم — لا يُستخدم في المعالجة، الأرصدة تُشتق من القيود المحاسبية.
    /// </summary>
    [Obsolete("لا تُستخدم — انظر UpdateBalance/Comment على الفئة. رصيد الشريك يُشتق من القيود المحاسبية (JournalEntry).")]
    public decimal CurrentBalance { get; private set; }


    protected Party()
    {
    }

    protected Party(
        string code,
        string companyName,
        string name,
        string? cardNumber,
        ContactInfo contact,
        decimal openingBalance,
        decimal creditLimit,
        Guid? currencyId,
        Guid? areaId)
    {
        Code = code;
        CompanyName = companyName;
        Name = name;
        CardNumber = cardNumber;
        Contact = contact;
        OpeningBalance = openingBalance;
        CreditLimit = creditLimit;
        CurrencyId = currencyId;
        AreaId = areaId;
    }

    public void UpdateProfile(string companyName, string name, string? cardNumber, ContactInfo contact)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        CompanyName = companyName;
        Name = name;
        CardNumber = cardNumber;
        Contact = contact;
        Touch();
    }

    public void SetCreditLimit(decimal creditLimit)
    {
        if (creditLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(creditLimit), "الحد الأقصى للمديونية لا يمكن أن يكون سالباً.");
        }

        CreditLimit = creditLimit;
        Touch();
    }

    public void SetCurrency(Guid? currencyId)
    {
        CurrencyId = currencyId;
        Touch();
    }

    public void SetArea(Guid? areaId)
    {
        AreaId = areaId;
        Touch();
    }

    public void SetOpeningBalance(decimal openingBalance)
    {
        OpeningBalance = openingBalance;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }

    [Obsolete("لا تُستخدم في المعالجة — أرصدة العملاء/الموردين تُشتق من القيود المحاسبية (JournalEntry) ولا تُخزَّن على الشريك. محفوظ للنموذج التاريخي فقط.")]
    public void UpdateBalance(decimal amount)
    {
        CurrentBalance += amount;
        Touch();
    }
}