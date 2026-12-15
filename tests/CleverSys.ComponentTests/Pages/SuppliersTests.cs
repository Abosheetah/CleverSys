using Bunit;
using CleverSys.Application.Features.Suppliers;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SuppliersTests
{
    [Fact]
    public async Task Suppliers_InitialLoading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<SupplierListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListSuppliersQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<SupplierListItemDto>>.Success(TestData.PageOf(new List<SupplierListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Suppliers_LoadSuccess_RendersRowsWithLocalizedTypeAndStatus()
    {
        var wholesale = TestData.Supplier(name: "مؤسسة الهدى", code: "SUP01", type: "Wholesale", active: true);
        var local = TestData.Supplier(name: "مصنع الأمل", code: "SUP02", type: "Local", active: false);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSuppliersQuery, PagedResult<SupplierListItemDto>>(
                TestData.PageOf(new List<SupplierListItemDto> { wholesale, local })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        Assert.Contains("مؤسسة الهدى", rows[0].TextContent);
        Assert.Contains("الهدى التجارية", rows[0].TextContent);
        Assert.Contains("SUP01", rows[0].TextContent);
        Assert.Equal("تاجر جملة", rows[0].QuerySelectorAll("td")[1].TextContent);
        Assert.Contains("0201234567", rows[0].TextContent);
        Assert.Contains(wholesale.CreditLimit.ToString("N2"), rows[0].TextContent);
        Assert.Equal("نشط", rows[0].QuerySelector(".badge-ok")!.TextContent);
        var link = rows[0].QuerySelector("a[href=\"supplier-ledger/" + wholesale.Id + "\"]");
        Assert.NotNull(link);
        Assert.Contains("كشف حساب", link!.TextContent);

        Assert.Equal("محلي", rows[1].QuerySelectorAll("td")[1].TextContent);
        Assert.NotNull(rows[1].QuerySelector(".badge-muted"));
        Assert.Equal("غير نشط", rows[1].QuerySelector(".badge-muted")!.TextContent);
    }

    [Fact]
    public void Suppliers_Row_HasStatementLinkToLedgerPage()
    {
        var wholesale = TestData.Supplier(name: "مؤسسة الهدى", code: "SUP01", active: true);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSuppliersQuery, PagedResult<SupplierListItemDto>>(
                TestData.PageOf(new List<SupplierListItemDto> { wholesale })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        var link = cut.Find("tbody tr a[href=\"supplier-ledger/" + wholesale.Id + "\"]");
        Assert.Equal("كشف حساب", link.TextContent);
    }

    [Fact]
    public void Suppliers_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSuppliersQuery, PagedResult<SupplierListItemDto>>(
                TestData.PageOf(new List<SupplierListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        Assert.Contains("لا يوجد موردون بعد. أضِف أول مورد لبدء إدارة المشتريات.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Suppliers_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListSuppliersQuery, PagedResult<SupplierListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Suppliers_TypingSearch_SendsSearchQuery()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSuppliersQuery, PagedResult<SupplierListItemDto>>(
                TestData.PageOf(new List<SupplierListItemDto> { TestData.Supplier() })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Suppliers>();

        cut.Find("input.toolbar-search-input").Input("الهدى");

        sender.Verify(
            m => m.Send(It.Is<ListSuppliersQuery>(q => q.Search == "الهدى"), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
