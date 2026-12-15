using Bunit;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Shifts;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class HomeTests
{
    [Fact]
    public async Task Home_InitialLoading_ShowsLoadingMessageBeforeQueryCompletes()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        Assert.Contains("جارِ تحميل البيانات…", cut.Find(".inline-msg.ok").TextContent);

        gate.SetResult(Result<LookupsDto>.Success(TestData.Lookups()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".sale-hero"));
    }

    [Fact]
    public void Home_LoadSuccess_ShowsHeroShiftStatusAndKpis()
    {
        var lookups = TestData.Lookups(
            categories: new() { TestData.Lookup("مواد غذائية"), TestData.Lookup("منظفات"), TestData.Lookup("مشروبات") },
            warehouses: new() { TestData.Lookup("المخزن الرئيسي"), TestData.Lookup("مخزن المعرض") },
            units: new() { TestData.Lookup("قطعة") },
            suppliers: new() { TestData.Lookup("شركة النور"), TestData.Lookup("مصنع الأمل") });

        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLookupsQuery, LookupsDto>(lookups));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        Assert.Contains("مرحباً بك", cut.Find(".page-title").TextContent);

        var hero = cut.Find(".sale-hero");
        Assert.NotNull(hero);
        Assert.NotNull(cut.Find(".shift-pill.closed"));
        Assert.Contains("لا توجد وردية مفتوحة - تعمل الآن", cut.Find(".shift-pill").TextContent);
        Assert.NotNull(cut.Find("a.btn-sale[href=quick-sale]"));
        Assert.NotNull(cut.Find("a.btn-ghost[href=sales]"));

        var kpiValues = cut.FindAll(".kpi-val").Select(e => e.TextContent).ToList();
        Assert.Equal(new[] { "3", "2", "1", "2" }, kpiValues);
    }

    [Fact]
    public void Home_LoadSuccess_ShowsKpiLabels()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        var labels = cut.FindAll(".kpi-label").Select(e => e.TextContent).ToList();
        Assert.Equal(new[] { "تصنيف أصناف", "مخازن نشطة", "وحدة قياس", "مورد مسجّل" }, labels);
    }

    [Fact]
    public void Home_LoadFailure_ShowsDatabaseErrorMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetLookupsQuery, LookupsDto>("server down"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        Assert.Contains("تعذّر الاتصال بقاعدة البيانات. تأكد أن الخادم يعمل ثم أعد المحاولة.",
            cut.Find(".inline-msg.error").TextContent);
        Assert.Equal(0, cut.FindAll(".sale-hero").Count);
    }

    [Fact]
    public void Home_QueryThrows_ShowsDatabaseErrorMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>()))
                          .ThrowsAsync(new InvalidOperationException("boom")));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        Assert.Contains("تعذّر الاتصال بقاعدة البيانات", cut.Find(".inline-msg.error").TextContent);
    }

    [Fact]
    public void Home_ModuleGrid_ListsAllEightModules()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        var cards = cut.FindAll(".module-card");
        Assert.Equal(8, cards.Count);
        Assert.Equal(
            new[] { "items", "customers", "suppliers", "shifts", "expenses", "accounts", "reports", "settings" },
            cards.Select(c => c.GetAttribute("href")).ToArray());
        Assert.Contains("الأصناف والمخزون", cut.Markup);
        Assert.Contains("الإعدادات", cut.Markup);
    }

    [Fact]
    public void Home_ShowsDeveloperSignoffAndContactLinks()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        var signoff = cut.Find(".developer-signoff");
        Assert.Contains("تمت البرمجة والتطوير عن طريق", signoff.TextContent);
        Assert.Contains("م. محمد أحمد ماهر", signoff.TextContent);
        Assert.Equal("tel:01060322378", signoff.QuerySelector("a[href^='tel:']")!.GetAttribute("href"));
        Assert.Equal("mailto:abosheetah@gmail.com", signoff.QuerySelector("a[href^='mailto:']")!.GetAttribute("href"));
    }

    [Fact]
    public void Home_Authenticated_ShowsOpenShiftPill()
    {
        var uid = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Returns<GetOpenShiftQuery, ShiftDto>(TestData.Shift(status: ShiftStatus.Open));
            },
            user: u => u.AuthenticateAs(userId: uid));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".shift-pill.open")));
        Assert.Contains("وردية مفتوحة (1) — تعمل الآن", cut.Find(".shift-pill").TextContent);
        sender.Verify(m => m.Send(It.IsAny<GetOpenShiftQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Home_LiveDashboard_ShowsSalesMetricsAndPulse()
    {
        var dash = TestData.Dashboard(
            salesToday: 1500.5m, countToday: 7,
            salesMonth: 22000m, countMonth: 90,
            returnsMonth: 250m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Returns<GetDashboardQuery, DashboardDto>(dash);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".live-card").Count));
        Assert.Equal("1,500.50 ج.م.", cut.Find(".live-card.main .live-val").TextContent);
        Assert.Contains("7 فاتورة", cut.Find(".live-card.main").TextContent);
        Assert.Equal("22,000.00 ج.م.", cut.FindAll(".live-val")[1].TextContent);
        Assert.Equal("250.00 ج.م.", cut.FindAll(".live-val")[2].TextContent);
        Assert.Equal("100.00 ج.م.", cut.FindAll(".live-val")[3].TextContent);
        Assert.Equal("2", cut.FindAll(".live-val")[5].TextContent);
        Assert.NotNull(cut.Find(".pulse-dot"));
        Assert.Contains("آخر تحديث", cut.Find(".live-stamp").TextContent);
        Assert.NotNull(cut.Find(".live-card.danger"));
    }

    [Fact]
    public void Home_LiveDashboard_ShowsTopSellers()
    {
        var dash = TestData.Dashboard(
            salesToday: 100m,
            topSellers: new[]
            {
                TestData.TopSeller("شامبو", 12, 240),
                TestData.TopSeller("زيت", 5, 300)
            });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Returns<GetDashboardQuery, DashboardDto>(dash);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".live-sellers")));
        Assert.Contains("الأعلى مبيعاً هذا الشهر", cut.Markup);
        Assert.Contains("شامبو", cut.Markup);
        Assert.Contains("زيت", cut.Markup);
        Assert.Contains("240.00 ج.م.", cut.Markup);
    }

    [Fact]
    public void Home_LiveDashboard_RefreshesOnPoll()
    {
        var current = TestData.Dashboard(salesToday: 100m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Setup(m => m.Send(It.IsAny<GetDashboardQuery>(), It.IsAny<CancellationToken>()))
                  .Returns(() => Task.FromResult(Result<DashboardDto>.Success(current)));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Home>(
            p => p.Add(x => x.LiveRefreshIntervalMs, 120));

        cut.WaitForAssertion(() => Assert.Equal("100.00 ج.م.", cut.Find(".live-card.main .live-val").TextContent));

        current = TestData.Dashboard(salesToday: 999m);
        cut.WaitForAssertion(() => Assert.Equal("999.00 ج.م.", cut.Find(".live-card.main .live-val").TextContent));
        sender.Verify(m => m.Send(It.IsAny<GetDashboardQuery>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }
}
