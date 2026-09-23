using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Tests;

public sealed class SupplierPaymentTests
{
    [Fact]
    public void Create_WithNonPositiveAmount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SupplierPayment.Create("SP-001", Guid.NewGuid(), DateTime.Now, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SupplierPayment.Create("SP-001", Guid.NewGuid(), DateTime.Now, -50m));
    }

    [Fact]
    public void Create_DefaultsToOnAccountAndDraft()
    {
        var payment = SupplierPayment.Create("SP-002", Guid.NewGuid(), DateTime.Now, 100m);

        Assert.Equal(SupplierPaymentAllocationMode.OnAccount, payment.Mode);
        Assert.Equal(PaymentStatus.Draft, payment.Status);
        Assert.Equal(PaymentMethod.Cash, payment.PaymentMethod);
    }

    [Fact]
    public void AddAllocation_TracksAllocatedTotal()
    {
        var payment = SupplierPayment.Create("SP-003", Guid.NewGuid(), DateTime.Now, 100m,
            PaymentMethod.Cash, SupplierPaymentAllocationMode.OnInvoice);
        payment.AddAllocation(SupplierPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 40m));
        payment.AddAllocation(SupplierPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 30m));

        Assert.Equal(70m, payment.AllocatedTotal);
        Assert.Equal(2, payment.Allocations.Count);
    }

    [Fact]
    public void Post_SetsPostedAndRaisesNegativeBalanceEvent()
    {
        var supplierId = Guid.NewGuid();
        var payment = SupplierPayment.Create("SP-004", supplierId, DateTime.Now, 200m);

        payment.Post();

        Assert.Equal(PaymentStatus.Posted, payment.Status);
        Assert.Contains(payment.DomainEvents, e => e is SupplierBalanceUpdatedDomainEvent
            && ((SupplierBalanceUpdatedDomainEvent)e).AmountChange == -200m);
    }

    [Fact]
    public void Post_WhenAlreadyPosted_ShouldThrow()
    {
        var payment = SupplierPayment.Create("SP-005", Guid.NewGuid(), DateTime.Now, 100m);
        payment.Post();

        Assert.Throws<InvalidOperationException>(() => payment.Post());
    }

    [Fact]
    public void SetJournalEntry_LinksEntry()
    {
        var payment = SupplierPayment.Create("SP-006", Guid.NewGuid(), DateTime.Now, 100m);
        var entryId = Guid.NewGuid();
        payment.SetJournalEntry(entryId);
        Assert.Equal(entryId, payment.JournalEntryId);
    }
}