using Bunit;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Shifts;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;

namespace CleverSys.ComponentTests.Pages;

public class RoutesTests
{
    [Fact]
    public void Routes_KnownRoute_RendersMatchedPageInsideLayout()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Fails<GetOpenShiftQuery, ShiftDto>("none");
            },
            user: u => u.AuthenticateAs());
        var nav = ctx.Navigation();
        nav.NavigateTo("/");

        using var cut = ctx.Render<CleverSys.App.Components.Routes>();

        cut.WaitForAssertion(() => Assert.Contains("مرحباً بك", cut.Markup));
        Assert.Contains("كليفرسيس", cut.Find(".topbar-brand").TextContent);
    }

    [Fact]
    public void Routes_UnknownRoute_RendersNotFoundPage()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Fails<GetOpenShiftQuery, ShiftDto>("none");
            },
            user: u => u.AuthenticateAs());
        var nav = ctx.Navigation();
        nav.NavigateTo("/does-not-exist");

        using var cut = ctx.Render<CleverSys.App.Components.Routes>();

        cut.WaitForAssertion(() => Assert.Contains("مرحباً بك", cut.Markup));
        Assert.Equal("http://localhost/", nav.Uri);
    }

    [Fact]
    public void Routes_UnauthorizedRoute_RedirectsToHome()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Fails<GetOpenShiftQuery, ShiftDto>("none");
            },
            user: u => u.AuthenticateAs(role: UserRole.Viewer, permissions: SystemPermission.None));
        var nav = ctx.Navigation();
        nav.NavigateTo("/users");

        using var cut = ctx.Render<CleverSys.App.Components.Routes>();

        cut.WaitForAssertion(() => Assert.Contains("مرحباً بك", cut.Markup));
        Assert.Equal("http://localhost/", nav.Uri);
    }

    [Fact]
    public void Routes_LoginRoute_UsesAuthLayout()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create();
        var nav = ctx.Navigation();
        nav.NavigateTo("/login");

        using var cut = ctx.Render<CleverSys.App.Components.Routes>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".auth-shell")));
        Assert.Contains("اسم المستخدم", cut.Markup);
        Assert.Contains("كلمة المرور", cut.Markup);
        Assert.Equal(2, cut.FindAll("input.form-control").Count);
        Assert.Equal(0, cut.FindAll(".topbar-brand").Count);
    }
}
