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

public class DebitNotesTests
{
    private const string PageTitle = "إشعارات المدين";

    private static void WithData(
        Mock<ISender> sender,
        IReadOnlyList<SalesDebitNoteListItemDto>? notes = null,
        List<SalesInvoiceListItemDto>? invoices = null)
    {
        sender.Returns<ListDebitNotesQuery, IReadOnlyList<SalesDebitNoteListItemDto>>(
            notes ?? new List<SalesDebitNoteListItemDto>());
        sender.Returns<ListSalesInvoicesQuery, PagedResult<SalesInvoiceListItemDto>>(
            TestData.PageOf(invoices ?? new List<SalesInvoiceListItemDto>
            {
                TestData.SalesInvoice(number: "SALE-001", customer: "أحمد"),
            }));
        sender.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
            TestData.PageOf(new List<CustomerListItemDto> { TestData.Customer() }));
    }

    [Fact]
    public void DebitNotes_OnInitialized_LoadsNotesAndAggregates()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesDebitNoteListItemDto>
        {
            TestData.DebitNoteListItem("DN-001", invoiceNumber: "SALE-001", customerName: "أحمد", total: 200m),
            TestData.DebitNoteListItem("DN-002", customerName: "علي", total: 57m),
        }));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        Assert.Contains(PageTitle, cut.Markup);
        Assert.Contains("1 فاتورة مرحّلة", cut.Markup);
        Assert.Contains("2 إشعار", cut.Markup);
        Assert.Contains("DN-001", cut.Markup);
        Assert.Contains("DN-002", cut.Markup);
        Assert.Contains("مرحَّل", cut.Markup);
        Assert.Contains("مفتوح", cut.Markup);

        sender.Verify(m => m.Send(It.IsAny<ListDebitNotesQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<ListSalesInvoicesQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<ListCustomersQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void DebitNotes_SettleButton_OnlyForStandaloneOpenPostedNotes()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesDebitNoteListItemDto>
        {
            TestData.DebitNoteListItem("DN-001", invoiceNumber: "SALE-001", customerName: "أحمد"),
            TestData.DebitNoteListItem("DN-002", customerName: "علي"),
        }));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        var rowButtons = cut.FindAll("button.btn-sm.btn-outline");
        Assert.Equal(5, rowButtons.Count); // عكس (ربط فاتورة) + طباعة + تسوية نقدي + عكس (مستقل) + طباعة
        Assert.Contains("تسوية نقدي", rowButtons[2].TextContent);
    }

    [Fact]
    public void DebitNotes_NoNotes_ShowsEmptyState()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => WithData(s));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        Assert.Contains("لا توجد إشعارات مدين مسجلة.", cut.Markup);
        Assert.DoesNotContain("تسوية نقدي", cut.Markup);
    }

    [Fact]
    public void DebitNotes_PostButton_DisabledUntilFormValid()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));
        sender.Returns<PostDebitNoteCommand, SalesDebitNoteDto>(TestData.DebitNoteResult());
        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        var post = cut.Find("button.btn-primary");
        Assert.NotNull(post.GetAttribute("disabled"));

        var invoice = TestData.SalesInvoice();
        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());

        var subTotal = cut.FindAll("input[type='number']")[1];
        subTotal.Change("0");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.btn-primary").GetAttribute("disabled")));

        subTotal = cut.FindAll("input[type='number']")[1];
        subTotal.Change("100");
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));
    }

    [Fact]
    public void DebitNotes_Post_OnInvoice_SendsCommandAndShowsSuccess()
    {
        var invoice = TestData.SalesInvoice(number: "SALE-001", customer: "أحمد");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice }));

        PostDebitNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostDebitNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostDebitNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesDebitNoteDto>.Success(TestData.DebitNoteResult("DN-100"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[0].Change("0.14");
        cut.FindAll("input[type='number']")[1].Change("100");
        cut.WaitForAssertion(() => Assert.Contains((100m + 100m * 0.14m).ToString("N2"), cut.Markup));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار المدين DN-100 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.Equal(invoice.Id, sent!.SalesInvoiceId);
        Assert.Null(sent.CustomerId);
        Assert.Equal(100m, sent.SubTotal);
        Assert.Equal(0.14m, sent.TaxRate);
        Assert.False(sent.CollectInCash);
        Assert.Null(sent.CashAccountId);
    }

    [Fact]
    public void DebitNotes_Post_StandaloneAdminMode_SendsCustomerCommand()
    {
        var customer = TestData.Customer();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));

        PostDebitNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostDebitNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostDebitNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesDebitNoteDto>.Success(TestData.DebitNoteResult("DN-200"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("select.form-control")[0].Change("1");
        cut.WaitForAssertion(() => Assert.Contains("مستقل (أدمن)", cut.Markup));

        cut.FindAll("select.form-control")[1].Change(customer.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("50");
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار المدين DN-200 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.Null(sent!.SalesInvoiceId);
        Assert.Equal(customer.Id, sent.CustomerId);
    }

    [Fact]
    public void DebitNotes_Post_Failure_ShowsError()
    {
        var invoice = TestData.SalesInvoice();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice }));
        sender.Fails<PostDebitNoteCommand, SalesDebitNoteDto>("لا توجد وردية مفتوحة — افتح وردية أولاً قبل إصدار الفاتورة.");

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("100");
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("لا توجد وردية مفتوحة", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void DebitNotes_CollectInCash_TogglesCashAccountField()
    {
        var cashAccount = TestData.Account("خزينة نقدية", "1001", AccountType.Asset);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));
        sender.Returns<ListAccountsQuery, List<AccountListItemDto>>(new List<AccountListItemDto> { cashAccount });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        Assert.DoesNotContain("حساب الخزينة/البنك", cut.Markup);

        cut.Find("input[type='checkbox']").Change(true);
        cut.WaitForAssertion(() => Assert.Contains("حساب الخزينة/البنك", cut.Markup));
        Assert.Contains(cashAccount.Name, cut.Markup);
    }

    [Fact]
    public void DebitNotes_CollectInCash_PostsWithCashAccount()
    {
        var cashAccount = TestData.Account("خزينة نقدية", "1001", AccountType.Asset);
        var invoice = TestData.SalesInvoice();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, invoices: new List<SalesInvoiceListItemDto> { invoice });
            s.Returns<ListAccountsQuery, List<AccountListItemDto>>(new List<AccountListItemDto> { cashAccount });
        });

        PostDebitNoteCommand? sent = null;
        sender.Setup(m => m.Send(It.IsAny<PostDebitNoteCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((PostDebitNoteCommand c, CancellationToken _) =>
              {
                  sent = c;
                  return Result<SalesDebitNoteDto>.Success(TestData.DebitNoteResult("DN-300"));
              });

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("select.form-control")[1].Change(invoice.Id.ToString());
        cut.FindAll("input[type='number']")[1].Change("100");
        cut.Find("input[type='checkbox']").Change(true);
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم ترحيل إشعار المدين DN-300 بنجاح.", cut.Markup));
        Assert.NotNull(sent);
        Assert.True(sent!.CollectInCash);
        Assert.Equal(cashAccount.Id, sent.CashAccountId);
    }

    [Fact]
    public void DebitNotes_Settle_ShowsSuccessMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesDebitNoteListItemDto>
        {
            TestData.DebitNoteListItem("DN-002", customerName: "علي"),
        }));
        sender.Returns<SettleDebitNoteCommand, SalesDebitNoteDto>(
            TestData.DebitNoteResult("DN-002", settlementJournalEntryId: Guid.NewGuid()));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[0].Click();

        cut.WaitForAssertion(() => Assert.Contains("تم تحصيل إشعار المدين DN-002 نقداً (قيد تسوية #", cut.Markup));
    }

    [Fact]
    public async Task DebitNotes_Reverse_Confirmed_SendsReverseAndShowsSuccess()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesDebitNoteListItemDto>
        {
            TestData.DebitNoteListItem("DN-001", invoiceNumber: "SALE-001", customerName: "أحمد"),
        }));
        sender.Returns<ReverseDebitNoteCommand, SalesCreditNoteDto>(TestData.CreditNoteResult("CN-500"));
        ctx.JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[0].Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("تم عكس إشعار المدين DN-001 بإنشاء إشعار الدائن المقابل CN-500.", cut.Markup);
        ctx.JSInterop.VerifyInvoke("confirm");
        sender.Verify(m => m.Send(It.IsAny<ReverseDebitNoteCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DebitNotes_Reverse_Cancelled_DoesNotSendReverse()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<SalesDebitNoteListItemDto>
        {
TestData.DebitNoteListItem("DN-001", customerName: "علي"),
             }));
        ctx.JSInterop.Setup<bool>("confirm", _ => true).SetResult(false);

        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.FindAll("button.btn-sm.btn-outline")[1].Click();
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("DN-001", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<ReverseDebitNoteCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.DoesNotContain("تم عكس إشعار المدين", cut.Markup);
    }

    [Fact]
    public void DebitNotes_Print_EnqueuesDebitNoteJob()
    {
        var note = TestData.DebitNoteListItem("DN-001", invoiceNumber: "SALE-001", customerName: "أحمد");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, new List<SalesDebitNoteListItemDto> { note });
            s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob(number: "DN-001"));
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.WaitForAssertion(() => Assert.Contains("DN-001", cut.Markup));
        cut.FindAll("button.btn-sm.btn-outline").First(b => b.TextContent.Contains("طباعة")).Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".alert-success").TextContent));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.DebitNote
            && c.DocumentId == note.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void DebitNotes_PrintFailure_ShowsError()
    {
        var note = TestData.DebitNoteListItem("DN-002", customerName: "علي");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, new List<SalesDebitNoteListItemDto> { note });
            s.Fails<EnqueuePrintJobCommand, PrintJobDto>("المستند غير موجود.");
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.DebitNotes>();

        cut.WaitForAssertion(() => Assert.Contains("DN-002", cut.Markup));
        cut.FindAll("button.btn-sm.btn-outline").Last(b => b.TextContent.Contains("طباعة")).Click();

        cut.WaitForAssertion(() => Assert.Contains("المستند غير موجود.", cut.Find(".alert-error").TextContent));
    }
}
