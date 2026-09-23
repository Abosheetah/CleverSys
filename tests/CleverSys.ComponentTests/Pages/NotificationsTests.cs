using Bunit;
using CleverSys.Application.Features.Notifications;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class NotificationsTests
{
    [Fact]
    public void Notifications_RendersListWithStatusDateAndCounts()
    {
        var items = new[]
        {
            TestData.Notification(
                message: "العميل أحمد — غدًا تاريخ سداد قسط رقم 1 من فاتورة SALE-100 (المتبقي 30.00 ج.م.).",
                due: new DateTime(2026, 9, 15)),
            TestData.Notification(
                message: "العميل أحمد — قسط رقم 2 من فاتورة SALE-100 متأخر — كان مستحقًا يوم 10/09/2026 (المتبقي 30.00 ج.م.).",
                due: new DateTime(2026, 9, 10),
                isRead: true,
                sequence: 2),
        };
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications(items));
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tbody tr").Count));
        Assert.Contains("1 غير مقروء", cut.Find(".badge-info").TextContent);
        Assert.NotNull(cut.Find("tr.row-unread"));
        Assert.Contains("غدًا تاريخ سداد", cut.Markup);
        Assert.Contains("15/09/2026", cut.Markup);
        Assert.Contains("SALE-100", cut.Markup);
        Assert.Contains("مقروء", cut.Markup);
    }

    [Fact]
    public void Notifications_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications());
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() =>
            Assert.Contains("لا توجد إشعارات بعد", cut.Find(".app-card").TextContent));
    }

    [Fact]
    public void Notifications_Refresh_SendsRefreshCommandThenReloads()
    {
        var before = TestData.Notifications();
        var after = TestData.Notifications(
            TestData.Notification(message: "العميل أحمد — غدًا تاريخ سداد قسط رقم 1 من فاتورة SALE-100 (المتبقي 30.00 ج.م.)."));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.SetupSequence(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(Result<NotificationsResult>.Success(before))
                    .ReturnsAsync(Result<NotificationsResult>.Success(after));
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
                s.Returns<RefreshNotificationsCommand, int>(1);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() => Assert.Contains("لا توجد إشعارات بعد", cut.Find(".app-card").TextContent));

        cut.Find(".page-head .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        sender.Verify(m => m.Send(It.IsAny<RefreshNotificationsCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Notifications_MarkRead_SendsCommandForThatNotification()
    {
        var notification = TestData.Notification();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications(notification));
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
                s.Returns<MarkNotificationReadCommand, Unit>(Unit.Value);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        var markButton = cut.FindAll("button").Single(b => b.TextContent.Trim() == "مقروء");
        markButton.Click();

        sender.Verify(m => m.Send(
            It.Is<MarkNotificationReadCommand>(c => c.Id == notification.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Notifications_Delete_SendsDeleteCommandForThatNotification()
    {
        var notification = TestData.Notification();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications(notification));
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
                s.Returns<DeleteNotificationCommand, Unit>(Unit.Value);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll("tbody tr").Count));
        var deleteButton = cut.FindAll("button").Single(b => b.TextContent.Trim() == "حذف");
        deleteButton.Click();

        sender.Verify(m => m.Send(
            It.Is<DeleteNotificationCommand>(c => c.Id == notification.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Notifications_SaveSettings_SendsUpdateCommandAndShowsSuccess()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetNotificationsQuery, NotificationsResult>(TestData.Notifications());
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
                s.Returns<UpdateNotificationSettingsCommand, Unit>(Unit.Value);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() => Assert.Equal("1", cut.Find("input[type=number]").GetAttribute("value")));
        cut.Find("input[type=number]").Change(5);
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "حفظ الإعداد").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الإعداد بنجاح.", cut.Markup));
        sender.Verify(m => m.Send(
            It.Is<UpdateNotificationSettingsCommand>(c => c.InstallmentLeadDays == 5),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Notifications_LoadFailure_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Fails<GetNotificationsQuery, NotificationsResult>("فشل تحميل الإشعارات");
                s.Returns<GetNotificationSettingsQuery, NotificationSettingDto>(TestData.NotificationSettings());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Notifications>();

        cut.WaitForAssertion(() =>
            Assert.Contains("فشل تحميل الإشعارات", cut.Find(".alert-error").TextContent));
    }
}