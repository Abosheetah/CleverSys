using Bunit;
using CleverSys.Application.Features.Accounts;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class AccountsChartTests
{
    [Fact]
    public async Task AccountsChart_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<List<AccountListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListAccountsQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountsChart>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<List<AccountListItemDto>>.Success(new List<AccountListItemDto>()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".chart-tree"));
    }

    [Fact]
    public void AccountsChart_RootsGroupChildren_WithLocalizedTypeLabels()
    {
        var cash = TestData.Account(name: "خزينة", code: "1000", type: AccountType.Asset);
        var bank = TestData.Account(name: "بنك", code: "1001", type: AccountType.Asset, parentId: cash.Id);
        var supplies = TestData.Account(name: "موردون", code: "2000", type: AccountType.Liability);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListAccountsQuery, List<AccountListItemDto>>(
                new List<AccountListItemDto> { cash, bank, supplies }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountsChart>();

        var groups = cut.FindAll(".chart-group");
        Assert.Equal(2, groups.Count);

        Assert.Equal("خزينة", groups[0].QuerySelector(".chart-root .chart-name")!.TextContent);
        Assert.Equal("1000", groups[0].QuerySelector(".chart-root .chart-code")!.TextContent);
        Assert.Equal("أصل", groups[0].QuerySelector(".chart-root .chart-type")!.TextContent);

        var child = groups[0].QuerySelector(".chart-child")!;
        Assert.Equal("بنك", child.QuerySelector(".chart-name")!.TextContent);
        Assert.Equal("1001", child.QuerySelector(".chart-code")!.TextContent);

        Assert.Equal("موردون", groups[1].QuerySelector(".chart-name")!.TextContent);
        Assert.Equal("خصم", groups[1].QuerySelector(".chart-type")!.TextContent);
    }

    [Fact]
    public void AccountsChart_Empty_ShowsNoGroups()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListAccountsQuery, List<AccountListItemDto>>(new List<AccountListItemDto>()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountsChart>();

        Assert.Empty(cut.FindAll(".chart-group"));
    }

    [Fact]
    public void AccountsChart_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListAccountsQuery, List<AccountListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountsChart>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }
}
