using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class PurchaseInvoiceTests
{
    private static PurchaseInvoice DraftInvoice(Guid? supplierId = null)
    {
        var invoice = PurchaseInvoice.Create("PUR-001", DateTime.Today, supplierId, paymentType: PaymentType.Cash);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 2m, 10m, discountAmount: 0m);
        return invoice;
    }

    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => PurchaseInvoice.Create(" ", DateTime.Today, supplierId: null));
    }

    [Fact]
    public void AddItem_RecalculatesTotals()
    {
        var invoice = PurchaseInvoice.Create("PUR-001", DateTime.Today, null);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 2m, 10m, discountAmount: 3m);
        invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 1m, 5m);

        Assert.Equal(25m, invoice.SubTotal);
        Assert.Equal(3m, invoice.DiscountAmount);
        Assert.Equal(22m, invoice.Total);
    }

    [Fact]
    public void AddItem_AfterPosted_ShouldThrow()
    {
        var invoice = DraftInvoice();
        invoice.MarkPosted();
        Assert.Throws<InvalidOperationException>(() =>
            invoice.AddItem(Guid.NewGuid(), Guid.NewGuid(), 1m, 5m));
    }

    [Fact]
    public void MarkPosted_WithoutItems_ShouldThrow()
    {
        var invoice = PurchaseInvoice.Create("PUR-002", DateTime.Today, null);
        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted());
    }

    [Fact]
    public void MarkPosted_WithSupplier_RaisesBalanceEvent()
    {
        var supplierId = Guid.NewGuid();
        var invoice = DraftInvoice(supplierId);
        invoice.MarkPosted();

        Assert.Equal(InvoiceStatus.Posted, invoice.Status);
        Assert.Contains(invoice.DomainEvents, e => e is SupplierBalanceUpdatedDomainEvent
            && ((SupplierBalanceUpdatedDomainEvent)e).SupplierId == supplierId);
    }

    [Fact]
    public void MarkPosted_WithoutSupplier_RaisesNoBalanceEvent()
    {
        var invoice = DraftInvoice(supplierId: null);
        invoice.MarkPosted();

        Assert.DoesNotContain(invoice.DomainEvents, e => e is SupplierBalanceUpdatedDomainEvent);
    }

    [Fact]
    public void SetPayment_ExceedingTotal_ShouldThrow()
    {
        var invoice = DraftInvoice();
        Assert.Throws<InvalidOperationException>(() => invoice.SetPayment(9999m));
    }

    [Fact]
    public void RecordSetPayment_UpdatesPaidAndRemaining()
    {
        var invoice = DraftInvoice();
        invoice.SetPayment(10m);

        Assert.Equal(10m, invoice.PaidAmount);
        Assert.Equal(10m, invoice.RemainingAmount);
    }

    [Fact]
    public void Void_SetsVoidAndResetsPaidAmount()
    {
        var invoice = DraftInvoice();
        invoice.SetPayment(5m);

        invoice.Void();

        Assert.Equal(InvoiceStatus.Void, invoice.Status);
        Assert.Equal(0m, invoice.PaidAmount);
    }

    [Fact]
    public void Void_Twice_ShouldThrow()
    {
        var invoice = DraftInvoice();
        invoice.Void();
        Assert.Throws<InvalidOperationException>(() => invoice.Void());
    }

    [Fact]
    public void RegisterReturn_LimitsToTotal()
    {
        var invoice = DraftInvoice();
        invoice.RegisterReturn(15m);

        Assert.Equal(5m, invoice.RemainingAmount);
        Assert.Throws<InvalidOperationException>(() => invoice.RegisterReturn(10m));
    }

    [Fact]
    public void SetJournalEntry_LinksEntry()
    {
        var invoice = DraftInvoice();
        var entryId = Guid.NewGuid();
        invoice.SetJournalEntry(entryId);
        Assert.Equal(entryId, invoice.JournalEntryId);
    }
}