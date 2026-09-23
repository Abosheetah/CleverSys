using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class CustomerPaymentIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task CreatePayment_OnInvoice_ShouldUpdateInvoiceAndCreateJournalEntry()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var paymentRepo = scope.ServiceProvider.GetRequiredService<IRepository<CustomerPayment>>();
        var invoiceRepo = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var journalRepo = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var customerRepo = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Arrange: Create Customer and Posted Invoice
        var customer = Customer.Create(CustomerType.Retail, "C001", "Company", "Client", openingBalance: 0);
        customerRepo.Add(customer);

        var (itemId, itemUnitId) = await IntegrationTestHelpers.CreateItemAsync(scope, "ITM-CPI-1");
        var invoice = SalesInvoice.Create("INV-001", DateTime.Now, customer.Id);
        invoice.AddItem(itemId, itemUnitId, 1, 100, 100);
        invoice.MarkPosted();
        invoiceRepo.Add(invoice);
        await unitOfWork.SaveChangesAsync();

        // Act: Create Payment allocated to this invoice
        var cmd = new CreateCustomerPaymentCommand(
            customer.Id,
            DateTime.Now,
            50m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnInvoice,
            null,
            "Payment for INV-001",
            new List<CreatePaymentAllocationRequest> { new(invoice.Id, 50m) });

        var result = await sender.Send(cmd);

        // Assert
        Assert.True(result.IsSuccess, result.Error);
        
        // 1. Verify Invoice updated
        var updatedInvoice = await invoiceRepo.GetByIdAsync(invoice.Id);
        Assert.Equal(50m, updatedInvoice!.PaidAmount);
        Assert.Equal(InvoicePaymentState.Partial, updatedInvoice.PaymentState);

        // 2. Verify Payment created
        var payment = await paymentRepo.GetByIdAsync(result.Value!.Id);
        Assert.NotNull(payment);
        Assert.Equal(50m, payment!.Amount);

        // 3. Verify Journal Entry created
        var entry = await journalRepo.GetByIdAsync(payment.JournalEntryId!.Value);
        Assert.NotNull(entry);
        Assert.True(entry!.IsBalanced);
    }

    [Fact]
    public async Task CreatePayment_OnAccount_ShouldReduceCustomerBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customerRepo = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var customer = Customer.Create(CustomerType.Retail, "C002", "Company", "Client", openingBalance: 1000m);
        customerRepo.Add(customer);
        await unitOfWork.SaveChangesAsync();

        var cmd = new CreateCustomerPaymentCommand(
            customer.Id,
            DateTime.Now,
            200m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnAccount,
            null,
            "Payment on account");

        await sender.Send(cmd);

        var balanceRes = await sender.Send(new GetCustomerBalanceQuery(customer.Id));
        Assert.Equal(800m, balanceRes.Value!.TotalBalance);
        Assert.Equal(200m, balanceRes.Value.TotalUnallocatedPayments);
    }
}
