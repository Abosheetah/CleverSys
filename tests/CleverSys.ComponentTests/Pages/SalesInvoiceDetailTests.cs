using Bunit;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SalesInvoiceDetailTests
{
    private static (Guid InvoiceId, Mock<ISender> Sender, BunitContext Ctx, IRenderedComponent<CleverSys.App.Components.Pages.SalesInvoiceDetail> Cut) Render(
        Action<Mock<ISender>>? sender = null)
    {
        var invoiceId = Guid.NewGuid();
        var (ctx, senderMock, _) = ComponentTestFactory.Create(sender: s =>
        {
            s.Returns<GetSalesInvoiceQuery, SalesInvoiceDto>(
                TestData.SalesInvoiceDto(id: invoiceId, items: new[]
                {
                    TestData.SalesInvoiceItem(),
                    TestData.SalesInvoiceItem(name: "مياه", quantity: 5m, price: 15m),
                }));
            s.Returns<ListSalesReturnsQuery, PagedResult<SalesReturnDto>>(TestData.PageOf(new List<SalesReturnDto>()));
            s.Returns<CreateSalesReturnCommand, SalesReturnDto>(TestData.SalesReturn());
            s.Fails<GetInstallmentPlanQuery, InstallmentPlanDto>("لا توجد خطة تقسيط.");
            sender?.Invoke(s);
        });
        var cut = ctx.Render<CleverSys.App.Components.Pages.SalesInvoiceDetail>(
            parameters => parameters.Add(p => p.Id, invoiceId));
        return (invoiceId, senderMock, ctx, cut);
    }

    [Fact]
    public void Detail_LoadsInvoice_ShowsHeaderItemsAndEmptyReturns()
    {
        var (invoiceId, _, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.Contains("فاتورة البيع SALE-100", cut.Markup));

        Assert.Equal(2, cut.FindAll("tbody tr").Count);
        Assert.Contains("شامبو", cut.Find("tbody").TextContent);
        Assert.Contains("مياه", cut.Find("tbody").TextContent);

        Assert.Contains("لا توجد مردودات مسجلة على هذه الفاتورة بعد.", cut.Find(".empty-card").TextContent);
    }

    [Fact]
    public void Detail_LoadFailure_ShowsError()
    {
        var invoiceId = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetSalesInvoiceQuery, SalesInvoiceDto>("الفاتورة غير موجودة."));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SalesInvoiceDetail>(
            parameters => parameters.Add(p => p.Id, invoiceId));

        cut.WaitForAssertion(() => Assert.Contains("الفاتورة غير موجودة.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Detail_EnterReturnQtyAndNote_SendsCreateReturnCommand()
    {
        var (invoiceId, sender, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("input.return-qty").Count));

        cut.Find("input.return-qty").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "2" });
        cut.Find("textarea.return-note").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "تلف أثناء النقل" });
        cut.WaitForAssertion(() => Assert.Contains("40.00 ج.م.", cut.Find(".tt-row").TextContent));

        cut.Find(".btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("تم تسجيل المردود", cut.Find(".alert-success").TextContent));

        sender.Verify(m => m.Send(It.Is<CreateSalesReturnCommand>(c =>
            c.SalesInvoiceId == invoiceId
            && c.Notes == "تلف أثناء النقل"
            && c.Items.Count == 1
            && c.Items[0].Quantity == 2m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Detail_ReturnExceedsSold_IsClampedToSoldQuantity()
    {
        var (invoiceId, sender, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("input.return-qty").Count));

        cut.Find("input.return-qty").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "999" });
        cut.WaitForAssertion(() => Assert.Contains("40.00 ج.م.", cut.Find(".tt-row").TextContent));
    }

    [Fact]
    public void Detail_NoReturnQty_DisablesButton()
    {
        var (_, _, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".btn-primary")));

        Assert.NotNull(cut.Find(".btn-primary").GetAttribute("disabled"));
    }

    [Fact]
    public void Detail_WithReturnedAmount_ShowsReturnedLine()
    {
        var invoiceId = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetSalesInvoiceQuery, SalesInvoiceDto>(
                    TestData.SalesInvoiceDto(id: invoiceId, total: 50m, paid: 30m, returned: 20m,
                        items: new[] { TestData.SalesInvoiceItem() }));
                s.Returns<ListSalesReturnsQuery, PagedResult<SalesReturnDto>>(
                    TestData.PageOf(new List<SalesReturnDto> { TestData.SalesReturn() }));
                s.Fails<GetInstallmentPlanQuery, InstallmentPlanDto>("لا توجد خطة تقسيط.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SalesInvoiceDetail>(
            parameters => parameters.Add(p => p.Id, invoiceId));

        cut.WaitForAssertion(() => Assert.Contains("المردودات", cut.Find(".kv-grid").TextContent));
        Assert.Contains("-20.00 ج.م.", cut.Find(".kv-grid").TextContent);
    }

    [Fact]
    public void Detail_WithoutReturns_OmitsReturnedLine()
    {
        var (_, _, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.Contains("فاتورة البيع SALE-100", cut.Markup));

        Assert.DoesNotContain("المردودات", cut.Find(".kv-grid").TextContent);
    }

    [Fact]
    public void Detail_ServerError_ShowsErrorKeepsForm()
    {
        var invoiceId = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
s.Returns<GetSalesInvoiceQuery, SalesInvoiceDto>(
                    TestData.SalesInvoiceDto(id: invoiceId, items: new[] { TestData.SalesInvoiceItem() }));
                s.Returns<ListSalesReturnsQuery, PagedResult<SalesReturnDto>>(TestData.PageOf(new List<SalesReturnDto>()));
                s.Fails<CreateSalesReturnCommand, SalesReturnDto>("الكمية المرتجعة تتجاوز المتاح.");
                s.Fails<GetInstallmentPlanQuery, InstallmentPlanDto>("لا توجد خطة تقسيط.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SalesInvoiceDetail>(
            parameters => parameters.Add(p => p.Id, invoiceId));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("input.return-qty")));

        cut.Find("input.return-qty").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1" });
        cut.Find("textarea.return-note").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "بضاعة تالفة" });
        cut.Find(".btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("الكمية المرتجعة تتجاوز المتاح.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Detail_WithInstallmentPlan_RendersScheduleSection()
    {
        var plan = TestData.InstallmentPlan(
            invoiceNumber: "SALE-100",
            customerName: "أحمد",
            down: 20m,
            financed: 80m,
            installments: new[]
            {
                TestData.Installment(1, amount: 20m),
                TestData.Installment(2, amount: 20m),
                TestData.Installment(3, amount: 20m),
                TestData.Installment(4, amount: 20m),
            });
        var (_, _, _, cut) = Render(
            sender: s => s.Returns<GetInstallmentPlanQuery, InstallmentPlanDto>(plan));

        cut.WaitForAssertion(() => Assert.Contains("SALE-100", cut.Find(".inst-plan-card").TextContent));
        Assert.Contains("80.00 ج.م.", cut.Find(".inst-plan-card").TextContent);
        Assert.Equal(4, cut.FindAll(".inst-plan-card tbody tr").Count);
    }

    [Fact]
    public void Detail_PrintReceipt_EnqueuesSaleReceiptReprint()
    {
        var (invoiceId, sender, _, cut) = Render(
            sender: s => s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob()));
        cut.WaitForAssertion(() => Assert.Contains("فاتورة البيع SALE-100", cut.Markup));

        cut.FindAll("button.btn-outline").First(b => b.TextContent.Contains("طباعة الإيصال")).Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && c.DocumentId == invoiceId
            && c.IsReprint), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Detail_PrintReturn_EnqueuesSalesReturnJob()
    {
        var ret = TestData.SalesReturn();
        var (_, sender, _, cut) = Render(
            sender: s =>
            {
                s.Returns<ListSalesReturnsQuery, PagedResult<SalesReturnDto>>(
                    TestData.PageOf(new List<SalesReturnDto> { ret }));
                s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob());
            });
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll(".ticket-line button.btn-outline").First(b => b.TextContent.Contains("طباعة")).Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SalesReturn
            && c.DocumentId == ret.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Detail_PreviewReceipt_ShowsModalWithReceiptText()
    {
        var (_, _, _, cut) = Render();
        cut.WaitForAssertion(() => Assert.Contains("فاتورة البيع SALE-100", cut.Markup));

        cut.FindAll("button.btn-outline").First(b => b.TextContent.Contains("معاينة الإيصال")).Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".modal-title")));
        Assert.Contains("معاينة الإيصال", cut.Find(".modal-title").TextContent);
        Assert.Contains("معاينة تجريبية للإيصال", cut.Find(".receipt-ticket").TextContent);
        Assert.Contains("القالب: إيصال حراري 58 مم", cut.Find(".modal-body").TextContent);
    }

    [Fact]
    public void Detail_PreviewThenConfirm_EnqueuesSaleReceiptReprint()
    {
        var (invoiceId, sender, _, cut) = Render(
            sender: s => s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob()));
        cut.WaitForAssertion(() => Assert.Contains("فاتورة البيع SALE-100", cut.Markup));

        cut.FindAll("button.btn-outline").First(b => b.TextContent.Contains("معاينة الإيصال")).Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".modal-title")));

        cut.Find(".modal-foot .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && c.DocumentId == invoiceId
            && c.IsReprint), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Detail_PreviewReturnThenConfirm_EnqueuesSalesReturnJob()
    {
        var ret = TestData.SalesReturn();
        var (_, sender, _, cut) = Render(
            sender: s =>
            {
                s.Returns<ListSalesReturnsQuery, PagedResult<SalesReturnDto>>(
                    TestData.PageOf(new List<SalesReturnDto> { ret }));
                s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob());
            });
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll(".ticket-line button.btn-outline").First(b => b.TextContent.Contains("معاينة")).Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".modal-title")));

        cut.Find(".modal-foot .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SalesReturn
            && c.DocumentId == ret.Id), It.IsAny<CancellationToken>()), Times.Once);
    }
}