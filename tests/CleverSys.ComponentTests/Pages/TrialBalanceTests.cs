using Bunit;
using CleverSys.Application.Features.Reports;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class TrialBalanceTests
{
    [Fact]
    public async Task TrialBalance_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<TrialBalanceDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetTrialBalanceQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.TrialBalance>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<TrialBalanceDto>.Success(TestData.TrialBalance()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void TrialBalance_Balanced_RendersLinesAndTotals()
    {
        var dto = TestData.TrialBalance(
            debit: 1000m,
            credit: 1000m,
            ("1000", "خزينة", 1000m, 0m),
            ("2000", "رأس المال", 0m, 1000m));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetTrialBalanceQuery, TrialBalanceDto>(dto));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.TrialBalance>();

        Assert.Empty(cut.FindAll(".alert-error"));

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Equal("1000 — خزينة", rows[0].QuerySelectorAll("td")[0].TextContent);
        Assert.Equal("1,000.00", rows[0].QuerySelectorAll("td")[1].TextContent);
        Assert.Equal("—", rows[0].QuerySelectorAll("td")[2].TextContent);
        Assert.Equal("1,000.00", rows[1].QuerySelectorAll("td")[2].TextContent);

        var foot = cut.FindAll("tfoot th");
        Assert.Equal("1,000.00", foot[1].TextContent);
        Assert.Equal("1,000.00", foot[2].TextContent);
    }

    [Fact]
    public void TrialBalance_Unbalanced_ShowsAlertWithAmounts()
    {
        var dto = TestData.TrialBalance(
            debit: 1000m,
            credit: 900m,
            ("1000", "خزينة", 1000m, 0m));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetTrialBalanceQuery, TrialBalanceDto>(dto));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.TrialBalance>();

        Assert.Contains("الميزان غير متزن: المدين 1,000.00 مقابل الدائن 900.00.", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void TrialBalance_EmptyLines_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetTrialBalanceQuery, TrialBalanceDto>(TestData.TrialBalance()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.TrialBalance>();

        Assert.Contains("لا توجد قيود مرحّلة في هذه الفترة.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void TrialBalance_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetTrialBalanceQuery, TrialBalanceDto>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.TrialBalance>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }
}
