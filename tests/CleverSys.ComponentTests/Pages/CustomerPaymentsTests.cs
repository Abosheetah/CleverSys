using Bunit;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CustomerPaymentsTests
{
    private static CustomerPaymentListItemDto Payment(
        string number = "RC-001",
        decimal amount = 100m,
        bool fullyAllocated = true,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), number, "أحمد", new DateTime(2026, 9, 14), amount,
            CustomerPaymentAllocationMode.OnInvoice, fullyAllocated);

    private static void WithData(Mock<ISender> sender, params CustomerPaymentListItemDto[] payments) =>
        sender.Returns<ListCustomerPaymentsQuery, PagedResult<CustomerPaymentListItemDto>>(
            TestData.PageOf(payments.ToList()));

    [Fact]
    public void CustomerPayments_Loads_RendersRowsAndAllocationBadges()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
            WithData(s, Payment("RC-001", fullyAllocated: true), Payment("RC-002", amount: 50m, fullyAllocated: false)));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerPayments>();

        Assert.Contains("سندات القبض", cut.Find(".page-title").TextContent);
        var rows = cut.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);

        var first = rows[0].QuerySelectorAll("td");
        Assert.Equal("RC-001", first[0].TextContent);
        Assert.Equal("100.00 ج.م", first[3].TextContent);
        Assert.Contains("مخصص بالكامل", rows[0].TextContent);

        Assert.Contains("جزئي التخصيص", rows[1].TextContent);

        sender.Verify(m => m.Send(It.IsAny<ListCustomerPaymentsQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CustomerPayments_Empty_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerPayments>();

        Assert.Contains("لا توجد سندات قبض بعد", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void CustomerPayments_LoadFailure_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListCustomerPaymentsQuery, PagedResult<CustomerPaymentListItemDto>>("فشل تحميل السندات."));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerPayments>();

        Assert.Contains("فشل تحميل السندات.", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void CustomerPayments_Print_EnqueuesCustomerPaymentJob()
    {
        var pay = Payment("RC-001");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, pay);
            s.Returns<EnqueuePrintJobCommand, PrintJobDto>(
                TestData.PrintJob(docType: ReceiptDocumentType.CustomerPayment));
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerPayments>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("tbody tr button")));
        cut.Find("tbody tr button").Click();

        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".alert-success").TextContent));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.CustomerPayment
            && c.DocumentId == pay.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CustomerPayments_PrintFailure_ShowsError()
    {
        var pay = Payment("RC-001");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            WithData(s, pay);
            s.Fails<EnqueuePrintJobCommand, PrintJobDto>("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.");
        });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerPayments>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("tbody tr button")));
        cut.Find("tbody tr button").Click();

        cut.WaitForAssertion(() => Assert.Contains("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.", cut.Find(".alert-error").TextContent));
    }
}