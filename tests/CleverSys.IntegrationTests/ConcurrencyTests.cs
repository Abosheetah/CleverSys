using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// اختبارات الحمل والتزامن: تنفيذ عدد كبير من العمليات بالتوازي على قاعدة SQL حقيقية
/// (كل عملية في scope مستقل)، للكشف عن فشل التنبيه/التطبيق، وحالات السباق في
/// ترقيم المستندات، ومواطن الاختناق (deadlock).
/// </summary>
[Collection("db")]
public sealed class ConcurrencyTests(TestFixture fixture)
{
    private const int ParallelCount = 12;

    [Fact]
    public async Task ParallelSales_AllSucceed_WithUniqueNumbers()
    {
        var (customerId, itemId, itemUnitId, warehouseId, _) = await SetupAsync();

        var tasks = Enumerable.Range(0, ParallelCount)
            .Select(n => CreateOneSaleAsync(customerId, itemId, itemUnitId, warehouseId, n));
        var results = await Task.WhenAll(tasks);

        // كل الصفقات نجحت.
        var failures = results.Where(r => !r.Success).Select(r => r.Error).ToArray();
        Assert.True(failures.Length == 0, string.Join(Environment.NewLine, failures));

        // الترقيم لاحق بلا تكرار — يقبض على أي حالة سباق في SequentialNumberGenerator.
        var numbers = results.Select(r => r.Number!).Where(n => n is not null).ToArray();
        Assert.Equal(ParallelCount, numbers.Distinct().Count());
    }

    [Fact]
    public async Task ParallelIdempotentReadsAndWrites_DoNotDeadlock()
    {
        var (customerId, itemId, itemUnitId, warehouseId, barcode) = await SetupAsync();

        var tasks = Enumerable.Range(0, ParallelCount)
            .Select(async n => n % 2 == 0
                ? (await CreateOneSaleAsync(customerId, itemId, itemUnitId, warehouseId, n + 100)).Success
                : await FindItemByBarcodeAsync(barcode));
        var results = await Task.WhenAll(tasks);

        foreach (var r in results)
        {
            Assert.True(r, "عملية متوازية فشلت أو أنها سببت سباقاً.");
        }
    }

    private async Task<(Guid CustomerId, Guid ItemId, Guid ItemUnitId, Guid WarehouseId, string Barcode)> SetupAsync()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();

        var customer = Customer.Create(CustomerType.Retail, $"CONC-{Guid.NewGuid():N}"[..20], "Concurrent", "Load");
        customers.Add(customer);

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var item = Item.Create($"ITM-CONC-{Guid.NewGuid():N}"[..12], "صنف حمل", 10m, 100m);
        var barcode = $"CONC-{Guid.NewGuid():N}";
        item.AddBarcode(barcode);
        item.AddUnit(piece.Id, 1, 10m, 100m);
        items.Add(item);

        var main = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        item.AddStock(main.Id, openingQuantity: 1000m, dangerQuantity: 0m);

        await unitOfWork.SaveChangesAsync();
        return (customer.Id, item.Id, item.Units.First().Id, main.Id, barcode);
    }

    private async Task<(bool Success, string? Number, string Error)> CreateOneSaleAsync(
        Guid customerId, Guid itemId, Guid itemUnitId, Guid warehouseId, int seq)
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            customerId,
            warehouseId,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: fixture.AdminUserId,
            PaidAmount: 10m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: $"concurrency-{seq}",
            Items:
            [
                new SalesLineRequest(itemId, itemUnitId, Quantity: 1m, DefaultPrice: 10m, FinalPrice: 10m, DiscountAmount: 0m),
            ]));

        return result.IsSuccess
            ? (true, result.Value?.Number, string.Empty)
            : (false, null, result.Error ?? "فشلت العملية دون رسالة.");
    }

    private async Task<bool> FindItemByBarcodeAsync(string barcode)
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new FindItemByBarcodeQuery(barcode));
        return result.IsSuccess;
    }
}