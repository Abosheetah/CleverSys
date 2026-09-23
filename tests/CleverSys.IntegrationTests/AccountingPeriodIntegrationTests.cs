using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.Periods;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// حوكمة فترة الإغلاق المحاسبي — تُطبَّق مركزياً على كل الترحيلات عبر IPostingService
/// وعلى القيد اليدوي (CreateJournalEntryCommand) بحيث تُرفض المستندات الواقعة
/// في فترة مغلقة وتُقبل تلك الواقعة بعد حد الإغلاق.
/// </summary>
[Collection("db")]
public sealed class AccountingPeriodIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task ClosedPeriod_BlocksSalesPosting_AndManualEntry_UntilThreshold()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();

        await fixture.EnsureShiftOpenAsync(scope);

        var (customerId, itemId, itemUnitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "P7");
        var accountId = (await accounts.Query().AsNoTracking().FirstAsync().ConfigureAwait(false)).Id;

        var closedThrough = DateTime.Today.AddDays(-1);
        var update = await sender.Send(new UpdateAccountingPeriodCommand(closedThrough));
        Assert.True(update.IsSuccess, update.Error);

        try
        {
            // فاتورة بيع داخل الفترة المغلقة تُرفض
            var blockedSale = await sender.Send(new CreateSalesInvoiceCommand(
                closedThrough,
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
                    new SalesLineRequest(itemId, itemUnitId, Quantity: 1m, DefaultPrice: 100m, FinalPrice: 100m, DiscountAmount: 0m),
                ]));
            Assert.False(blockedSale.IsSuccess);
            Assert.Contains("مُقفلة", blockedSale.Error);

            // فاتورة بيع بعد حد الإغلاق تُقبل
            var allowedSale = await sender.Send(new CreateSalesInvoiceCommand(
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
                    new SalesLineRequest(itemId, itemUnitId, Quantity: 1m, DefaultPrice: 100m, FinalPrice: 100m, DiscountAmount: 0m),
                ]));
            Assert.True(allowedSale.IsSuccess, allowedSale.Error);

            // قيد يدوي داخل الفترة المغلقة يُرفض (مسار غير IPostingService)
            var blockedEntry = await sender.Send(new CreateJournalEntryCommand(
                closedThrough,
                "قيد في فترة مغلقة",
                CreatedByUserId: fixture.AdminUserId,
                Lines:
                [
                    new JournalEntryLineRequest(accountId, Debit: 10m, Credit: 0m, null),
                    new JournalEntryLineRequest(accountId, Debit: 0m, Credit: 10m, null),
                ]));
            Assert.False(blockedEntry.IsSuccess);
            Assert.Contains("مُقفلة", blockedEntry.Error);

            // قيد يدوي بعد حد الإغلاق يُقبل
            var allowedEntry = await sender.Send(new CreateJournalEntryCommand(
                DateTime.Today,
                "قيد بعد الإغلاق",
                CreatedByUserId: fixture.AdminUserId,
                Lines:
                [
                    new JournalEntryLineRequest(accountId, Debit: 5m, Credit: 0m, null),
                    new JournalEntryLineRequest(accountId, Debit: 0m, Credit: 5m, null),
                ]));
            Assert.True(allowedEntry.IsSuccess, allowedEntry.Error);
        }
        finally
        {
            var reset = await sender.Send(new UpdateAccountingPeriodCommand(null));
            Assert.True(reset.IsSuccess, reset.Error);
        }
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

        var customer = Customer.Create(CustomerType.Retail, $"CUS-{suffix}", "عميل فترة الإغلاق", "عميل فترة الإغلاق");
        customers.Add(customer);

        var item = Item.Create($"ITM-{suffix}", $"صنف {suffix}", 10m, 100m);
        item.AddUnit(piece.Id, 1, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 100m, dangerQuantity: 0m);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();

        return (customer.Id, item.Id, item.Units.First().Id, warehouse.Id);
    }
}