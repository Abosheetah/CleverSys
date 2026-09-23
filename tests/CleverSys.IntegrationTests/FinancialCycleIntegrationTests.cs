using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Features.SupplierPayments;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// دورة مالية كاملة على قاعدة بيانات حقيقية:
/// بيع آجل → تحصيل من العميل → شراء آجل من مورد → سداد للمورد،
/// مع التحقق من أرصدة العملاء وفواتير الموردين المفتوحة والقيد المحاسبي لكل خطوة.
/// </summary>
[Collection("db")]
public sealed class FinancialCycleIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task FullFinancialCycle_ShouldBeConsistent()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var journalEntries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "FC-CUS", "عميل الدورة المالية", "عميل الدورة");
        var supplier = Supplier.Create(SupplierType.Local, "FC-SUP", "مورد الدورة المالية", "مورد الدورة");
        customers.Add(customer);
        suppliers.Add(supplier);

        var item = Item.Create("FC-ITM", "صنف الدورة المالية", 10m, 100m);
        item.AddUnit(piece.Id, 1, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 100m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        // 1) فاتورة بيع آجلة (100) → رصيد العميل يصبح 100
        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 0m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "بيع آجل",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 1m, 100m, 100m, 0m)]));

        Assert.True(sale.IsSuccess, sale.Error);
        Assert.Equal(InvoiceStatus.Posted, sale.Value!.Status);
        Assert.Equal(100m, sale.Value.Total);

        var balanceAfterSale = await sender.Send(new GetCustomerBalanceQuery(customer.Id));
        Assert.True(balanceAfterSale.IsSuccess, balanceAfterSale.Error);
        Assert.Equal(100m, balanceAfterSale.Value!.TotalBalance);

        // 2) تحصيل 100 من العميل على الحساب → الرصيد صفر ويظهر مبلغ غير مخصص
        var payment = await sender.Send(new CreateCustomerPaymentCommand(
            customer.Id,
            DateTime.Today,
            100m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnAccount,
            CashierShiftId: null,
            Notes: "تحصيل كامل",
            Allocations: null));

        Assert.True(payment.IsSuccess, payment.Error);
        Assert.Equal(100m, payment.Value!.Amount);

        var balanceAfterPayment = await sender.Send(new GetCustomerBalanceQuery(customer.Id));
        Assert.True(balanceAfterPayment.IsSuccess, balanceAfterPayment.Error);
        Assert.Equal(0m, balanceAfterPayment.Value!.TotalBalance);
        Assert.Equal(100m, balanceAfterPayment.Value.TotalUnallocatedPayments);

        // 3) فاتورة شراء آجلة (200) → تظهر كفاتورة مورد مفتوحة بالمبلغ كاملاً
        var purchase = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            supplier.Id,
            warehouse.Id,
            PaymentType.Credit,
            null,
            PaidAmount: 0m,
            Notes: "شراء آجل",
            Items: [new PurchaseLineRequest(item.Id, item.Units.First().Id, 2m, 100m, 0m)]));

        Assert.True(purchase.IsSuccess, purchase.Error);
        Assert.Equal(200m, purchase.Value!.Total);

        var openBefore = await sender.Send(new GetOpenPurchaseInvoicesQuery(supplier.Id));
        Assert.True(openBefore.IsSuccess, openBefore.Error);
        Assert.Contains(openBefore.Value!, o => o.InvoiceId == purchase.Value.Id && o.RemainingAmount == 200m);

        // 4) سداد 200 للمورد على الحساب → السند مرحّل ومبلغه غير مخصص
        var supplierPayment = await sender.Send(new CreateSupplierPaymentCommand(
            supplier.Id,
            DateTime.Today,
            200m,
            PaymentMethod.Cash,
            SupplierPaymentAllocationMode.OnAccount));

        Assert.True(supplierPayment.IsSuccess, supplierPayment.Error);
        Assert.Equal(PaymentStatus.Posted, supplierPayment.Value!.Status);
        Assert.Equal(200m, supplierPayment.Value.UnallocatedAmount);

        // السداد على الحساب لا يخصم من الفاتورة المفتوحة
        var openAfter = await sender.Send(new GetOpenPurchaseInvoicesQuery(supplier.Id));
        Assert.True(openAfter.IsSuccess, openAfter.Error);
        Assert.Contains(openAfter.Value!, o => o.InvoiceId == purchase.Value.Id && o.RemainingAmount == 200m);

        // 5) كل خطوة رحّلت قيداً محاسبياً متزناً
        var entries = await journalEntries.Query().ToListAsync();
        Assert.Contains(entries, e => e.SourceType == PostingSourceType.SalesInvoice && e.IsBalanced);
        Assert.Contains(entries, e => e.SourceType == PostingSourceType.PurchaseInvoice && e.IsBalanced);
        Assert.Contains(entries, e => e.SourceType == PostingSourceType.CustomerPayment && e.IsBalanced);
        Assert.Contains(entries, e => e.SourceType == PostingSourceType.SupplierPayment && e.IsBalanced);
    }
}
