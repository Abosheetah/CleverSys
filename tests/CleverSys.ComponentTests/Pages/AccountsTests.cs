using Bunit;
using CleverSys.Application.Features.Accounts;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class AccountsTests
{
    [Fact]
    public async Task Accounts_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<JournalEntryListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListJournalEntriesQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Accounts>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<JournalEntryListItemDto>>.Success(TestData.PageOf(new List<JournalEntryListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Accounts_Rows_RenderTotalsAndLinesCount()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListJournalEntriesQuery, PagedResult<JournalEntryListItemDto>>(
                TestData.PageOf(new List<JournalEntryListItemDto>
                {
                    TestData.JournalEntry(number: "J-100", description: "قيد افتتاحي", debit: 1000m, credit: 1000m),
                    TestData.JournalEntry(number: "J-101", description: "تسوية نقدية", debit: 250m, credit: 250m),
                })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Accounts>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        Assert.Contains("J-100", rows[0].TextContent);
        Assert.Equal("قيد يدوي", rows[0].QuerySelectorAll("td")[1].TextContent);
        Assert.Equal("1,000.00", rows[0].QuerySelectorAll("td")[2].TextContent);
        Assert.Equal("1,000.00", rows[0].QuerySelectorAll("td")[3].TextContent);
        Assert.Contains("2 خطوط", rows[0].TextContent);
        Assert.Equal("2026-09-14", rows[0].QuerySelectorAll("td")[5].TextContent);

        Assert.Equal("250.00", rows[1].QuerySelectorAll("td")[2].TextContent);
    }

    [Fact]
    public void Accounts_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListJournalEntriesQuery, PagedResult<JournalEntryListItemDto>>(
                TestData.PageOf(new List<JournalEntryListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Accounts>();

        Assert.Contains("لا توجد قيود بعد — القيود تتولّد تلقائياً من عمليات الفواتير والسداد والمصروفات، أو من «قيد جديد» للمعالجات اليدوية.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Accounts_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListJournalEntriesQuery, PagedResult<JournalEntryListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Accounts>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }
}
