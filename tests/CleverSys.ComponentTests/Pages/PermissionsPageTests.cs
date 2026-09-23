using Bunit;
using CleverSys.Application.Features.Users;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PermissionsPageTests
{
    private static readonly UserDto Admin = TestData.User(username: "admin", displayName: "أدمن النظام", role: UserRole.Admin);
    private static readonly UserDto Cashier = TestData.User(
        username: "sara", displayName: "سارة", role: UserRole.Cashier,
        permissions: SystemPermission.QuickSale | SystemPermission.Sales | SystemPermission.Items);

    [Fact]
    public void Permissions_LoadsAndRendersRows_WithRoleDefaultSummaries()
    {
        var viewer = TestData.User(username: "omar", displayName: "عمر", role: UserRole.Viewer, permissions: SystemPermission.None, active: false);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto> { Admin, viewer }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tbody tr").Count));

        var row0 = cut.FindAll("tbody tr")[0];
        Assert.Contains("أدمن", row0.QuerySelectorAll("td")[2].TextContent);
        Assert.Contains("كل الصلاحيات", row0.QuerySelectorAll("td")[4].TextContent);

        var row1 = cut.FindAll("tbody tr")[1];
        Assert.Contains("مشاهد", row1.QuerySelectorAll("td")[2].TextContent);
        Assert.Contains("موقوف", row1.QuerySelectorAll("td")[3].TextContent);
        Assert.Contains("فواتير البيع", row1.QuerySelectorAll("td")[4].TextContent);
    }

    [Fact]
    public void Permissions_SelectAdmin_ShowsFullNoteAndNoEditor()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto> { Admin }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        cut.Find("tbody tr button").Click();

        Assert.Contains("كامل الصلاحيات", cut.Find(".perm-card .muted-block").TextContent);
        Assert.Empty(cut.FindAll(".perm-card .perm-item"));
        Assert.NotNull(cut.Find(".perm-card .btn-primary").GetAttribute("disabled"));
    }

    [Fact]
    public void Permissions_SelectCashier_TogglesFeatureAndSavesFlags()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto> { Cashier })
                  .Returns<UpdateUserPermissionsCommand, UserDto>(Cashier));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        cut.Find("tbody tr button").Click();

        cut.WaitForAssertion(() => Assert.Contains("استعادة افتراضي الدور", cut.Find(".perm-card").TextContent));

        var groups = cut.FindAll(".perm-card .perm-section-title").Select(e => e.TextContent).ToList();
        Assert.Contains("المبيعات", groups);
        Assert.Contains("النظام والإعدادات", groups);

        var usersItem = cut.FindAll(".perm-card .perm-item").First(l => l.TextContent.Contains("الموظفون"));
        usersItem.QuerySelector("input")!.Change(true);

        cut.Find(".perm-card .btn-primary").Click();

        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<UpdateUserPermissionsCommand>(c =>
                c.UserId == Cashier.Id
                && c.PermissionFlags.HasFlag(SystemPermission.QuickSale)
                && c.PermissionFlags.HasFlag(SystemPermission.Sales)
                && c.PermissionFlags.HasFlag(SystemPermission.Items)
                && c.PermissionFlags.HasFlag(SystemPermission.Users)), It.IsAny<CancellationToken>()),
            Times.Once));
    }

    [Fact]
    public void Permissions_ResetToRoleDefaults_SendsNone()
    {
        var noneCashier = TestData.User(username: "sara", role: UserRole.Cashier, permissions: SystemPermission.None);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto> { noneCashier })
                  .Returns<UpdateUserPermissionsCommand, UserDto>(noneCashier));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        cut.Find("tbody tr button").Click();
        cut.WaitForAssertion(() => Assert.Contains("استعادة افتراضي الدور", cut.Find(".perm-card").TextContent));

        cut.FindAll(".perm-card .btn")[0].Click();
        cut.Find(".perm-card .btn-primary").Click();

        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<UpdateUserPermissionsCommand>(c =>
                c.UserId == noneCashier.Id && c.PermissionFlags == SystemPermission.None), It.IsAny<CancellationToken>()),
            Times.Once));
    }

    [Fact]
    public void Permissions_SaveFailure_ShowsServerError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto> { Cashier })
                  .Fails<UpdateUserPermissionsCommand, UserDto>("فشل حفظ الصلاحيات"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        cut.Find("tbody tr button").Click();
        cut.WaitForAssertion(() => Assert.Contains("استعادة افتراضي الدور", cut.Find(".perm-card").TextContent));

        cut.Find(".perm-card .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("فشل حفظ الصلاحيات", cut.Find(".form-msg.text-danger").TextContent));
    }

    [Fact]
    public void Permissions_Empty_ShowsEmptyRow()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            s => s.Returns<ListUsersQuery, IReadOnlyList<UserDto>>(new List<UserDto>()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Permissions>();

        cut.WaitForAssertion(() => Assert.Contains("لا يوجد موظفون بعد. أضِف موظفاً أولاً.", cut.Find("tbody").TextContent));
    }
}