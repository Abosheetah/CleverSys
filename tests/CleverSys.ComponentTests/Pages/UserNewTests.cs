using Bunit;
using CleverSys.App.Policies;
using CleverSys.Application.Features.Users;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class UserNewTests
{
    [Fact]
    public void UserNew_InitialRender_CashierDefaultsCheckedInPermissionsGrid()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserNew>();

        Assert.Contains("يتعبَّأ الافتراضي", cut.Find(".muted-block").TextContent);
        var checks = cut.FindAll(".perm-item input");
        Assert.True(checks.Count > PermissionsList.Options.Count() - 1);

        bool Checked(string label) =>
            cut.FindAll(".perm-item")
                .First(l => l.TextContent.Contains(label))
                .QuerySelector("input")!.GetAttribute("checked") != null;

        Assert.True(Checked("نقطة البيع"), "QuickSale default for cashier");
        Assert.True(Checked("فواتير البيع"), "Sales default for cashier");
        Assert.True(Checked("الأصناف"), "Items default for cashier");
        Assert.True(Checked("كشف حساب عميل"), "CustomerLedger default for cashier");
        Assert.True(Checked("الورديات"), "Shifts default for cashier");

        Assert.False(Checked("فواتير الشراء"), "Purchases not default for cashier");
        Assert.False(Checked("المصاريف"), "Expenses not default for cashier");
        Assert.False(Checked("التقارير"), "Reports not default for cashier");
        Assert.False(Checked("الإعدادات العامة"), "Settings not default for cashier");
        Assert.False(Checked("الموظفون"), "Users not default for cashier");
    }

    [Fact]
    public void UserNew_AdminRole_ReplacesGridWithFullPermissionsNote()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserNew>();

        cut.FindAll("select.form-control")[0].Change("Admin");
        cut.WaitForAssertion(() => Assert.Contains("كامل الصلاحيات", cut.Find(".muted-block").TextContent));
        Assert.Empty(cut.FindAll(".perm-item"));
    }

    [Fact]
    public void UserNew_SaveMissingRequired_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserNew>();

        cut.Find(".form-actions .btn-primary").Click();

        Assert.Contains("اسم المستخدم والاسم الظاهر وكلمة المرور مطلوبون.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void UserNew_SaveSuccess_WithCashierDefaults_SendsCommandAndNavigates()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<CreateUserCommand, UserDto>(TestData.User(username: "ahmed")));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserNew>();

        cut.FindAll(".form-grid input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "ahmed" });
        cut.FindAll(".form-grid input")[1].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.FindAll(".form-grid input")[2].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1234" });

        cut.WaitForAssertion(() => Assert.Contains("كاشير", cut.FindAll("select.form-control")[0].TextContent));
        cut.Find(".form-actions .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/users", nav.Uri));

        sender.Verify(m => m.Send(It.Is<CreateUserCommand>(c =>
            c.Username == "ahmed"
            && c.DisplayName == "أحمد"
            && c.Password == "1234"
            && c.Role == UserRole.Cashier
            && c.IsActive
            && c.PermissionFlags.HasFlag(SystemPermission.QuickSale)
            && c.PermissionFlags.HasFlag(SystemPermission.Sales)
            && c.PermissionFlags.HasFlag(SystemPermission.Items)
            && c.PermissionFlags.HasFlag(SystemPermission.Shifts)
            && !c.PermissionFlags.HasFlag(SystemPermission.Users)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void UserNew_SaveFailure_ShowsServerErrorAndStays()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<CreateUserCommand, UserDto>("اسم المستخدم مسجّل مسبقاً."));
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserNew>();

        cut.FindAll(".form-grid input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "taken" });
        cut.FindAll(".form-grid input")[1].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شخص" });
        cut.FindAll(".form-grid input")[2].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1234" });

        cut.Find(".form-actions .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("اسم المستخدم مسجّل مسبقاً.", cut.Find(".form-msg.text-danger").TextContent));
        Assert.Equal(initial, nav.Uri);
    }
}