using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// حساب من شجرة الحسابات — تستند إليه القيود المحاسبية وتقسيم الأصول والخصوم والإيرادات والمصروفات.
/// </summary>
public class Account : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public AccountType AccountType { get; private set; }
    public Guid? ParentId { get; private set; }
    public Account? Parent { get; private set; }
    public bool IsSystem { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<Account> Children { get; private set; } = [];

    protected Account()
    {
    }

    private Account(string code, string name, AccountType accountType, Guid? parentId, bool isSystem)
    {
        Code = code;
        Name = name;
        AccountType = accountType;
        ParentId = parentId;
        IsSystem = isSystem;
    }

    public static Account Create(string code, string name, AccountType accountType, Guid? parentId = null, bool isSystem = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Account(code.Trim(), name.Trim(), accountType, parentId, isSystem);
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
}