using Bunit;
using CleverSys.App.Components.Pages;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PaymentWizardTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();

    private static void WithInvoices(Mock<ISender> sender, params OpenInvoiceDto[] invoices)
    {
        sender.Returns<GetOpenInvoicesQuery, IReadOnlyList<OpenInvoiceDto>>(invoices.ToList());
        sender.Returns<GetCustomerBalanceQuery, CustomerBalanceDto>(
            new CustomerBalanceDto(CustomerId, "أحمد", 1500m, 0m));
    }

    private static (IRenderedComponent<PaymentWizard> cut, WizardSaveState state) Render(
        BunitContext ctx,
        Mock<ISender> sender,
        params OpenInvoiceDto[] invoices)
    {
        WithInvoices(sender, invoices);
        var state = new WizardSaveState();
        var cut = ctx.Render<PaymentWizard>(p => p
            .Add(x => x.CustomerId, CustomerId)
            .Add(x => x.OnClosed, () => state.Closed = true)
            .Add(x => x.OnPaymentSuccess, () => state.Success = true));
        return (cut, state);
    }

    private sealed class WizardSaveState
    {
        public bool Closed { get; set; }
        public bool Success { get; set; }
    }

    private static void SetAmount(BunitContext ctx, IRenderedComponent<PaymentWizard> cut, string amount)
    {
        cut.Find(".modal-body .form-row-card input[type='number']").Change(amount);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".modal-foot .btn-primary")));
    }

    [Fact]
    public void Wizard_ShowsOpenInvoices_AndOwedAmounts()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var inv1 = TestData.OpenInvoice(number: "INV-1", remaining: 300m);
        var inv2 = TestData.OpenInvoice(number: "INV-2", remaining: 700m);
        var (cut, _) = Render(ctx, sender, inv1, inv2);
        using var _cut = cut;

        Assert.Contains("INV-1", cut.Markup);
        Assert.Contains("INV-2", cut.Markup);
        Assert.Contains((1000m).ToString("N2"), cut.Markup);
        Assert.Contains((1500m).ToString("N2"), cut.Markup);
        Assert.Contains("2 فاتورة مفتوحة", cut.Markup);
    }

    [Fact]
    public void Wizard_AutoDistribute_FillsAllocationsUpToAmount()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var inv1 = TestData.OpenInvoice(number: "INV-1", remaining: 300m);
        var inv2 = TestData.OpenInvoice(number: "INV-2", remaining: 700m);
        var (cut, _) = Render(ctx, sender, inv1, inv2);
        using var _cut = cut;

        SetAmount(ctx, cut, "500");
        cut.FindAll("button").First(b => b.TextContent.Contains("توزيع تلقائي")).Click();

        var allocInputs = cut.FindAll(".modal-body table tbody input[type='number']");
        Assert.Equal(2, allocInputs.Count);
        Assert.Equal("300", allocInputs[0].GetAttribute("value"));
        Assert.Equal("200", allocInputs[1].GetAttribute("value"));
        Assert.Contains("0.00", cut.Markup);
    }

    [Fact]
    public void Wizard_Save_OnAccount_WhenNoAllocations()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var (cut, state) = Render(ctx, sender);
        using var _cut = cut;

        sender.Returns<CreateCustomerPaymentCommand, CustomerPaymentDto>(
            new CustomerPaymentDto(
                Guid.NewGuid(), "PAY-0001", CustomerId, "أحمد", DateTime.Now, 250m,
                PaymentMethod.Cash, CustomerPaymentAllocationMode.OnAccount, 0m, null, null, []));

        SetAmount(ctx, cut, "250");
        cut.FindAll(".modal-foot button").First(b => b.TextContent.Contains("تأكيد السداد")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.True(state.Success, $"Success={state.Success}, Closed={state.Closed}");
            Assert.True(state.Closed);
        });
        sender.Verify(m => m.Send(
            It.Is<CreateCustomerPaymentCommand>(c =>
                c.Mode == CustomerPaymentAllocationMode.OnAccount &&
                c.Amount == 250m &&
                c.Allocations.Count == 0),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Wizard_Save_OnInvoice_WithAllocations()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var inv1 = TestData.OpenInvoice(number: "INV-1", remaining: 300m);
        var inv2 = TestData.OpenInvoice(number: "INV-2", remaining: 700m);
        var (cut, state) = Render(ctx, sender, inv1, inv2);
        using var _cut = cut;

        sender.Returns<CreateCustomerPaymentCommand, CustomerPaymentDto>(
            new CustomerPaymentDto(
                Guid.NewGuid(), "PAY-0001", CustomerId, "أحمد", DateTime.Now, 500m,
                PaymentMethod.Cash, CustomerPaymentAllocationMode.OnInvoice, 500m, null, null, []));

        SetAmount(ctx, cut, "500");
        cut.FindAll("button").First(b => b.TextContent.Contains("توزيع تلقائي")).Click();
        cut.FindAll(".modal-foot button").First(b => b.TextContent.Contains("تأكيد السداد")).Click();

        cut.WaitForAssertion(() => Assert.True(state.Closed));
        sender.Verify(m => m.Send(
            It.Is<CreateCustomerPaymentCommand>(c =>
                c.Mode == CustomerPaymentAllocationMode.OnInvoice &&
                c.Amount == 500m &&
                c.Allocations.Count == 2 &&
                c.Allocations.All(a => a.Amount > 0)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Wizard_Save_Failure_ShowsError_AndStaysOpen()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;
        sender.Setup(m => m.Send(It.IsAny<CreateCustomerPaymentCommand>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(Result<CustomerPaymentDto>.Failure("فشل حفظ السند"));

        var (cut, state) = Render(ctx, sender);
        using var _cut = cut;

        SetAmount(ctx, cut, "250");
        cut.FindAll(".modal-foot button").First(b => b.TextContent.Contains("تأكيد السداد")).Click();

        cut.WaitForAssertion(() => Assert.Contains("فشل حفظ السند", cut.Markup));
        Assert.False(state.Closed);
    }

    [Fact]
    public void Wizard_Save_Disabled_WhenAllocationsExceedAmount()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var inv1 = TestData.OpenInvoice(number: "INV-1", remaining: 300m);
        var inv2 = TestData.OpenInvoice(number: "INV-2", remaining: 700m);
        var (cut, _) = Render(ctx, sender, inv1, inv2);
        using var _cut = cut;

        SetAmount(ctx, cut, "500");
        cut.FindAll("button").First(b => b.TextContent.Contains("توزيع تلقائي")).Click();
        SetAmount(ctx, cut, "0");

        Assert.NotNull(cut.Find(".modal-foot .btn-primary").GetAttribute("disabled"));
        Assert.Contains("إجمالي المخصص يتجاوز المبلغ المدفوع", cut.Markup);
    }
}