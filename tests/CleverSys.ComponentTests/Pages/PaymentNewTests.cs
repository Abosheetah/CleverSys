using Bunit;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Customers;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PaymentNewTests
{
    private static void WithCustomer(Mock<ISender> sender)
    {
        sender.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(
            TestData.PageOf(new List<CustomerListItemDto> { TestData.Customer() }));
        sender.Returns<GetCustomerBalanceQuery, CustomerBalanceDto>(
            new CustomerBalanceDto(Guid.NewGuid(), "أحمد", 0m, 0m));
        sender.Returns<GetOpenInvoicesQuery, IReadOnlyList<OpenInvoiceDto>>(
            new List<OpenInvoiceDto>());
    }

    [Fact]
    public void PaymentNew_OnInitialized_ShouldLoadCustomers()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithCustomer);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PaymentNew>();

        Assert.Contains("اختر العميل", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<ListCustomersQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void PaymentNew_OnAccountMode_ShouldShowInfoAlert()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: WithCustomer);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PaymentNew>();

        cut.FindAll("select.form-control")[2].Change("OnAccount");

        Assert.Contains("في وضع «على الحساب» يُخصم إجمالي المديونية", cut.Markup);
    }

    [Fact]
    public async Task PaymentNew_InvalidAmount_ShouldDisableSaveButton()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: WithCustomer);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PaymentNew>();

        var customer = TestData.Customer();
        // العنصر بيتقرأ من الشجرة الحالية جوه InvokeAsync قبل كل حدث: الصفحة بتعيد الرسم
        // بعد كل تغيير، والعنصر القديم بيفقد معالج الحدث (UnknownEventHandlerIdException).
        await cut.InvokeAsync(() => cut.FindAll("select.form-control")[0].Change(customer.Id.ToString()));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.btn-primary")));

        await cut.InvokeAsync(() => cut.Find("input[type='number']").Change("0"));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.btn-primary").GetAttribute("disabled")));

        await cut.InvokeAsync(() => cut.Find("input[type='number']").Change("50"));
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn-primary").GetAttribute("disabled")));
    }
}