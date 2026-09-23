using Bunit;
using CleverSys.Application.Features.Notifications;
using CleverSys.Application.Features.Shifts;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using Moq;

namespace CleverSys.ComponentTests.Layout;

public class NavMenuTests
{
    private static List<string> Hrefs<T>(IRenderedComponent<T> cut) where T : Microsoft.AspNetCore.Components.IComponent =>
        cut.FindAll("a.slim-item").Select(a => a.GetAttribute("href") ?? "").ToList();

    [Fact]
    public void NavMenu_Admin_RendersAllLinksAndGroupLabels()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("none"),
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        var hrefs = Hrefs(cut);
        Assert.Contains("quick-sale", hrefs);
        Assert.Contains("sales", hrefs);
        Assert.Contains("items", hrefs);
        Assert.Contains("categories", hrefs);
        Assert.Contains("customers", hrefs);
        Assert.Contains("suppliers", hrefs);
        Assert.Contains("expenses", hrefs);
        Assert.Contains("accounts", hrefs);
        Assert.Contains("shifts", hrefs);
        Assert.Contains("reports", hrefs);
        Assert.Contains("users", hrefs);
        Assert.Contains("settings", hrefs);

        var labels = cut.FindAll(".slim-group-label").Select(e => e.TextContent).ToList();
        Assert.Contains("المبيعات", labels);
        Assert.Contains("المنتجات", labels);
        Assert.Contains("الإدارة", labels);
        Assert.Contains("النظام", labels);
        Assert.Contains("الموظفون", cut.Markup);
        Assert.Contains("الإعدادات", cut.Markup);
    }

    [Fact]
    public void NavMenu_Cashier_RendersOnlyCashierModules()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("none"),
            user: u => u.AuthenticateAs(role: UserRole.Cashier, permissions: SystemPermission.None));
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        var hrefs = Hrefs(cut);
        Assert.Contains("quick-sale", hrefs);
        Assert.Contains("sales", hrefs);
        Assert.Contains("items", hrefs);
        Assert.Contains("categories", hrefs);
        Assert.Contains("customers", hrefs);
        Assert.Contains("suppliers", hrefs);
        Assert.Contains("shifts", hrefs);

        Assert.DoesNotContain("expenses", hrefs);
        Assert.DoesNotContain("accounts", hrefs);
        Assert.DoesNotContain("reports", hrefs);
        Assert.DoesNotContain("users", hrefs);
        Assert.DoesNotContain("settings", hrefs);

        var labels = cut.FindAll(".slim-group-label").Select(e => e.TextContent).ToList();
        Assert.Contains("الإدارة", labels);
        Assert.DoesNotContain("النظام", labels);
    }

    [Fact]
    public void NavMenu_Viewer_HidesQuickSaleAndRestrictedModules()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("none"),
            user: u => u.AuthenticateAs(role: UserRole.Viewer, permissions: SystemPermission.None));
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        var hrefs = Hrefs(cut);
        Assert.Contains("items", hrefs);
        Assert.Contains("categories", hrefs);
        Assert.Contains("customers", hrefs);
        Assert.Contains("suppliers", hrefs);
        Assert.Contains("shifts", hrefs);
        Assert.Contains("reports", hrefs);
        Assert.Contains("sales", hrefs);
        Assert.Contains("installments", hrefs);

        Assert.DoesNotContain("quick-sale", hrefs);
        Assert.DoesNotContain("expenses", hrefs);
        Assert.DoesNotContain("accounts", hrefs);
        Assert.DoesNotContain("users", hrefs);
        Assert.DoesNotContain("settings", hrefs);
        Assert.DoesNotContain("permissions", hrefs);
    }

    [Fact]
    public void NavMenu_Unauthenticated_DoesNotQueryShiftAndShowsClosedFooter()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        sender.Verify(m => m.Send(It.IsAny<GetOpenShiftQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Contains("لا وردية مفتوحة", cut.Find(".slim-footer").TextContent);
        Assert.NotNull(cut.Find(".slim-footer .dot-closed"));
    }

    [Fact]
    public void NavMenu_OpenShift_ShowsOpenPill()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetOpenShiftQuery, ShiftDto>(TestData.Shift(status: ShiftStatus.Open)),
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".slim-footer .dot-open")));
        Assert.Contains("وردية مفتوحة", cut.Find(".slim-footer").TextContent);
    }

    [Fact]
    public void NavMenu_NoOpenShift_ShowsClosedPill()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("no shift"),
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".slim-footer .dot-closed")));
        Assert.Contains("لا وردية مفتوحة", cut.Find(".slim-footer").TextContent);
        Assert.Contains("admin", cut.Find(".slim-footer .slim-item-static").TextContent);
    }

    [Fact]
    public void NavMenu_ReportsPermission_ShowsNotificationLinkWithUnreadBadge()
    {
        var result = TestData.Notifications(
            TestData.Notification(),
            TestData.Notification(),
            TestData.Notification(isRead: true, sequence: 3));
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Fails<GetOpenShiftQuery, ShiftDto>("none");
                s.Returns<GetNotificationsQuery, NotificationsResult>(result);
            },
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find(".slim-badge").TextContent));
        Assert.Contains("notifications", Hrefs(cut));
        Assert.Contains("الإشعارات", cut.Markup);
    }

    [Fact]
    public void NavMenu_NoUnreadInNotifications_HidesBadge()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Fails<GetOpenShiftQuery, ShiftDto>("none");
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications());
            },
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("a[href='notifications']")));
        Assert.Empty(cut.FindAll(".slim-badge"));
    }

    [Fact]
    public void NavMenu_NoReportsPermission_HidesNotificationLinkAndSkipsQuery()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetOpenShiftQuery, ShiftDto>("none"),
            user: u => u.AuthenticateAs(role: UserRole.Cashier, permissions: SystemPermission.None));
        using var cut = ctx.Render<CleverSys.App.Components.Layout.NavMenu>();

        Assert.DoesNotContain("notifications", Hrefs(cut));
        sender.Verify(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}