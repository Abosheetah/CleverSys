using Bunit;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Licensing;
using CleverSys.Application.Features.Shifts;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Components;
using Moq;

namespace CleverSys.ComponentTests.Layout;

public class MainLayoutTests
{
    private static RenderFragment Body(string markup) =>
        new(builder => builder.AddMarkupContent(0, markup));

    private static (BunitContext ctx, Mock<ISender> sender, Mock<ICurrentUser> user) AuthCreate() =>
        ComponentTestFactory.Create(sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("none"));

    [Fact]
    public void MainLayout_Unauthenticated_ShowsLoginRequiredAndHidesBody()
    {
        var (ctx, _, user) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>(
            b => b.Add(p => p.Body, Body("<p id=\"secret\">S</p>")));

        Assert.NotNull(cut.Find(".login-required-card"));
        Assert.Contains("تسجيل الدخول مطلوب", cut.Markup);
        Assert.Equal(0, cut.FindAll("#secret").Count);
        Assert.Equal(0, cut.FindAll(".topbar-actions .profile-block").Count);
    }

    [Fact]
    public void MainLayout_Authenticated_ShowsProfileAndRendersBody()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs(username: "sara", role: UserRole.Manager);
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>(
            b => b.Add(p => p.Body, Body("<p id=\"secret\">S</p>")));

        Assert.Equal("sara", cut.Find(".profile-name").TextContent);
        Assert.Equal("مدير", cut.Find(".profile-role").TextContent);
        Assert.Equal("S", cut.Find(".profile-avatar").TextContent);
        Assert.Equal("images/cleversys-logo.png", cut.Find("img.brand-mark-image").GetAttribute("src"));
        Assert.NotNull(cut.Find("#secret"));
        Assert.Equal(0, cut.FindAll(".login-required-card").Count);
    }

    [Theory]
    [InlineData(UserRole.Admin, "أدمن")]
    [InlineData(UserRole.Manager, "مدير")]
    [InlineData(UserRole.Cashier, "كاشير")]
    [InlineData(UserRole.Viewer, "مشاهد")]
    public void MainLayout_RoleLabel_MatchesLocalizedLabel(UserRole role, string expected)
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs(role: role);
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        Assert.Equal(expected, cut.Find(".profile-role").TextContent);
    }

    [Fact]
    public void MainLayout_Logout_ClearsSessionAndNavigatesToLogin()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs();
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        cut.Find("button[title=\"تسجيل الخروج\"]").Click();

        user.Verify(x => x.Clear(), Times.Once);
        Assert.Equal("http://localhost/login", nav.Uri);
    }

    [Fact]
    public void MainLayout_GoLogin_NavigatesToLogin()
    {
        var (ctx, _, user) = ComponentTestFactory.Create();
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        cut.Find(".topbar-actions button.btn").Click();

        Assert.Equal("http://localhost/login", nav.Uri);
    }

    [Fact]
    public void MainLayout_GlobalSearchEnter_NavigatesToItemsSearch()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs();
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        cut.Find("input.topbar-search-input").Input("test");
        cut.Find("input.topbar-search-input")
           .KeyUp(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("http://localhost/items?q=test", nav.Uri);
    }

    [Fact]
    public void MainLayout_GlobalSearchEnter_IgnoresEmptyQuery()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs();
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        cut.Find("input.topbar-search-input").KeyUp(
            new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(initial, nav.Uri);
    }

    [Fact]
    public void MainLayout_UserOnForbiddenRoute_RedirectsHome()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs(role: UserRole.Viewer, permissions: SystemPermission.None);
        var nav = ctx.Navigation();
        nav.NavigateTo("/users");

        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>(
            b => b.Add(p => p.Body, Body("<p id=\"secret\">S</p>")));

        Assert.Equal("http://localhost/", nav.Uri);
    }

    [Fact]
    public void MainLayout_Unauthenticated_OnLicenseRoute_RendersBody()
    {
        // جهاز جديد غير مفعّل: الشاشة الوحيدة اللي لازم تُفتح قبل الدخول هي شاشة الترخيص.
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => s.Returns<GetLicenseQuery, LicenseStatusDto>(
            new LicenseStatusDto(false, "REQ-1", "trial", null, null, null, IsReadOnly: true, ReadOnlyReason: "غير مفعّلة")));
        ctx.Navigation().NavigateTo("/settings/license");

        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>(
            b => b.Add(p => p.Body, Body("<p id=\"license-screen\">L</p>")));

        Assert.NotNull(cut.Find("#license-screen"));
        Assert.Equal(0, cut.FindAll(".login-required-card").Count);
    }

    [Fact]
    public void MainLayout_Unauthenticated_LoginCard_OpensLicenseScreen()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        cut.Find(".login-required-card button.btn-outline").Click();

        Assert.Equal("http://localhost/settings/license", nav.Uri);
    }

    [Fact]
    public void MainLayout_Authenticated_StartsGlobalBarcodeScanner()
    {
        var (ctx, _, user) = AuthCreate();
        user.AuthenticateAs();

        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        Assert.Equal(1, ctx.BarcodeScanner().InitializeCount);
    }

    [Fact]
    public void MainLayout_Unauthenticated_DoesNotStartBarcodeScanner()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();

        using var cut = ctx.Render<CleverSys.App.Components.Layout.MainLayout>();

        Assert.Equal(0, ctx.BarcodeScanner().InitializeCount);
    }
}