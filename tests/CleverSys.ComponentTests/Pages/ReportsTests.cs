using Bunit;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Reports;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ReportsTests
{
    [Fact]
    public async Task Reports_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<DashboardDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetDashboardQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<DashboardDto>.Success(TestData.Dashboard()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".kpi-strip"));
    }

    [Fact]
    public void Reports_Kpis_RenderPeriodFiguresAndLabels()
    {
        var dashboard = TestData.Dashboard(
            salesToday: 1000m,
            countToday: 5,
            salesMonth: 20000m,
            countMonth: 60,
            returnsMonth: 150m,
            TestData.TopSeller(name: "شامبو", quantity: 12m, revenue: 240m),
            TestData.TopSeller(name: "صابون", quantity: 8m, revenue: 400m));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetDashboardQuery, DashboardDto>(dashboard));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        Assert.Contains("1,000.00 ج.م.", cut.Find(".kpi-val").TextContent);
        Assert.Contains("مبيعات اليوم · 5 فاتورة", cut.Find(".kpi-label").TextContent);
        Assert.Contains("20,000.00 ج.م.", cut.FindAll(".kpi-val")[1].TextContent);
        Assert.Contains("مبيعات الشهر · 60 فاتورة", cut.FindAll(".kpi-label")[1].TextContent);
        Assert.Contains("100.00 ج.م.", cut.FindAll(".kpi-val")[2].TextContent);
        Assert.Contains("150.00 ج.م.", cut.FindAll(".kpi-val")[3].TextContent);
        Assert.Contains("مردودات الشهر", cut.FindAll(".kpi-label")[3].TextContent);
        Assert.Contains("9,000.00 ج.م.", cut.FindAll(".kpi-val")[4].TextContent);
        Assert.Contains("500.00 ج.م.", cut.FindAll(".kpi-val")[5].TextContent);
        Assert.Contains("300.00 ج.م.", cut.FindAll(".kpi-val")[6].TextContent);
        Assert.Equal("2", cut.FindAll(".kpi-val")[7].TextContent);

        var rows = cut.FindAll(".app-card tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Contains("شامبو", rows[0].TextContent);
        Assert.Equal("12", rows[0].QuerySelectorAll("td")[1].TextContent);
        Assert.Equal("240.00 ج.م.", rows[0].QuerySelectorAll("td")[2].TextContent);
        Assert.Contains("صابون", rows[1].TextContent);
        Assert.Equal("8", rows[1].QuerySelectorAll("td")[1].TextContent);
        Assert.Equal("400.00 ج.م.", rows[1].QuerySelectorAll("td")[2].TextContent);
    }

    [Fact]
    public void Reports_EmptyTopSellers_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetDashboardQuery, DashboardDto>(TestData.Dashboard()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        Assert.Contains("لا توجد مبيعات هذا الشهر بعد.", cut.Find(".app-card tbody").TextContent);
    }

    [Fact]
    public void Reports_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetDashboardQuery, DashboardDto>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Reports_DueReport_RequestsByRangeAndRendersRowsAndTotals()
    {
        var report = TestData.DueReport(
            TestData.DueReportItem(
                customerName: "أحمد",
                invoiceNumber: "SALE-100",
                sequence: 1,
                dueDate: new DateTime(2026, 9, 15),
                amount: 30m,
                paid: 10m),
            TestData.DueReportItem(
                customerName: "محمد",
                invoiceNumber: "SALE-200",
                sequence: 2,
                dueDate: new DateTime(2026, 9, 2),
                amount: 25m,
                status: "متأخر"));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetDashboardQuery, DashboardDto>(TestData.Dashboard());
                s.Returns<GetInstallmentDueReportQuery, InstallmentDueReportDto>(report);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".kpi-strip")));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "عرض").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("tfoot")));
        var dueCard = cut.FindAll(".app-card").First(c => c.TextContent.Contains("العملاء المطلوب منهم سداد الأقساط"));
        Assert.Equal(2, dueCard.QuerySelectorAll("tbody tr").Length);
        Assert.Contains("أحمد", dueCard.TextContent);
        Assert.Contains("SALE-100", dueCard.TextContent);
        Assert.Contains("15/09/2026", dueCard.TextContent);
        Assert.Contains("متأخر", dueCard.TextContent);
        Assert.Contains("45.00 ج.م.", dueCard.QuerySelector("tfoot").TextContent);
        Assert.Contains("20.00 ج.م.", dueCard.TextContent);

        sender.Verify(m => m.Send(
            It.Is<GetInstallmentDueReportQuery>(q => q.From <= q.To),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Reports_InventoryCard_AlwaysVisible()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetDashboardQuery, DashboardDto>(TestData.Dashboard()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".kpi-strip")));
        var inventoryCard = cut.FindAll(".app-card").First(c => c.TextContent.Contains("جرد الأصناف على مستوى المخازن"));
        Assert.Contains("عرض الجرد", inventoryCard.TextContent);
        Assert.Contains("تصدير PDF", inventoryCard.TextContent);
    }

    [Fact]
    public void Reports_Inventory_LoadAndRenderMatrix()
    {
        var wh1 = Guid.NewGuid();
        var wh2 = Guid.NewGuid();
        var item = TestData.InventoryItem(
            code: "INV-1",
            name: "صنف الجرد",
            stocks: new[]
            {
                TestData.InventoryItemWarehouse(wh1, qty: 80, available: 70),
                TestData.InventoryItemWarehouse(wh2, qty: 20, available: 20),
            });
        var inventory = TestData.Inventory(item);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetDashboardQuery, DashboardDto>(TestData.Dashboard());
                s.Returns<GetInventoryByWarehouseQuery, InventoryByWarehouseDto>(inventory);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Reports>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".kpi-strip")));

        var inventoryCard = cut.FindAll(".app-card").First(c => c.TextContent.Contains("جرد الأصناف على مستوى المخازن"));
        inventoryCard.QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "عرض الجرد").Click();

        cut.WaitForAssertion(() => Assert.Contains(
            "تم تحميل الجرد",
            cut.FindAll(".app-card").First(c => c.TextContent.Contains("جرد الأصناف")).TextContent));
        var table = cut.FindAll(".app-card").First(c => c.TextContent.Contains("جرد الأصناف")).QuerySelector("table");
        Assert.NotNull(table);
        var headers = table!.QuerySelectorAll("th").Select(th => th.TextContent).ToList();
        Assert.Contains("كود", headers);
        Assert.Contains("الصنف", headers);
        Assert.Contains("إجمالي الكمية", headers);
        var firstRowCells = table.QuerySelectorAll("tbody tr").First().QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Contains("INV-1", firstRowCells);
        Assert.Contains("صنف الجرد", firstRowCells);

        sender.Verify(m => m.Send(It.IsAny<GetInventoryByWarehouseQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
