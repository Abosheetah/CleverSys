using Bunit;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Reports;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

/// <summary>
/// فحوصات عرض التكلفة والهامش وصلاحية الرؤية (أدمن مقابل كاشير)
/// وشاشة ربح الصنف — التكلفة والهامش للأدمن/المالك بس.
/// </summary>
public class ItemCostVisibilityTests
{
    private static ItemListItemDto ItemWithAverageCost(decimal averageCost) =>
        new(Guid.NewGuid(), "1001", "شامبو", "62910", "أصناف عامة", "سامسونج",
            10m, 20m, null, 50m, 50m, false, false, true, averageCost);

    private static Mock<ISender> WithItems(Mock<ISender> sender, params ItemListItemDto[] items)
    {
        sender.Returns<ListCategoriesQuery, IReadOnlyList<CategoryCoverDto>>(
            new List<CategoryCoverDto> { TestData.CategoryCover("أصناف عامة", items.Length) });
        sender.Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(items));
        return sender;
    }

    private static ItemProfitReportDto ProfitReport() =>
        new(DateTime.UtcNow, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15),
            200m, 120m, 80m, 40m,
            1m, 20m, 12m, 8m,
            180m, 108m, 72m, 40m,
            new List<ItemProfitRowDto>
            {
                new(Guid.NewGuid(), "1001", "شامبو", "قطعة", 10m, 200m, 120m, 80m, 40m,
                    1m, 20m, 12m, 180m, 108m, 72m, 40m),
            });

    [Fact]
    public void Items_AdminSeesAverageCostAndMargin()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => WithItems(s, ItemWithAverageCost(12.5m)),
            user: u => u.Setup(x => x.HasPermission(SystemPermission.ViewItemCost)).Returns(true));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".cost-strip")));

        var strip = cut.Find(".cost-strip");
        Assert.Equal(2, strip.QuerySelectorAll(".cost-cell").Length);
        Assert.Contains("متوسط التكلفة", strip.TextContent);
        Assert.Contains("هامش الربح", strip.TextContent);

        var values = cut.FindAll(".cost-value").Select(v => v.TextContent.Trim()).ToList();
        Assert.Contains("12.50", values);
        Assert.Contains("37.5%", values);
    }

    [Fact]
    public void Items_CashierWithoutCostPermission_SeesNoCostOrMargin()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => WithItems(s, ItemWithAverageCost(12.5m)),
            user: u => u.Setup(x => x.HasPermission(It.IsAny<SystemPermission>())).Returns(false));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".data-card")));

        Assert.Empty(cut.FindAll(".cost-strip"));
        Assert.Empty(cut.FindAll(".cost-value"));
        Assert.DoesNotContain("متوسط التكلفة", cut.Markup);
        Assert.DoesNotContain("هامش الربح", cut.Markup);
    }

    [Fact]
    public void Items_Admin_UncostedItemShowsPlaceholder()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => WithItems(s, ItemWithAverageCost(0m)),
            user: u => u.Setup(x => x.HasPermission(SystemPermission.ViewItemCost)).Returns(true));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".cost-strip")));

        Assert.Contains("غير محدّثة", cut.Find(".cost-strip").TextContent);
        Assert.Contains("—", cut.FindAll(".cost-value").Select(v => v.TextContent.Trim()));
        Assert.NotEmpty(cut.FindAll(".cost-value.muted"));
    }

    [Fact]
    public void ProfitReport_Admin_ShowsCostProfitAndMarginRow()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetItemProfitReportQuery, ItemProfitReportDto>(ProfitReport()),
            user: u => u.Setup(x => x.HasPermission(SystemPermission.ViewItemCost)).Returns(true));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemProfitReport>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("tbody tr")));

        var cells = cut.Find("tbody tr").QuerySelectorAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal(14, cells.Count);
        Assert.Contains("شامبو", cells[0]);
        Assert.Equal("120.00", cells[4]);
        Assert.Equal("80.00", cells[5]);
        Assert.Equal("40.0%", cells[6]);

        // المرتجعات في أعمدة لوحدها، والصافي بعدها.
        Assert.Equal("1.00", cells[7]);
        Assert.Equal("20.00", cells[8]);
        Assert.Equal("12.00", cells[9]);
        Assert.Equal("180.00", cells[10]);
        Assert.Equal("108.00", cells[11]);
        Assert.Equal("72.00", cells[12]);
        Assert.Equal("40.0%", cells[13]);
    }

    [Fact]
    public void ProfitReport_Cashier_IsDeniedAndQueryNotCalled()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            user: u => u.Setup(x => x.HasPermission(It.IsAny<SystemPermission>())).Returns(false));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemProfitReport>();
        cut.WaitForAssertion(() => Assert.Contains("غير مسموح", cut.Markup));

        Assert.Empty(cut.FindAll("tbody tr"));
        sender.Verify(m => m.Send(It.IsAny<GetItemProfitReportQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
