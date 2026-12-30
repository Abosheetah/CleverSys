using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// خصم على إجمالي الفاتورة (مش على بند) على قاعدة بيانات حقيقية:
/// الإجمالي ينزل بالخصم، والمديونية والقيد المحاسبي يمشوا على الصافي،
/// والخصم يتخزن في عمود الفاتورة نفسه (مش مدمج في أسعار البنود).
/// </summary>
[Collection("db")]
public sealed class InvoiceDiscountIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task InvoiceDiscount_ReducesTotalAndCustomerBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "ID-CUS", "عميل خصم الفاتورة", "عميل الخصم");
        customers.Add(customer);

        var item = Item.Create("ID-ITM", "صنف خصم الفاتورة", 60m, 100m);
        item.AddUnit(piece.Id, 1, 60m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 50m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        // بندين × 100 = 200، وعليه خصم فاتورة 30 → الإجمالي 170.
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
            Notes: "بيع آجل بخصم على الفاتورة",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 2m, 100m, 100m, 0m)],
            InvoiceDiscount: 30m));

        Assert.True(sale.IsSuccess, sale.Error);
        Assert.Equal(200m, sale.Value!.SubTotal);
        Assert.Equal(0m, sale.Value.DiscountAmount);
        Assert.Equal(30m, sale.Value.InvoiceDiscountAmount);
        Assert.Equal(170m, sale.Value.Total);
        Assert.Equal(170m, sale.Value.RemainingAmount);

        // أسعار البنود ما اتلمستش: الخصم على الفاتورة، مش مدمج في سعر الوحدة.
        var line = Assert.Single(sale.Value.Items);
        Assert.Equal(100m, line.FinalPrice);

        // المدون على العميل = الصافي بعد الخصم.
        var balance = await sender.Send(new GetCustomerBalanceQuery(customer.Id));
        Assert.True(balance.IsSuccess, balance.Error);
        Assert.Equal(170m, balance.Value!.TotalBalance);

        // القيد المحاسبي بيسجل الإيراد بالصافي.
        var journalEntries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var entry = await journalEntries.Query()
            .Include(e => e.Lines)
            .FirstAsync(e => e.SourceType == PostingSourceType.SalesInvoice && e.SourceId == sale.Value.Id);
        var revenueLine = entry.Lines.Single(l => l.Credit > 0 && l.Description != null && l.Description.Contains("المبيعات"));
        Assert.Equal(170m, revenueLine.Credit);
    }

    [Fact]
    public async Task InvoiceDiscount_MoreThanTheNetTotal_IsClampedAndSaleStillBalances()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "ID-CUS2", "عميل خصم زايد", "عميل الخصم الزايد");
        customers.Add(customer);

        var item = Item.Create("ID-ITM2", "صنف خصم زايد", 40m, 100m);
        item.AddUnit(piece.Id, 1, 40m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        // الخصم أكبر من قيمة التذكرة: بيتقصّر لحد الصافي (صفر) والفاتورة تفضل متوازنة.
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
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 1m, 100m, 100m, 0m)],
            InvoiceDiscount: 250m));

        Assert.True(sale.IsSuccess, sale.Error);
        Assert.Equal(100m, sale.Value!.InvoiceDiscountAmount);
        Assert.Equal(0m, sale.Value.Total);
        Assert.Equal(0m, sale.Value.RemainingAmount);
    }
}
