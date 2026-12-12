using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// اختبار تكامل للتكلفة: الحقول الجديدة بتتحفظ وتُقرأ من قاعدة البيانات زي ما هي.
/// بيحمي من غلط في تهيئة EF أو الهجرة.
/// </summary>
[Collection("db")]
public sealed class ItemCostPersistenceIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task ApplyPurchaseCost_PersistsAverageAndLastPurchase()
    {
        using var scope = fixture.CreateScope();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var item = Item.Create($"ITM-COST-{Guid.NewGuid():N}", "صنف تكلفة 1", 10m, 100m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        item.ApplyPurchaseCost(0m, 10m, 10m, new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc));
        item.ApplyPurchaseCost(10m, 10m, 20m, new DateTime(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc));
        await unitOfWork.SaveChangesAsync();

        var reloaded = await items.Query().AsNoTracking().FirstAsync(i => i.Id == item.Id);

        Assert.Equal(15m, reloaded.AverageCost);
        Assert.Equal(20m, reloaded.LastPurchaseCost);
        Assert.NotNull(reloaded.LastPurchaseAt);
        Assert.Equal(new DateTime(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc), reloaded.LastPurchaseAt!.Value);
    }

    [Fact]
    public async Task SyncPurchaseCostFromAverage_PersistsUnitPurchaseCost()
    {
        using var scope = fixture.CreateScope();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await units.Query().FirstAsync(u => u.Name == "كرتونة");

        var item = Item.Create($"ITM-COST-{Guid.NewGuid():N}", "صنف تكلفة 2", 0m, 100m);

        // أول وحدة للصنف لازم تكون الأساسية بمعامل تحويل = 1، والكرتونة بعدها بمعامل 12.
        item.AddUnit(piece.Id, conversionFactor: 1m, purchaseCost: 0m, defaultSellingPrice: 100m);
        item.AddUnit(carton.Id, conversionFactor: 12m, purchaseCost: 0m, defaultSellingPrice: 1200m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        item.ApplyPurchaseCost(0m, 12m, 10m, new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc));
        await unitOfWork.SaveChangesAsync();

        var reloaded = await items.Query().AsNoTracking().Include(i => i.Units).FirstAsync(i => i.Id == item.Id);
        var cartonUnit = reloaded.Units.Single(u => u.UnitOfMeasureId == carton.Id);

        Assert.Equal(120m, cartonUnit.PurchaseCost);
    }
}

