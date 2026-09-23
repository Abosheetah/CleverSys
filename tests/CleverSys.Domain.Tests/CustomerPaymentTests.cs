using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;
using Xunit;

namespace CleverSys.Domain.Tests;

public sealed class CustomerPaymentTests
{
    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() =>
            CustomerPayment.Create(" ", Guid.NewGuid(), DateTime.Now, 100m));
    }

    [Fact]
    public void Create_WithNegativeAmount_ShouldThrowException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => 
            CustomerPayment.Create("CP-001", Guid.NewGuid(), DateTime.Now, -100m));
    }

    [Fact]
    public void Create_WithZeroAmount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CustomerPayment.Create("CP-001", Guid.NewGuid(), DateTime.Now, 0m));
    }

    [Fact]
    public void Create_WithInvalidExchangeRate_ShouldThrowException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => 
            CustomerPayment.Create("CP-001", Guid.NewGuid(), DateTime.Now, 100m, 
            PaymentMethod.Cash, CustomerPaymentAllocationMode.OnInvoice, null, null, null, 0m));
    }

    [Fact]
    public void AddAllocation_WhenModeIsOnAccount_ShouldThrowException()
    {
        var payment = CustomerPayment.Create(
            "CP-001", Guid.NewGuid(), DateTime.Now, 100m, 
            PaymentMethod.Cash, CustomerPaymentAllocationMode.OnAccount);

        var allocation = CustomerPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 50m);

        Assert.Throws<InvalidOperationException>(() => payment.AddAllocation(allocation));
    }

    [Fact]
    public void AddAllocation_WhenModeIsOnInvoice_ShouldSucceed()
    {
        var payment = CustomerPayment.Create(
            "CP-001", Guid.NewGuid(), DateTime.Now, 100m, 
            PaymentMethod.Cash, CustomerPaymentAllocationMode.OnInvoice);

        var allocation = CustomerPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 50m);
        
        payment.AddAllocation(allocation);
        
        Assert.Single(payment.Allocations);
    }

    [Fact]
    public void Post_SetsStatusPosted_AndRaisesNegativeBalanceEvent()
    {
        var customerId = Guid.NewGuid();
        var payment = CustomerPayment.Create("CP-002", customerId, DateTime.Now, 100m);

        payment.Post();

        Assert.Equal(PaymentStatus.Posted, payment.Status);
        Assert.Contains(payment.DomainEvents, e => e is CustomerBalanceUpdatedDomainEvent
            && ((CustomerBalanceUpdatedDomainEvent)e).AmountChange == -100m);
    }

    [Fact]
    public void Post_WhenAlreadyPosted_ShouldThrow()
    {
        var payment = CustomerPayment.Create("CP-003", Guid.NewGuid(), DateTime.Now, 100m);
        payment.Post();

        Assert.Throws<InvalidOperationException>(() => payment.Post());
    }

    [Fact]
    public void Cancel_WithAllocations_ShouldThrow()
    {
        var payment = CustomerPayment.Create(
            "CP-004", Guid.NewGuid(), DateTime.Now, 100m,
            PaymentMethod.Cash, CustomerPaymentAllocationMode.OnInvoice);
        payment.AddAllocation(CustomerPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 50m));

        Assert.Throws<InvalidOperationException>(() => payment.Cancel());
    }

    [Fact]
    public void Cancel_DraftWithoutAllocations_Succeeds()
    {
        var payment = CustomerPayment.Create("CP-005", Guid.NewGuid(), DateTime.Now, 100m);

        payment.Cancel();

        Assert.Equal(PaymentStatus.Cancelled, payment.Status);
    }

    [Fact]
    public void SetJournalEntry_LinksEntry()
    {
        var payment = CustomerPayment.Create("CP-006", Guid.NewGuid(), DateTime.Now, 100m);
        var entryId = Guid.NewGuid();
        payment.SetJournalEntry(entryId);
        Assert.Equal(entryId, payment.JournalEntryId);
    }

    [Fact]
    public void AllocatedTotal_TracksAllocations()
    {
        var payment = CustomerPayment.Create("CP-007", Guid.NewGuid(), DateTime.Now, 100m,
            PaymentMethod.Cash, CustomerPaymentAllocationMode.OnInvoice);
        payment.AddAllocation(CustomerPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 40m));
        payment.AddAllocation(CustomerPaymentAllocation.Create(payment.Id, Guid.NewGuid(), 30m));

        Assert.Equal(70m, payment.AllocatedTotal);
    }
}
