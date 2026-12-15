using Bunit;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CreditNotesTests
{
    private const string PageTitle = "إشعارات الدائن";

    private static void WithData(
        Mock<ISender> sender,
        IReadOnlyList<SalesCreditNoteListItemDto>? notes = null,
        List<SalesInvoiceListItemDto>? invoices = null)
    {
        sender.Returns<ListCreditNotesQuery, IReadOnlyList<SalesCreditNoteListItemDto>>(
            notes ?? new List<SalesCreditNoteListItemDto>());
        sender.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
            TestData.PageOf(invoices ?? new List<SalesInvoiceListItemDto>
            {
                TestData.SalesInvoice(number: "SALE-001", customer: "أحمد"),
            }));
        sender.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
            TestData.PageOf(new List<CustomerListItemDto> { TestData.Customer() }));
    }

    [Fact]
    public void CreditNotes_OnInitialized_LoadsNotesAndAggregates()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesCreditNoteListItemDto>
        {
            TestData.CreditNoteListItem("CN-001", invoiceNumber: "SALE-001", customerName: "أحمد", total: 34.2m),
            TestData.CreditNoteListItem("CN-002", customerName: "علي", total: 30m),
        }));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        Assert.Contains(PageTitle, cut.Markup);
        Assert.Contains("1 فاتورة مرحّلة", cut.Markup);
        Assert.Contains("2 إشعار", cut.Markup);
        Assert.Contains("CN-001", cut.Markup);
        Assert.Contains("مرحَّل", cut.Markup);
        Assert.Contains("مفتوح", cut.Markup);

        sender.Verify(m => m.Send(It.IsAny<ListCreditNotesQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<ListSalesInvoicesQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<ListCustomersQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CreditNotes_RefundButton_OnlyForStandaloneOpenPostedNotes()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesCreditNoteListItemDto>
        {
            TestData.CreditNoteListItem("CN-001", invoiceNumber: "SALE-001", customerName: "أحمد"),
            TestData.CreditNoteListItem("CN-002", customerName: "علي"),
        }));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        var rowButtons = cut.FindAll("button.btn-sm.btn-outline");
        Assert.Equal(5, rowButtons.Count); // عكس (ربط فاتورة) + طباعة + رد نقدي + عكس (مستقل) + طباعة
        Assert.Contains("رد نقدي", rowButtons[2].TextContent);
    }

    [Fact]
    public void CreditNotes_NoNotes_ShowsEmptyState()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => WithData(s));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        Assert.Contains("لا توجد إشعارات دائن مسجلة.", cut.Markup);
        Assert.Empty(cut.FindAll("button.btn-sm.btn-outline"));
    }

    [Fact]
    public void CreditNotes_PostButton_DisabledUntilFormValid()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));
        sender.Returns<PostCreditNoteCommand, SalesCreditNoteDto>(TestData.CreditNoteResult());
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        Assert.NotNull(cut.Find("button.btn-primary").GetAttribute("disabled"));

        var invoice = TestData.SalesInvoice();
        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());

        var subTotal = cut.FindAll("input[type='number']")[1];
        subTotal.Change("0");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.btn-primary").GetAttribute("disabled")));

        subTotal = cut.FindAll("input[type='number']")[1];
        subTotal.Change("30");
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));
    }

    [Fact]
    public void CreditNotes_Post_OnInvoice_SendsCommandAndShowsSuccess()
    {
        var invoice = TestData.SalesInvoice(number: "SALE-001", customer: "أحمد");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice }));

        PostCreditNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostCreditNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostCreditNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesCreditNoteDto>.Success(TestData.CreditNoteResult("CN-100"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[0].Change("0.14");
        cut.FindAll("input[type='number']")[1].Change("30");
        cut.WaitForAssertion(() => Assert.Contains((30m + 30m * 0.14m).ToString("N2"), cut.Markup));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار الدائن CN-100 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.Equal(invoice.Id, sent!.SalesInvoiceId);
        Assert.Null(sent.CustomerId);
        Assert.Equal(30m, sent.SubTotal);
        Assert.Equal(0.14m, sent.TaxRate);
        Assert.False(sent.RefundInCash);
        Assert.Null(sent.CashAccountId);
    }

    [Fact]
    public void CreditNotes_Post_StandaloneAdminMode_SendsCustomerCommand()
    {
        var customer = TestData.Customer();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));

        PostCreditNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostCreditNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostCreditNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesCreditNoteDto>.Success(TestData.CreditNoteResult("CN-200"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("select.form-control")[0].Change("1");
        cut.WaitForAssertion(() => Assert.Contains("مستقل (أدمن)", cut.Markup));

        cut.FindAll("select.form-control")[1].Change(customer.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("30");
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار الدائن CN-200 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.Null(sent!.SalesInvoiceId);
        Assert.Equal(customer.Id, sent.CustomerId);
    }

    [Fact]
    public void CreditNotes_Post_Failure_ShowsError()
    {
        var invoice = TestData.SalesInvoice();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice }));
        sender.Fails<PostCreditNoteCommand, SalesCreditNoteDto>("رصيد الخزينة غير كافٍ لتسوية هذا الإشعار.");

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("30");
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("رصيد الخزينة غير كافٍ", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void CreditNotes_RefundInCash_TogglesCashAccountField()
    {
        var cashAccount = TestData.Account("خزينة نقدية", "1001", AccountType.Asset);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));
        sender.Returns<ListAccountsQuery, List<AccountListItemDto>>(new List<AccountListItemDto> { cashAccount });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        Assert.DoesNotContain("حساب الخزينة/البنك", cut.Markup);

        cut.Find("input[type='checkbox']").Change(true);
        cut.WaitForAssertion(() => Assert.Contains("حساب الخزينة/البنك", cut.Markup));
        Assert.Contains(cashAccount.Name, cut.Markup);
    }

    [Fact]
    public void CreditNotes_RefundInCash_PostsWithCashAccount()
    {
        var cashAccount = TestData.Account("خزينة نقدية", "1001", AccountType.Asset);
        var invoice = TestData.SalesInvoice();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice });
            s.Returns<ListAccountsQuery, List<AccountListItemDto>>(new List<AccountListItemDto> { cashAccount });
        });

        PostCreditNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostCreditNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostCreditNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesCreditNoteDto>.Success(TestData.CreditNoteResult("CN-300"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("30");
        cut.Find("input[type='checkbox']").Change(true);
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار الدائن CN-300 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.True(sent!.RefundInCash);
        Assert.Equal(cashAccount.Id, sent.CashAccountId);
    }

    [Fact]
    public void CreditNotes_Refund_ShowsSuccessMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesCreditNoteListItemDto>
        {
            TestData.CreditNoteListItem("CN-002", customerName: "علي"),
        }));
        sender.Returns<SettleCreditNoteCommand, SalesCreditNoteDto>(
            TestData.CreditNoteResult("CN-002", settlementJournalEntryId: Guid.NewGuid()));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[0].Click();

        cut.WaitForAssertion(() => Assert.Contains("تم رد إشعار الدائن CN-002 نقداً (قيد تسوية #", cut.Markup));
    }

    [Fact]
    public async Task CreditNotes_Reverse_Confirmed_SendsReverseAndShowsSuccess()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesCreditNoteListItemDto>
        {
            TestData.CreditNoteListItem("CN-001", invoiceNumber: "SALE-001", customerName: "أحمد"),
        }));
        sender.Returns<ReverseCreditNoteCommand, SalesDebitNoteDto>(TestData.DebitNoteResult("DN-600"));
        ctx.JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[0].Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("تم عكس إشعار الدائن CN-001 بإنشاء إشعار المدين المقابل DN-600.", cut.Markup);
        ctx.JSInterop.VerifyInvoke("confirm");
        sender.Verify(m => m.Send(It.IsAny<ReverseCreditNoteCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreditNotes_Reverse_Cancelled_DoesNotSendReverse()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesCreditNoteListItemDto>
        {
TestData.CreditNoteListItem("CN-001", customerName: "علي"),
             }));
        ctx.JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);

        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[1].Click();
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("CN-001", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<ReverseCreditNoteCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.DoesNotContain("تم عكس إشعار الدائن", cut.Markup);
    }

    [Fact]
    public void CreditNotes_Print_EnqueuesCreditNoteJob()
    {
        var note = TestData.CreditNoteListItem("CN-001", invoiceNumber: "SALE-001", customerName: "أحمد");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, new List<SalesCreditNoteListItemDto> { note });
            s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob(number: "CN-001"));
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.WaitForAssertion(() => Assert.Contains("CN-001", cut.Markup));
        cut.FindAll("button.btn-sm.btn-outline").First(b => b.TextContent.Contains("طباعة")).Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".alert-success").TextContent));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.CreditNote
            && c.DocumentId == note.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CreditNotes_PrintFailure_ShowsError()
    {
        var note = TestData.CreditNoteListItem("CN-001", customerName: "علي");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, new List<SalesCreditNoteListItemDto> { note });
            s.Fails<EnqueuePrintJobCommand, PrintJobDto>("المستند غير موجود.");
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CreditNotes>();

        cut.WaitForAssertion(() => Assert.Contains("CN-001", cut.Markup));
        cut.FindAll("button.btn-sm.btn-outline").Last(b => b.TextContent.Contains("طباعة")).Click();

        cut.WaitForAssertion(() => Assert.Contains("المستند غير موجود.", cut.Find(".alert-error").TextContent));
    }
}
