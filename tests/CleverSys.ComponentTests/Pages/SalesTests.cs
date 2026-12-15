using Bunit;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SalesTests
{
    [Fact]
    public async Task Sales_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<SalesInvoiceListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListSalesInvoicesQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PagedResult<SalesInvoiceListItemDto>>.Success(TestData.PageOf(new List<SalesInvoiceListItemDto>())));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find("table"));
    }

    [Fact]
    public void Sales_Rows_RenderPaymentRemainingAndStatus()
    {
        var cash = TestData.SalesInvoice(number: "SALE-001", paymentType: PaymentType.Cash, total: 200m, paid: 200m);
        var credit = TestData.SalesInvoice(number: "SALE-002", paymentType: PaymentType.Credit, total: 150m, paid: 30m, customer: "أحمد");
        var mixed = TestData.SalesInvoice(number: "SALE-003", paymentType: PaymentType.Mixed, status: InvoiceStatus.Void, total: 100m, paid: 60m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto> { cash, credit, mixed })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        var rows = cut.FindAll("tbody tr");
        Assert.Equal(3, rows.Count);

        Assert.Contains("SALE-001", rows[0].TextContent);
        Assert.Equal("كاش", rows[0].QuerySelectorAll("td")[4].TextContent);
        Assert.Equal("0", rows[0].QuerySelector(".text-ok")!.TextContent);
        Assert.Equal("مسجلة", rows[0].QuerySelector(".badge-ok")!.TextContent);

        Assert.Equal("أحمد", rows[1].QuerySelectorAll("td")[2].TextContent);
        Assert.Equal("آجل", rows[1].QuerySelectorAll("td")[4].TextContent);
        Assert.Equal("150.00", rows[1].QuerySelectorAll("td")[5].TextContent);
        Assert.Equal("120.00", rows[1].QuerySelector(".text-danger")!.TextContent);

        Assert.Equal("مدفوع جزئياً", rows[2].QuerySelectorAll("td")[4].TextContent);
        Assert.Equal("ملغية", rows[2].QuerySelector(".badge-muted")!.TextContent);
    }

    [Fact]
    public void Sales_CashInvoiceWitoutCustomer_ShowsCashLabel()
    {
        var cash = TestData.SalesInvoice(number: "SALE-001", paymentType: PaymentType.Cash, total: 100m, paid: 100m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto> { cash })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        Assert.Equal("كاش", cut.Find("tbody td:nth-child(3)").TextContent);
    }

    [Fact]
    public void Sales_WithReturnedAmount_ShowsReturnedAndReducedRemaining()
    {
        var inv = TestData.SalesInvoice(number: "SALE-001", total: 200m, paid: 100m, returned: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto> { inv })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        var returnedCell = cut.Find("tbody tr td:nth-child(7)");
        Assert.Equal("-50.00", returnedCell.TextContent.Trim());
        Assert.Equal("50.00", cut.Find("tbody tr td:nth-child(9)").TextContent.Trim());
    }

    [Fact]
    public void Sales_WithoutReturns_ShowsPlaceholder()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto> { TestData.SalesInvoice(number: "SALE-001") })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        Assert.Equal("—", cut.Find("tbody tr td:nth-child(7)").TextContent.Trim());
    }

    [Fact]
    public void Sales_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto>())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        Assert.Contains("لا توجد فواتير بيع بعد. ابدأ أول فاتورة من نقطة البيع.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Sales_Row_HasOpenLinkToInvoiceDetail()
    {
        var inv = TestData.SalesInvoice(number: "SALE-001");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                TestData.PageOf(new List<SalesInvoiceListItemDto> { inv })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        var link = cut.Find("tbody tr .btn-outline");
        Assert.Equal("فتح", link.TextContent);
        Assert.Equal($"sales/{inv.Id}", link.GetAttribute("href"));
    }

    [Fact]
    public void Sales_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>("فشل الاتصال"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        Assert.Contains("فشل الاتصال", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Sales_PrintButton_EnqueuesSaleReceiptJob()
    {
        var inv = TestData.SalesInvoice(number: "SALE-001");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                    TestData.PageOf(new List<SalesInvoiceListItemDto> { inv }));
                s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob(number: "SALE-001"));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.print-btn")));
        cut.Find("button.print-btn").Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".form-msg").TextContent));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && c.DocumentId == inv.Id
            && !c.IsReprint), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Sales_PrintFailure_ShowsError()
    {
        var inv = TestData.SalesInvoice(number: "SALE-001");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
                    TestData.PageOf(new List<SalesInvoiceListItemDto> { inv }));
                s.Fails<EnqueuePrintJobCommand, PrintJobDto>("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Sales>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.print-btn")));
        cut.Find("button.print-btn").Click();

        cut.WaitForAssertion(() => Assert.Contains("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.", cut.Find(".form-msg").TextContent));
    }
}
