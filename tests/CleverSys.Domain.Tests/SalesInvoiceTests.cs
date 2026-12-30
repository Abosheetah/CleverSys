using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class SalesInvoiceTests
{
    private static SalesInvoice DraftInvoice(PaymentType paymentType = PaymentType.Cash, Guid? customerId = null)
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, customerId, paymentType: paymentType);
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        invoice.AddItem(itemId, unitId, 2m, 20m, 20m, discountAmount: 0m);
        return invoice;
    }

    [Fact]
    public void Create_CashInvoice_WithoutCustomer_IsAllowed()
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, customerId: null);

        Assert.Equal(InvoiceStatus.Draft, invoice.Status);
        Assert.Equal(PaymentType.Cash, invoice.PaymentType);
        Assert.Equal("SALE-001", invoice.Number);
    }

    [Theory]
    [InlineData(PaymentType.Credit)]
    [InlineData(PaymentType.Installment)]
    public void Create_CreditOrInstallment_WithoutCustomer_ShouldThrow(PaymentType paymentType)
    {
        Assert.Throws<InvalidOperationException>(() =>
            SalesInvoice.Create("SALE-001", DateTime.Today, customerId: null, paymentType: paymentType));
    }

    [Fact]
    public void AddItem_RecalculatesTotals()
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, null);
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        invoice.AddItem(itemId, unitId, 2m, 20m, 20m, discountAmount: 5m);
        invoice.AddItem(itemId, unitId, 1m, 10m, 10m);

        Assert.Equal(50m, invoice.SubTotal);
        Assert.Equal(5m, invoice.DiscountAmount);
        Assert.Equal(45m, invoice.Total);
        Assert.Equal(2, invoice.Items.Count);
    }

    [Fact]
    public void ApplyInvoiceDiscount_ReducesTotalAfterLineDiscounts()
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, null);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 2m, 20m, 20m, discountAmount: 5m);

        invoice.ApplyInvoiceDiscount(10m);

        Assert.Equal(40m, invoice.SubTotal);
        Assert.Equal(5m, invoice.DiscountAmount);
        Assert.Equal(10m, invoice.InvoiceDiscountAmount);
        Assert.Equal(25m, invoice.Total);
    }

    [Fact]
    public void ApplyInvoiceDiscount_Negative_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => DraftInvoice().ApplyInvoiceDiscount(-1m));
    }

    [Fact]
    public void ApplyInvoiceDiscount_MoreThanNetTotal_IsClampedToZero()
    {
        var invoice = DraftInvoice();

        invoice.ApplyInvoiceDiscount(100m);

        Assert.Equal(40m, invoice.InvoiceDiscountAmount);
        Assert.Equal(0m, invoice.Total);
    }

    [Fact]
    public void ApplyInvoiceDiscount_LowersThePaidAmountCap()
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, null);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 2m, 20m, 20m, discountAmount: 5m);
        invoice.SetPayment(35m);

        invoice.ApplyInvoiceDiscount(10m);

        Assert.Equal(25m, invoice.Total);
        Assert.Equal(25m, invoice.PaidAmount);
    }

    [Fact]
    public void ApplyInvoiceDiscount_ThenAddingALine_KeepsTheInvoiceDiscount()
    {
        var invoice = SalesInvoice.Create("SALE-001", DateTime.Today, null);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 1m, 20m, 20m);
        invoice.ApplyInvoiceDiscount(5m);

        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 10m);

        Assert.Equal(5m, invoice.InvoiceDiscountAmount);
        Assert.Equal(25m, invoice.Total);
    }

    [Fact]
    public void AddItem_AfterPosted_ShouldThrow()
    {
        var invoice = DraftInvoice();
        invoice.MarkPosted();

        Assert.Throws<InvalidOperationException>(() =>
            invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 10m));
    }

    [Fact]
    public void RemoveItem_UnexistingLine_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<InvalidOperationException>(() => invoice.RemoveItem(Guid.NewGuid()));
    }

    [Fact]
    public void MarkPosted_WithoutItems_ShouldThrow()
    {
        var invoice = SalesInvoice.Create("SALE-002", DateTime.Today, null);
        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted());
    }

    [Fact]
    public void MarkPosted_WithItems_PostsAndRaisesEvent()
    {
        var invoice = DraftInvoice();
        invoice.MarkPosted();

        Assert.Equal(InvoiceStatus.Posted, invoice.Status);
        Assert.Contains(invoice.DomainEvents, e => e is InvoicePostedDomainEvent);
    }

    [Fact]
    public void MarkPosted_WhenVoid_ShouldThrow()
    {
        var invoice = DraftInvoice();
        invoice.MarkPosted();
        Assert.Equal(InvoiceStatus.Posted, invoice.Status);
    }

    [Fact]
    public void SetPayment_Negative_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.SetPayment(-1m));
    }

    [Fact]
    public void SetPayment_ExceedingTotal_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<InvalidOperationException>(() => invoice.SetPayment(9999m));
    }

    [Fact]
    public void RecordPayment_PartialPayment_UpdatesPaidAndRemaining()
    {
        var invoice = DraftInvoice();
        invoice.RecordPayment(20m);

        Assert.Equal(20m, invoice.PaidAmount);
        Assert.Equal(20m, invoice.RemainingAmount);
        Assert.Equal(InvoicePaymentState.Partial, invoice.PaymentState);
    }

    [Fact]
    public void RecordPayment_ExceedingTotal_ShouldThrow()
    {
        var invoice = DraftInvoice();
        invoice.RecordPayment(30m);
        Assert.Throws<InvalidOperationException>(() => invoice.RecordPayment(20m));
    }

    [Fact]
    public void RecordPayment_ZeroOrNegative_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.RecordPayment(0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.RecordPayment(-5m));
    }

    [Fact]
    public void RegisterReturn_AccumulatesAndLimitsToTotal()
    {
        var invoice = DraftInvoice();
        invoice.RegisterReturn(20m);
        invoice.RegisterReturn(20m);

        Assert.Equal(40m, invoice.ReturnedAmount);
        Assert.Equal(0m, invoice.RemainingAmount);
        Assert.Equal(InvoicePaymentState.Paid, invoice.PaymentState);

        Assert.Throws<InvalidOperationException>(() => invoice.RegisterReturn(1m));
    }

    [Fact]
    public void PaymentState_TransitionsUnpaidToPartialToPaid()
    {
        var invoice = DraftInvoice();
        Assert.Equal(InvoicePaymentState.Unpaid, invoice.PaymentState);

        invoice.RecordPayment(10m);
        Assert.Equal(InvoicePaymentState.Partial, invoice.PaymentState);

        invoice.RecordPayment(30m);
        Assert.Equal(InvoicePaymentState.Paid, invoice.PaymentState);
    }

    [Fact]
    public void AddInstallmentPlan_OnNonInstallmentInvoice_ShouldThrow()
    {
        var invoice = DraftInvoice(PaymentType.Cash);
        Assert.Throws<InvalidOperationException>(() => invoice.AddInstallmentPlan(4, 10m, DateTime.Today));
    }

    [Fact]
    public void AddInstallmentPlan_DownPaymentExceedingTotal_ShouldThrow()
    {
        var invoice = DraftInvoice(PaymentType.Installment, customerId: Guid.NewGuid());
        Assert.Throws<InvalidOperationException>(() => invoice.AddInstallmentPlan(4, 9999m, DateTime.Today));
    }

    [Fact]
    public void AddInstallmentPlan_SetsPlanWithFinancedAmount()
    {
        var invoice = DraftInvoice(PaymentType.Installment, customerId: Guid.NewGuid());

        var plan = invoice.AddInstallmentPlan(4, 10m, DateTime.Today);

        Assert.Same(plan, invoice.InstallmentPlan);
        Assert.Equal(4, plan.InstallmentCount);
        Assert.Equal(10m, plan.DownPayment);
        Assert.Equal(30m, plan.FinancedAmount);
    }

    [Fact]
    public void UpdatePaymentState_OverwritesPaidAmount()
    {
        var invoice = DraftInvoice();
        invoice.UpdatePaymentState(40m);
        Assert.Equal(40m, invoice.PaidAmount);
        Assert.Equal(0m, invoice.RemainingAmount);
    }

    [Fact]
    public void RegisterDebitNote_IncreasesRemainingAmount()
    {
        var invoice = DraftInvoice();
        invoice.RegisterDebitNote(10m);

        Assert.Equal(10m, invoice.DebitNoteAmount);
        Assert.Equal(50m, invoice.RemainingAmount);
    }

    [Fact]
    public void RegisterCreditNote_DecreasesRemainingAmount()
    {
        var invoice = DraftInvoice();
        invoice.RegisterCreditNote(10m);

        Assert.Equal(10m, invoice.CreditNoteAmount);
        Assert.Equal(30m, invoice.RemainingAmount);
    }

    [Fact]
    public void RegisterCreditNote_ExceedingBalance_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<InvalidOperationException>(() => invoice.RegisterCreditNote(9999m));
    }

    [Fact]
    public void RegisterDebitAndCreditNotes_NetToOriginalBalance()
    {
        var invoice = DraftInvoice();
        invoice.RegisterDebitNote(20m);
        invoice.RegisterCreditNote(20m);

        Assert.Equal(40m, invoice.RemainingAmount);
        Assert.Equal(InvoicePaymentState.Partial, invoice.PaymentState);
    }

    [Fact]
    public void RegisterReturn_AfterDebitNote_AllowsLargerReturns()
    {
        var invoice = DraftInvoice();
        invoice.RegisterDebitNote(20m);
        invoice.RegisterReturn(40m);

        Assert.Equal(40m, invoice.ReturnedAmount);
        Assert.Equal(20m, invoice.RemainingAmount);
    }
}