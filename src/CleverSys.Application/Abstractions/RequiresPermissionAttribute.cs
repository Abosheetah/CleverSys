using CleverSys.Domain.Enums;

namespace CleverSys.Application.Abstractions;

/// <summary>
/// صلاحية صريحة لأمر كتابة، تُستعمل عندما لا تكفي صلاحية الوحدة الافتراضية
/// أو عندما يخدم الأمر أكثر من شاشة. أكثر من صلاحية تعني «أي واحدة منها تكفي».
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class RequiresPermissionAttribute : Attribute
{
    public RequiresPermissionAttribute(params SystemPermission[] permissions)
    {
        if (permissions is null || permissions.Length == 0)
        {
            throw new ArgumentException("لازم صلاحية واحدة على الأقل.", nameof(permissions));
        }

        Permissions = permissions;
    }

    public IReadOnlyList<SystemPermission> Permissions { get; }

    public bool IsSatisfiedBy(ICurrentUser user) => Permissions.Any(user.HasPermission);
}

/// <summary>
/// أمر لا يخضع لبوابة المستخدم: تسجيل الدخول وأوامر عامل الطباعة الداخلية فقط.
/// استعماله في أي أمر آخر يحتاج سبباً مكتوباً في تعليق الأمر نفسه.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class NoPermissionGateAttribute : Attribute
{
}
