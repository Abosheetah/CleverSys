using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Purchases;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// خصم سطر فاتورة الشراء جزء من تكلفة الشراء الفعلية:
/// طبقة التكلفة ومتوسط تكلفة الصنف بيتحسبوا من صافي السطر (السعر × الكمية − الخصم)،
/// وده نفس المبلغ اللي بيتسجل في حساب المخزون بالقيد.
/// </summary>
[Collection("db")]
public sealed class PurchaseDiscountCostIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task LineDiscount_ReducesLayerCostAndAverageCost()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var sender = services.GetRequiredService<ISender>();
        var suppliers = services.GetRequiredService<IRepository<Supplier>>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var items = services.GetRequiredService<IRepository<Item>>();
        var units = services.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var context = services.GetRequiredService<AppDbContext>();

        await fixture.EnsureShiftOpenAsync(scope);

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var suffix = Guid.NewGuid().ToString("N")[..6];

        var supplier = Supplier.Create(SupplierType.Local, $"DSC-SUP-{suffix}", "مورد خصم الشراء", "مورد خصم");
        var item = Item.Create($"DSC-ITM-{suffix}", "صنف خصم الشراء", 10m, 100m);
        item.AddUnit(piece.Id, 1m, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 0m, dangerQuantity: 0m);

        suppliers.Add(supplier);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        // ١٠٠ وحدة بـ١٠ = ١٠٠٠، خصم سطر ١٠٠، يعني تكلفة الوحدة الحقيقية ٩.
        var purchase = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            supplier.Id,
            warehouse.Id,
            PaymentType.Cash,
            CreatedByUserId: null,
            PaidAmount: 900m,
            Notes: "خصم سطر فاتورة الشراء",
            Items: [new PurchaseLineRequest(item.Id, item.Units.First().Id, 100m, 10m, 100m)]));

        Assert.True(purchase.IsSuccess, purchase.Error);
        Assert.Equal(900m, purchase.Value!.Total);

        var savedItem = await context.Items.AsNoTracking().FirstAsync(i => i.Id == item.Id);
        Assert.Equal(9m, savedItem.AverageCost);

        var layer = await context.InventoryCostLayers.AsNoTracking()
            .FirstAsync(l => l.ItemId == item.Id && l.WarehouseId == warehouse.Id);
        Assert.Equal(9m, layer.UnitCost);
        Assert.Equal(100m, layer.RemainingQuantity);
        Assert.Equal(900m, layer.RemainingQuantity * layer.UnitCost);
    }
}
