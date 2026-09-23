using Bunit;
using CleverSys.Application.Features.Users;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class UserEditTests
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly List<UserDto> Users = new()
    {
        TestData.User(id: Id, username: "sara", displayName: "سارة", role: UserRole.Cashier, active: false),
    };

    [Fact]
    public void UserEdit_LoadsAndPrefills_UsernameDisabledAndInactive()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(Users));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserEdit>(p => p.Add(x => x.Id, Id));

        cut.WaitForAssertion(() => Assert.Equal("سارة", cut.FindAll(".form-grid input")[1].GetAttribute("value")));

        Assert.Equal("sara", cut.FindAll(".form-grid input")[0].GetAttribute("value"));
        Assert.NotNull(cut.FindAll(".form-grid input")[0].GetAttribute("disabled"));
        Assert.Null(cut.Find("input.form-check-input").GetAttribute("checked"));
        Assert.Contains("كاشير", cut.FindAll("select.form-control")[0].TextContent);
    }

    [Fact]
    public void UserEdit_UserNotFound_ShowsErrorMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(Users));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserEdit>(p => p.Add(x => x.Id, Guid.NewGuid()));

        cut.WaitForAssertion(() => Assert.Contains("الموظف غير موجود.", cut.Find(".form-msg.text-danger").TextContent));
    }

    [Fact]
    public void UserEdit_LoadFailure_ShowsServerError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserEdit>(p => p.Add(x => x.Id, Id));

        cut.WaitForAssertion(() => Assert.Contains("فشل الاتصال", cut.Find(".form-msg.text-danger").TextContent));
    }

    [Fact]
    public void UserEdit_SaveSuccess_SendsUpdateAndNavigates()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(Users)
                         .Returns<UpdateUserCommand, UserDto>(TestData.User(id: Id)));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserEdit>(p => p.Add(x => x.Id, Id));

        cut.WaitForAssertion(() => Assert.Equal("سارة", cut.FindAll(".form-grid input")[1].GetAttribute("value")));

        cut.FindAll(".form-grid input")[1].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "سارة الجديدة" });
        cut.Find("input.form-check-input").Change(true);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("input.form-check-input").GetAttribute("checked")));
        cut.Find(".form-actions .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/users", nav.Uri));

        sender.Verify(m => m.Send(It.Is<UpdateUserCommand>(c =>
            c.Id == Id
            && c.DisplayName == "سارة الجديدة"
            && c.Role == UserRole.Cashier
            && c.IsActive
            && c.NewPassword == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void UserEdit_SaveWithNewPassword_PassesNewPassword()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListUsersQuery, System.Collections.Generic.IReadOnlyList<UserDto>>(Users)
                         .Returns<UpdateUserCommand, UserDto>(TestData.User(id: Id)));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.UserEdit>(p => p.Add(x => x.Id, Id));

        cut.WaitForAssertion(() => Assert.Equal("سارة", cut.FindAll(".form-grid input")[1].GetAttribute("value")));
        cut.FindAll(".form-grid input")[2].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "abcd" });
        cut.Find(".form-actions .btn-primary").Click();

        sender.Verify(m => m.Send(It.Is<UpdateUserCommand>(c => c.NewPassword == "abcd"), It.IsAny<CancellationToken>()), Times.Once);
    }
}