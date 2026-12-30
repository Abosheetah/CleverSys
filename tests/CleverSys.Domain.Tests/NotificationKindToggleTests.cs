using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// إعدادات الإشعارات لكل نوع: كل نوع بيتوقف لوحده، والأنواع الجديدة بتتحسب مفعّلة.
/// </summary>
public sealed class NotificationKindToggleTests
{
    [Fact]
    public void Both_kinds_start_enabled()
    {
        var setting = NotificationSetting.Create(1);

        Assert.True(setting.IsKindEnabled(NotificationKind.InstallmentDue));
        Assert.True(setting.IsKindEnabled(NotificationKind.VoucherOverReference));
    }

    [Fact]
    public void Turning_one_kind_off_leaves_the_other_alone()
    {
        var setting = NotificationSetting.Create(1);

        setting.SetKindEnabled(NotificationKind.InstallmentDue, false);

        Assert.False(setting.IsKindEnabled(NotificationKind.InstallmentDue));
        Assert.True(setting.IsKindEnabled(NotificationKind.VoucherOverReference));
    }

    [Fact]
    public void Turning_a_kind_back_on_works()
    {
        var setting = NotificationSetting.Create(1);
        setting.SetKindEnabled(NotificationKind.VoucherOverReference, false);

        setting.SetKindEnabled(NotificationKind.VoucherOverReference, true);

        Assert.True(setting.IsKindEnabled(NotificationKind.VoucherOverReference));
    }

    [Fact]
    public void Unknown_kind_is_treated_as_enabled()
    {
        var setting = NotificationSetting.Create(1);

        Assert.True(setting.IsKindEnabled((NotificationKind)999));
    }
}
