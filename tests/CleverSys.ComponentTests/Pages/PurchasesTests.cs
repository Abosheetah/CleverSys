using Bunit;
using CleverSys.Application.Features.Purchases;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PurchasesTests
{
    [Fact]
    public async Task Purchases_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<PurchaseInvoiceListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListPurchaseInvoicesQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Purchases>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<PurchaseInvoiceListItemDto>>.Success(TestData.PageOf(new List<PurchaseInvoiceListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Purchases_Rows_RenderPaymentRemainingAndStatus()
    {
        var posted = TestData.PurchaseInvoice(number: "PUR-001", total: 500m, paid: 500m);
        var credit = TestData.PurchaseInvoice(number: "PUR-002", paymentType: PaymentType.Credit, status: InvoiceStatus.Draft, total: 300m, paid: 100m, supplier: "شركة النور");
        var voided = TestData.PurchaseInvoice(number: "PUR-003", status: InvoiceStatus.Void, total: 100m, paid: 0m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListPurchaseInvoicesQuery, PagedResult<PurchaseInvoiceListItemDto>>(
                TestData.PageOf(new List<PurchaseInvoiceListItemDto> { posted, credit, voided })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Purchases>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(3, rows.Count);

        Assert.Contains("PUR-001", rows[0].TextContent);
        Assert.Equal("كاش", rows[0].QuerySelectorAll("td")[3].TextContent);
        Assert.Equal("500.00 ج.م.", rows[0].QuerySelectorAll("td")[4].TextContent);
        Assert.Equal("مرحّلة", rows[0].QuerySelector(".badge-ok")!.TextContent);

        Assert.Equal("شركة النور", rows[1].QuerySelectorAll("td")[2].TextContent);
        Assert.Equal("آجل", rows[1].QuerySelectorAll("td")[3].TextContent);
        Assert.Equal("200.00 ج.م.", rows[1].QuerySelectorAll("td")[5].TextContent);
        Assert.Equal("مسودة", rows[1].QuerySelector(".badge-info")!.TextContent);

        Assert.Equal("ملغاة", rows[2].QuerySelector(".badge-muted")!.TextContent);
    }

    [Fact]
    public void Purchases_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListPurchaseInvoicesQuery, PagedResult<PurchaseInvoiceListItemDto>>(
                TestData.PageOf(new List<PurchaseInvoiceListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Purchases>();

        Assert.Contains("لا توجد فواتير شراء بعد. أضِف أول فاتورة شراء.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Purchases_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListPurchaseInvoicesQuery, PagedResult<PurchaseInvoiceListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Purchases>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }
}
