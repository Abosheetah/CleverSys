using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// تكلفة الصنف وهامشه مقصورة على الأدمن/المالك — الكاشير والمشاهد والمدير
/// ما يشوفوهاش افتراضيًا، وتقدر تمنحها لمستخدم بعينه صريحًا.
/// </summary>
public sealed class ItemCostPermissionTests
{
    [Fact]
    public void Admin_SeesItemCost()
    {
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Admin, 0, SystemPermission.ViewItemCost));
    }

    [Fact]
    public void Cashier_DoesNotSeeItemCost()
    {
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.ViewItemCost));
    }

    [Fact]
    public void Viewer_DoesNotSeeItemCost()
    {
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Viewer, 0, SystemPermission.ViewItemCost));
    }

    [Fact]
    public void Manager_DoesNotSeeItemCostByDefault()
    {
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Manager, 0, SystemPermission.ViewItemCost));
    }

    [Fact]
    public void ExplicitGrant_GivesItemCostToCashier()
    {
        var flags = (long)(SystemPermission.QuickSale | SystemPermission.ViewItemCost);

        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Cashier, flags, SystemPermission.ViewItemCost));
    }

    [Fact]
    public void Cashier_StillKeepsTheRestOfThePermissions()
    {
        var permissions = SystemPermissionPolicy.BasePermissions(UserRole.Cashier);

        Assert.True(permissions.HasFlag(SystemPermission.Items));
        Assert.True(permissions.HasFlag(SystemPermission.QuickSale));
        Assert.False(permissions.HasFlag(SystemPermission.ViewItemCost));
    }
}
