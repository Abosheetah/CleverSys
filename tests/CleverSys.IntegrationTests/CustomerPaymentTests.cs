using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using CleverSys.Application.Features.Sales;
using CustomerPayments = CleverSys.Application.Features.CustomerPayments;

namespace CleverSys.IntegrationTests;

/// <summary>
/// سندات القبض على قاعدة بيانات حقيقية — السداد على الحساب، ومطابقة (Reconcile)
/// السندات المرتبطة بفواتير، ورفض المطابقة التي تتجاوز المتاح.
/// </summary>
[Collection("db")]
public sealed class CustomerPaymentTests(TestFixture fixture)
{
    [Fact]
    public async Task CreatePaymentOnAccount_ShouldDecreaseCustomerBalance_ButNotAffectInvoice()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var unitsOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var (customerId, itemId, itemUnitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "CPT-AP-1");

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            customerId,
            warehouseId,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: fixture.AdminUserId,
            PaidAmount: 0m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items:
            [
                new SalesLineRequest(itemId, itemUnitId, Quantity: 1m, DefaultPrice: 1000m, FinalPrice: 1000m, DiscountAmount: 0m),
            ]));
        Assert.True(sold.IsSuccess, sold.Error);

        var result = await sender.Send(new CustomerPayments.CreateCustomerPaymentCommand(
            customerId,
            DateTime.Today,
            400m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnAccount,
            CashierShiftId: null,
            Notes: "دفعة على الحساب",
            Allocations: null));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(400m, result.Value!.Amount);

        // الفاتورة لم تتأثر إطلاقاً
        var invoice = await invoices.GetByIdAsync(sold.Value!.Id);
        Assert.NotNull(invoice);
        Assert.Equal(0m, invoice!.PaidAmount);
        Assert.Equal(InvoicePaymentState.Unpaid, invoice.PaymentState);

        // الرصيد نقص بمقدار الدفعة وتظهر دفعة غير مخصصة
        var balance = await sender.Send(new CustomerPayments.GetCustomerBalanceQuery(customerId));
        Assert.True(balance.IsSuccess, balance.Error);
        Assert.Equal(600m, balance.Value!.TotalBalance);
        Assert.Equal(400m, balance.Value.TotalUnallocatedPayments);
    }

    [Fact]
    public async Task ReconcilePayment_ShouldUpdateInvoiceStatus_AndDecreaseUnallocatedAmount()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var payments = scope.ServiceProvider.GetRequiredService<IRepository<CustomerPayment>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var customer = Customer.Create(CustomerType.Retail, "CPT-RC-1", "عميل المطابقة", "عميل المطابقة");
        customers.Add(customer);

        var (itemId, itemUnitId) = await IntegrationTestHelpers.CreateItemAsync(scope, "ITM-CPT-RC-1");
        var invoice = SalesInvoice.Create("INV-CPT-2", DateTime.Today, customer.Id, paymentType: PaymentType.Credit);
        invoice.AddItem(itemId, itemUnitId, 1m, 1000m, 1000m);
        invoice.MarkPosted();
        invoices.Add(invoice);
        await unitOfWork.SaveChangesAsync();

        // سند مرتبط بفواتير (OnInvoice) بتخصيص جزئي — يبقى مهماً للمطابقة اللاحقة
        var created = await sender.Send(new CustomerPayments.CreateCustomerPaymentCommand(
            customer.Id,
            DateTime.Today,
            600m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnInvoice,
            CashierShiftId: null,
            Notes: "سند بانتظار المطابقة",
            Allocations:
            [
                new CustomerPayments.CreatePaymentAllocationRequest(invoice.Id, 100m),
            ]));
        Assert.True(created.IsSuccess, created.Error);

        var reconcile = await sender.Send(new CustomerPayments.ReconcileCustomerPaymentCommand(
            created.Value!.Id,
            [new CustomerPayments.CreatePaymentAllocationRequest(invoice.Id, 500m)]));
        Assert.True(reconcile.IsSuccess, reconcile.Error);

        var updatedInvoice = await invoices.GetByIdAsync(invoice.Id);
        Assert.NotNull(updatedInvoice);
        Assert.Equal(600m, updatedInvoice!.PaidAmount);
        Assert.Equal(InvoicePaymentState.Partial, updatedInvoice.PaymentState);

        var updatedPayment = await payments.GetByIdAsync(created.Value.Id);
        Assert.NotNull(updatedPayment);
        Assert.Equal(600m, updatedPayment!.AllocatedTotal);
        Assert.Equal(0m, updatedPayment.Amount - updatedPayment.AllocatedTotal);
    }

    [Fact]
    public async Task ReconcilePayment_ShouldFail_WhenAmountExceedsUnallocated()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var customer = Customer.Create(CustomerType.Retail, "CPT-RC-2", "عميل تجاوز المطابقة", "عميل تجاوز");
        customers.Add(customer);

        var (itemId, itemUnitId) = await IntegrationTestHelpers.CreateItemAsync(scope, "ITM-CPT-RC-2");
        var invoice = SalesInvoice.Create("INV-CPT-3", DateTime.Today, customer.Id, paymentType: PaymentType.Credit);
        invoice.AddItem(itemId, itemUnitId, 1m, 100m, 100m);
        invoice.MarkPosted();
        invoices.Add(invoice);
        await unitOfWork.SaveChangesAsync();

        // سند صغير مُخصّص بالكامل — لا توجد قيمة عالقة للمطابقة
        var created = await sender.Send(new CustomerPayments.CreateCustomerPaymentCommand(
            customer.Id,
            DateTime.Today,
            100m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnInvoice,
            CashierShiftId: null,
            Notes: "سند صغير",
            Allocations:
            [
                new CustomerPayments.CreatePaymentAllocationRequest(invoice.Id, 100m),
            ]));
        Assert.True(created.IsSuccess, created.Error);

        // تخصيص 500 على سند قيمته 100 يجب أن يفشل ولن يُمسّ الفاتورة
        var reconcile = await sender.Send(new CustomerPayments.ReconcileCustomerPaymentCommand(
            created.Value!.Id,
            [new CustomerPayments.CreatePaymentAllocationRequest(invoice.Id, 500m)]));

        Assert.False(reconcile.IsSuccess);
        Assert.Contains("يتجاوز", reconcile.Error);

        var unchanged = await invoices.GetByIdAsync(invoice.Id);
        Assert.Equal(100m, unchanged!.PaidAmount);
    }

    private static async Task<(Guid CustomerId, Guid ItemId, Guid ItemUnitId, Guid WarehouseId)> CreateCustomerAndItemAsync(IServiceScope scope, string suffix)
    {
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, $"CUS-{suffix}", "عميل الاختبار", "عميل الاختبار");
        customers.Add(customer);

        var item = Item.Create($"ITM-{suffix}", $"صنف {suffix}", 10m, 20m);
        item.AddUnit(piece.Id, 1, 10m, 20m);
        item.AddStock(warehouse.Id, openingQuantity: 100m, dangerQuantity: 0m);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();

        return (customer.Id, item.Id, item.Units.First().Id, warehouse.Id);
    }
}
