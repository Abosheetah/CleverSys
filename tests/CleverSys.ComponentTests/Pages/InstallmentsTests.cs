using Bunit;
using CleverSys.Application.Features.Installments;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class InstallmentsTests
{
    [Fact]
    public async Task Installments_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<InstallmentPlanListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListInstallmentPlansQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Installments>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<InstallmentPlanListItemDto>>.Success(
            TestData.PageOf(new List<InstallmentPlanListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Installments_Rows_RenderPlanFiguresAndLinks()
    {
        var active = TestData.InstallmentListItem(
            id: Guid.NewGuid(),
            invoiceNumber: "SALE-001",
            customerName: "أحمد",
            down: 50m,
            financed: 150m,
            totalPaid: 40m,
            paidCount: 2,
            overdueCount: 1,
            pendingCount: 4);
        var overdue = TestData.InstallmentListItem(
            invoiceNumber: "SALE-002",
            customerName: "محمود",
            overdueCount: 2);
        var completed = TestData.InstallmentListItem(
            invoiceNumber: "SALE-003",
            completed: true,
            paidCount: 4,
            totalPaid: 80m,
            pendingCount: 0);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListInstallmentPlansQuery, PagedResult<InstallmentPlanListItemDto>>(
                TestData.PageOf(new List<InstallmentPlanListItemDto> { active, overdue, completed })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Installments>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(3, rows.Count);

        Assert.Contains("SALE-001", rows[0].TextContent);
        Assert.Contains("أحمد", rows[0].TextContent);
        Assert.Contains("150.00", rows[0].TextContent);
        Assert.Contains("1 متأخر", rows[0].TextContent);

        Assert.Contains("SALE-002", rows[1].TextContent);
        Assert.Contains("2 متأخر", rows[1].TextContent);

        Assert.Contains("SALE-003", rows[2].TextContent);
        Assert.Contains("مكتملة", rows[2].TextContent);

        var link = cut.Find("tbody tr a");
        Assert.Equal("فتح", link.TextContent);
        Assert.Equal($"installments/{active.Id}", link.GetAttribute("href"));
    }

    [Fact]
    public void Installments_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListInstallmentPlansQuery, PagedResult<InstallmentPlanListItemDto>>(
                TestData.PageOf(new List<InstallmentPlanListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Installments>();

        Assert.Contains("لا توجد خطط تقسيط بعد", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Installments_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListInstallmentPlansQuery, PagedResult<InstallmentPlanListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Installments>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }
}
