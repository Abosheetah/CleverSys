using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// مستخدم النظام — يدير الورديات ويستخدم الجهاز (كاشير/مدير/أدمن).
/// </summary>
public class User : AuditableEntity
{
    public string Username { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? PasswordHash { get; private set; }
    public UserRole Role { get; private set; } = UserRole.Cashier;

    /// <summary>مصفوفة صلاحيات دقيقة — SystemPermission.None تعني اتباع شاشات الدور الافتراضية.</summary>
    public long PermissionFlags { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<CashierShift> Shifts { get; private set; } = [];

    protected User()
    {
    }

    private User(string username, string displayName, string? passwordHash, UserRole role)
    {
        Username = username;
        DisplayName = displayName;
        PasswordHash = passwordHash;
        Role = role;
    }

    public static User Create(string username, string displayName, string? passwordHash, UserRole role = UserRole.Cashier, SystemPermission permissionFlags = SystemPermission.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        var user = new User(username, displayName, passwordHash, role);
        user.PermissionFlags = (long)permissionFlags;
        return user;
    }

    /// <summary>تحديث الصلاحيات الدقيقة لكل مستخدم (مثل Groups في Odoo / Security Roles في D365).</summary>
    public void UpdatePermissions(SystemPermission permissionFlags)
    {
        PermissionFlags = (long)permissionFlags;
        Touch();
    }

    public void UpdateDisplayName(string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        DisplayName = displayName;
        Touch();
    }

    public void SetPasswordHash(string? passwordHash)
    {
        PasswordHash = passwordHash;
        Touch();
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }
}