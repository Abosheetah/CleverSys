using Bunit;
using CleverSys.Application.Features.Expenses;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ExpensesTests
{
    [Fact]
    public async Task Expenses_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<ExpenseListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListExpensesQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Expenses>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<ExpenseListItemDto>>.Success(TestData.PageOf(new List<ExpenseListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Expenses_Rows_RenderAllColumns()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListExpensesQuery, PagedResult<ExpenseListItemDto>>(
                TestData.PageOf(new List<ExpenseListItemDto>
                {
                    TestData.Expense(description: "فواتير كهرباء", typeName: "كهرباء", amount: 150m),
                    TestData.Expense(description: "إيجار المخزن", typeName: "إيجار", amount: 5000m),
                })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Expenses>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        Assert.Contains("فواتير كهرباء", rows[0].TextContent);
        Assert.Equal("كهرباء", rows[0].QuerySelectorAll("td")[1].TextContent);
        Assert.Equal("150.00 ج.م.", rows[0].QuerySelectorAll("td")[2].TextContent);
        Assert.Equal("2026-09-14", rows[0].QuerySelectorAll("td")[3].TextContent);

        Assert.Equal("5,000.00 ج.م.", rows[1].QuerySelectorAll("td")[2].TextContent);
    }

    [Fact]
    public void Expenses_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListExpensesQuery, PagedResult<ExpenseListItemDto>>(
                TestData.PageOf(new List<ExpenseListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Expenses>();

        Assert.Contains("لا توجد مصاريف في هذه الفترة.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Expenses_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListExpensesQuery, PagedResult<ExpenseListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Expenses>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Expenses_ChangingDateFilters_ReloadsWithParsedRange()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListExpensesQuery, PagedResult<ExpenseListItemDto>>(
                TestData.PageOf(new List<ExpenseListItemDto> { TestData.Expense() })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Expenses>();

        var dates = cut.FindAll("input[type=date]");
        dates[0].Change("2026-09-01");
        dates[1].Change("2026-09-30");

        sender.Verify(m => m.Send(It.Is<ListExpensesQuery>(q =>
            q.From == new DateTime(2026, 9, 1) && q.To == new DateTime(2026, 9, 30)),
            It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }
}
