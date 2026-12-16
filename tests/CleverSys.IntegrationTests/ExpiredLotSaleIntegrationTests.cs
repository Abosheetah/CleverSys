using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// البيع من دفعة منتهية: ممنوع من غير تأكيد صريح، ومسموح ومُسجَّل على الفاتورة بعد التأكيد.
/// </summary>
[Collection("db")]
public sealed class ExpiredLotSaleIntegrationTests(TestFixture fixture)
{
    private static async Task<(Guid ItemId, Guid ItemUnitId)> SeedItemWithExpiredLotAsync(IServiceProvider services, string code)
    {
        var items = services.GetRequiredService<IRepository<Item>>();
        var units = services.GetRequiredService<IRepository<UnitOfMeasure>>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var fifo = services.GetRequiredService<IFifoCostService>();

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");

        var item = Item.Create(code, $"صنف صلاحية {code}", 10m, 100m);
        var unit = item.AddUnit(piece.Id, 1m, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 50m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        fifo.AddLayer(
            item.Id,
            warehouse.Id,
            10m,
            10m,
            DateTime.Today.AddDays(-60),
            "PurchaseReceipt",
            lotNumber: "LOT-EXPIRED",
            expiryDate: DateOnly.FromDateTime(DateTime.Today.AddDays(-3)));
        await unitOfWork.SaveChangesAsync();

        return (item.Id, unit.Id);
    }

    [Fact]
    public async Task SellingFromExpiredLot_WithoutConfirmation_Fails()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var sender = services.GetRequiredService<ISender>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var context = services.GetRequiredService<AppDbContext>();

        await fixture.EnsureShiftOpenAsync(scope);
        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var (itemId, unitId) = await SeedItemWithExpiredLotAsync(services, $"EXPN{Guid.NewGuid():N}"[..16]);

        var before = await context.SalesInvoices.AsNoTracking().CountAsync();

        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 200m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(itemId, unitId, 2m, 100m, 100m, 0m)]));

        Assert.False(sale.IsSuccess);
        Assert.Contains("منتهية", sale.Error ?? string.Empty);

        var after = await context.SalesInvoices.AsNoTracking().CountAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task SellingFromExpiredLot_WithConfirmation_PostsAndRecordsTheWarning()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var sender = services.GetRequiredService<ISender>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var context = services.GetRequiredService<AppDbContext>();

        await fixture.EnsureShiftOpenAsync(scope);
        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var (itemId, unitId) = await SeedItemWithExpiredLotAsync(services, $"EXPY{Guid.NewGuid():N}"[..16]);

        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 200m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "ملاحظة الكاشير",
            Items: [new SalesLineRequest(itemId, unitId, 2m, 100m, 100m, 0m)],
            AllowExpiredLots: true));

        Assert.True(sale.IsSuccess, sale.Error);

        var saved = await context.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == sale.Value!.Id);
        Assert.Contains("ملاحظة الكاشير", saved.Notes ?? string.Empty);
        Assert.Contains("بيع من دفعة منتهية", saved.Notes ?? string.Empty);
        Assert.Contains("LOT-EXPIRED", saved.Notes ?? string.Empty);
    }
}
