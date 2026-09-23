using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Reports;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class InventoryReportTests(TestFixture fixture)
{
    private static int _invSeq;

    [Fact]
    public async Task GetInventoryByWarehouse_ReturnsPerWarehouseQuantitiesAndTotals()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var seq = Interlocked.Increment(ref _invSeq);
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var main = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var second = Warehouse.Create($"WH-INV-{seq}", "مخزن الجرد الثاني");
        warehouses.Add(second);
        await unitOfWork.SaveChangesAsync();

        var itemA = Item.Create($"INV-A-{seq}", "صنف جرد أول", 10m, 100m);
        itemA.AddUnit(piece.Id, 1, 10m, 100m);
        itemA.AddStock(main.Id, openingQuantity: 50m, dangerQuantity: 0m);
        itemA.AddStock(second.Id, openingQuantity: 30m, dangerQuantity: 0m);
        items.Add(itemA);

        var itemB = Item.Create($"INV-B-{seq}", "صنف جرد ثانٍ", 5m, 50m);
        itemB.AddUnit(piece.Id, 1, 5m, 50m);
        itemB.AddStock(main.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(itemB);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new GetInventoryByWarehouseQuery());

        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;

        Assert.Contains(report.Warehouses, w => w.WarehouseId == second.Id && w.Name == "مخزن الجرد الثاني");

        var expectedTotals = new Dictionary<Guid, decimal>();
        foreach (var stock in await items.Query()
                     .Where(i => !i.IsDeleted)
                     .SelectMany(i => i.Stocks)
                     .AsNoTracking()
                     .ToListAsync())
        {
            expectedTotals[stock.WarehouseId] = expectedTotals.GetValueOrDefault(stock.WarehouseId) + stock.Quantity;
        }

        var mainSummary = report.Warehouses.Single(w => w.WarehouseId == main.Id);
        Assert.Equal(expectedTotals[main.Id], mainSummary.TotalQuantity);
        Assert.True(mainSummary.TotalQuantity >= 60m);
        var secondSummary = report.Warehouses.Single(w => w.WarehouseId == second.Id);
        Assert.Equal(30m, secondSummary.TotalQuantity);
        Assert.Equal(expectedTotals[second.Id], secondSummary.TotalQuantity);

        var rowA = report.Items.Single(i => i.Code == $"INV-A-{seq}");
        Assert.Equal("صنف جرد أول", rowA.Name);
        Assert.Equal("قطعة", rowA.UnitName);
        Assert.Equal(80m, rowA.TotalQuantity);
        Assert.Equal(80m, rowA.TotalAvailable);
        Assert.Contains(rowA.Stocks, s => s.WarehouseId == main.Id && s.Quantity == 50m && s.AvailableQuantity == 50m);
        Assert.Contains(rowA.Stocks, s => s.WarehouseId == second.Id && s.Quantity == 30m);
        Assert.Single(rowA.Stocks, s => s.WarehouseId == main.Id);

        var rowB = report.Items.Single(i => i.Code == $"INV-B-{seq}");
        Assert.Equal(10m, rowB.TotalQuantity);
        Assert.Equal(10m, rowB.TotalAvailable);
        Assert.Contains(rowB.Stocks, s => s.WarehouseId == main.Id && s.Quantity == 10m);
        Assert.DoesNotContain(rowB.Stocks, s => s.WarehouseId == second.Id);
    }
}