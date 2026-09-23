using Bunit;
using CleverSys.Application.Features.Users;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Components;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class UsersTests
{
    [Fact]
    public void Users_LoadsAndRendersRows_RoleBadgesStatusAndPermissions()
    {
        var admin = TestData.User(username: "admin", displayName: "محمد أحمد", role: UserRole.Admin);
        var cashier = TestData.User(username: "sara", displayName: "سارة", role: UserRole.Cashier, active: false);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(
                new List<UserDto> { admin, cashier }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Users>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tbody tr").Count));

        var row0 = cut.FindAll("tbody tr")[0];
        Assert.Equal("admin", row0.QuerySelectorAll("td")[0].TextContent);
        Assert.Equal("محمد أحمد", row0.QuerySelectorAll("td")[1].TextContent);
        Assert.Contains("أدمن", row0.QuerySelectorAll("td")[2].TextContent);
        Assert.Contains("كل الصلاحيات", row0.QuerySelectorAll("td")[4].TextContent);
        Assert.Contains($"users/edit/{admin.Id}", row0.QuerySelectorAll("td")[5].QuerySelector("a")!.GetAttribute("href"));

        var row1 = cut.FindAll("tbody tr")[1];
        Assert.Contains("كاشير", row1.QuerySelectorAll("td")[2].TextContent);
        Assert.Contains("موقوف", row1.QuerySelectorAll("td")[3].TextContent);
        Assert.Contains("فواتير البيع", row1.QuerySelectorAll("td")[4].TextContent);
        Assert.Contains("بيانات الموردين", row1.QuerySelectorAll("td")[4].TextContent);
        Assert.Contains("صلاحية", row1.QuerySelectorAll("td")[4].TextContent);
    }

    [Fact]
    public void Users_SearchOnInput_TriggersListWithTrimmedTerm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(
                new List<UserDto> { TestData.User() }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Users>();

        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<ListUsersQuery>(q => q.Search == null), It.IsAny<CancellationToken>()), Times.Once));

        cut.Find("input.toolbar-search-input")
            .TriggerEvent("oninput", new ChangeEventArgs { Value = "  محمد  " });

        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<ListUsersQuery>(q => q.Search == "محمد"), It.IsAny<CancellationToken>()), Times.Once));
    }

    [Fact]
    public void Users_EnterKey_TriggersSearch()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(
                new List<UserDto> { TestData.User() }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Users>();

        var input = cut.Find("input.toolbar-search-input");
        input.TriggerEvent("oninput", new ChangeEventArgs { Value = "admin" });
        input.TriggerEvent("onkeyup", new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<ListUsersQuery>(q => q.Search == "admin"), It.IsAny<CancellationToken>()), Times.AtLeastOnce));
    }

    [Fact]
    public void Users_Empty_ShowsEmptyRow()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(
                new List<UserDto>()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Users>();

        cut.WaitForAssertion(() => Assert.Contains("لا يوجد موظفون بعد. أضِف أول موظف.", cut.Find("tbody").TextContent));
    }

    [Fact]
    public void Users_LoadFailure_FallsBackToEmptyState()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Users>();

        cut.WaitForAssertion(() => Assert.Contains("لا يوجد موظفون بعد. أضِف أول موظف.", cut.Find("tbody").TextContent));
        Assert.Equal(1, cut.FindAll("tbody tr").Count);
    }
}