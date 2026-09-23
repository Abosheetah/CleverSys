using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// نوع المصروف (إيجار، كهرباء، مرتبات، صيانة...).
/// </summary>
public class ExpenseType : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public Guid? AccountId { get; private set; }
    public Account? Account { get; private set; }

    protected ExpenseType()
    {
    }

    private ExpenseType(string name)
    {
        Name = name;
    }

    public static ExpenseType Create(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new ExpenseType(name.Trim());
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }

    public void SetAccount(Guid? accountId)
    {
        AccountId = accountId;
        Touch();
    }
}