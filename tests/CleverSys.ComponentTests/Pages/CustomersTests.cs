using Bunit;
using CleverSys.Application.Features.Customers;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CustomersTests
{
    [Fact]
    public async Task Customers_InitialLoading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<CustomerListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListCustomersQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<CustomerListItemDto>>.Success(TestData.PageOf(new List<CustomerListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Customers_LoadSuccess_RendersActiveAndInactiveRows()
    {
        var active = TestData.Customer(name: "أحمد", code: "CUS01", company: "شركة النور", type: "Retail", active: true);
        var inactive = TestData.Customer(name: "محمود", code: "CUS02", company: "الرياض", type: "Wholesale", active: false);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto> { active, inactive })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        Assert.Contains("أحمد", rows[0].TextContent);
        Assert.Contains("شركة النور", rows[0].TextContent);
        Assert.Contains("CUS01", rows[0].TextContent);
        Assert.Contains("تجزئة", rows[0].TextContent);
        Assert.Contains("01000000000", rows[0].TextContent);
        Assert.Contains(active.CreditLimit.ToString("N2"), rows[0].TextContent);
        Assert.Equal("نشط", rows[0].QuerySelector(".badge-ok")!.TextContent);
        Assert.Null(rows[0].QuerySelector(".badge-muted"));

        Assert.Contains("محمود", rows[1].TextContent);
        Assert.Equal("جملة", rows[1].QuerySelectorAll("td")[1].TextContent);
        Assert.NotNull(rows[1].QuerySelector(".badge-muted"));
        Assert.Null(rows[1].QuerySelector(".badge-ok"));
    }

    [Fact]
    public void Customers_LoadSuccess_ShowsOutstandingBalance()
    {
        var owing = TestData.Customer(name: "أحمد", balance: 1250.5m);
        var settled = TestData.Customer(name: "محمود", balance: 0m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto> { owing, settled })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        var headers = cut.FindAll("thead th").Select(h => h.TextContent).ToList();
        Assert.Contains("المديونية", headers);

        var due = cut.Find(".badge-due");
        Assert.Contains("عليه 1,250.50 ج.م.", due.TextContent);

        var zero = cut.FindAll("tbody tr")[1].QuerySelectorAll("td")[4];
        Assert.Contains("0.00", zero.TextContent);
    }

    [Fact]
    public void Customers_LoadSuccess_HasLedgerLinks()
    {
        var c = TestData.Customer();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto> { c })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        var ledger = cut.Find("a[href*='customer-ledger/']");
        Assert.Equal($"customer-ledger/{c.Id}", ledger.GetAttribute("href"));
        Assert.Equal("كشف حساب", ledger.TextContent);
    }

    [Fact]
    public void Customers_Empty_SearchesNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        Assert.Contains("لا يوجد عملاء بعد. أضِف أول عميل.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Customers_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListCustomersQuery, PagedResult<CustomerListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Customers_TypingSearch_SendsSearchQuery()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto> { TestData.Customer() })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        cut.Find("input.toolbar-search-input").Input("أحمد");

        sender.Verify(
            m => m.Send(It.Is<ListCustomersQuery>(q => q.Search == "أحمد"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Customers_EnterKey_RefreshesSearch()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
                TestData.PageOf(new List<CustomerListItemDto> { TestData.Customer() })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Customers>();

        cut.Find("input.toolbar-search-input").Input("أحمد");
        cut.Find("input.toolbar-search-input")
           .KeyUp(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        sender.Verify(
            m => m.Send(It.Is<ListCustomersQuery>(q => q.Search == "أحمد"), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }
}
