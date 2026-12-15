using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Reports;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// مسارات التكلفة الثلاثة على قاعدة SQL حقيقية (مش InMemory):
/// مرتجع بيع جزئي متكرر، مرتجع شراء بيسحب من طبقات الفاتورة وبعده بيع بيعدّي طبقتين،
/// وتقرير ربح تاريخي ما بيتغيرش بعد شراء بسعر جديد.
/// </summary>
[Collection("db")]
public sealed class CostFlowSqlIntegrationTests(TestFixture fixture)
{
    private static Item NewItem(string suffix) =>
        Item.Create($"ITM-SQLCOST-{suffix}-{Guid.NewGuid():N}"[..40], $"صنف تكلفة SQL {suffix}", 10m, 20m);

    private static async Task<(Item Item, Guid WarehouseId)> SeedItemAsync(IServiceProvider services, string suffix)
    {
        var items = services.GetRequiredService<IRepository<Item>>();
        var units = services.GetRequiredService<IRepository<UnitOfMeasure>>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var warehouse = await warehouses.Query().FirstAsync();

        var item = NewItem(suffix);
        item.AddUnit(piece.Id, conversionFactor: 1m, purchaseCost: 10m, defaultSellingPrice: 20m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        return (item, warehouse.Id);
    }

    [Fact]
    public async Task SuccessivePartialReturns_OnSql_RestoreTheOriginalLayer()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var (item, warehouseId) = await SeedItemAsync(services, "RET");

        var context = services.GetRequiredService<AppDbContext>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var fifo = services.GetRequiredService<IFifoCostService>();

        var salesLineId = Guid.NewGuid();

        fifo.AddLayer(item.Id, warehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt");
        await unitOfWork.SaveChangesAsync();

        var sold = await fifo.ConsumeAsync(
            item.Id, warehouseId, 10m, 99m, "SalesIssue", new DateTime(2026, 12, 2), null, salesLineId);
        Assert.Equal(100m, sold.Value);
        await unitOfWork.SaveChangesAsync();

        var first = await fifo.RestoreAsync(
            item.Id, warehouseId, salesLineId, 4m, 99m, "SalesReturn", new DateTime(2026, 12, 3));
        await unitOfWork.SaveChangesAsync();
        var second = await fifo.RestoreAsync(
            item.Id, warehouseId, salesLineId, 6m, 99m, "SalesReturn", new DateTime(2026, 12, 4));
        await unitOfWork.SaveChangesAsync();

        // قبل الإصلاح: التاني كان بيرجع بمتوسط الصنف (99) بدل تكلفة الطبقة (10).
        Assert.Equal(40m, first.Value);
        Assert.Equal(60m, second.Value);

        var layer = await context.InventoryCostLayers.AsNoTracking()
            .FirstAsync(l => l.ItemId == item.Id && l.WarehouseId == warehouseId);
        Assert.Equal(10m, layer.RemainingQuantity);

        var movements = await context.InventoryCostConsumptions.AsNoTracking()
            .Where(c => c.SourceLineId == salesLineId)
            .ToListAsync();
        Assert.Equal(3, movements.Count);
        // صافي الحركات = صفر: الكمية اتستهلكت ١٠ واترجع منها ٤ ثم ٦.
        Assert.Equal(0m, movements.Sum(m => m.Quantity));
    }

    [Fact]
    public async Task PurchaseReturn_OnSql_ConsumesInvoiceLayers_AndLaterSaleCrossesLayers()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var (item, warehouseId) = await SeedItemAsync(services, "PRET");

        var context = services.GetRequiredService<AppDbContext>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var fifo = services.GetRequiredService<IFifoCostService>();

        var purchaseInvoiceId = Guid.NewGuid();

        fifo.AddLayer(item.Id, warehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt", purchaseInvoiceId, "PUR-1");
        await unitOfWork.SaveChangesAsync();

        var returned = await fifo.ConsumeFromPurchaseAsync(
            item.Id, warehouseId, purchaseInvoiceId, 5m, 10m, "PurchaseReturn",
            new DateTime(2026, 12, 2), null, Guid.NewGuid());
        await unitOfWork.SaveChangesAsync();
        Assert.Equal(50m, returned.Value);

        var firstLayer = await context.InventoryCostLayers.AsNoTracking()
            .FirstAsync(l => l.ItemId == item.Id && l.WarehouseId == warehouseId);
        Assert.Equal(5m, firstLayer.RemainingQuantity);

        var firstSale = await fifo.ConsumeAsync(
            item.Id, warehouseId, 5m, 99m, "SalesIssue", new DateTime(2026, 12, 3), null, Guid.NewGuid());
        await unitOfWork.SaveChangesAsync();
        Assert.Equal(50m, firstSale.Value);

        fifo.AddLayer(item.Id, warehouseId, 5m, 20m, new DateTime(2026, 12, 4), "PurchaseReceipt", Guid.NewGuid(), "PUR-2");
        await unitOfWork.SaveChangesAsync();

        var secondSale = await fifo.ConsumeAsync(
            item.Id, warehouseId, 5m, 99m, "SalesIssue", new DateTime(2026, 12, 5), null, Guid.NewGuid());
        await unitOfWork.SaveChangesAsync();

        // قبل الإصلاح: الطبقة القديمة كانت بتفضل بكامل كميتها، فالبيع ده كان ياخد 10 بدل 20.
        Assert.Equal(100m, secondSale.Value);
    }

    [Fact]
    public async Task ProfitReport_OnSql_UsesCostRecordedAtSaleTime()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var (item, warehouseId) = await SeedItemAsync(services, "REPORT");

        var context = services.GetRequiredService<AppDbContext>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var fifo = services.GetRequiredService<IFifoCostService>();

        var invoice = SalesInvoice.Create(
            $"SI-SQLCOST-{Guid.NewGuid():N}"[..30],
            new DateTime(2026, 12, 2, 10, 0, 0),
            null,
            warehouseId,
            PaymentType.Cash);
        invoice.AddItem(item.Id, item.Units.Single().Id, 2m, 20m, 20m);
        invoice.MarkPosted();
        context.SalesInvoices.Add(invoice);
        await unitOfWork.SaveChangesAsync();

        var salesLine = invoice.Items.Single();

        fifo.AddLayer(item.Id, warehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt", Guid.NewGuid());
        await unitOfWork.SaveChangesAsync();

        var soldCost = await fifo.ConsumeAsync(
            item.Id, warehouseId, 2m, 10m, "SalesIssue", invoice.InvoiceDate, invoice.Id, salesLine.Id);
        await unitOfWork.SaveChangesAsync();
        Assert.Equal(20m, soldCost.Value);

        // شراء بسعر أعلى بعد البيع: متوسط الصنف بيتغير، لكن تكلفة البيع المسجلة ما تتغيرش.
        item.ApplyPurchaseCost(8m, 5m, 20m, new DateTime(2026, 12, 10));
        await unitOfWork.SaveChangesAsync();

        var handler = new GetItemProfitReportQueryHandler(
            new Repository<SalesInvoiceItem>(context),
            new Repository<InventoryCostConsumption>(context),
            new Repository<SalesReturnItem>(context));

        var result = await handler.Handle(
            new GetItemProfitReportQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var row = result.Value!.Rows.Single(r => r.ItemId == item.Id);
        Assert.Equal(40m, row.Revenue);
        Assert.Equal(20m, row.Cost);
        Assert.Equal(20m, row.Profit);
    }
}
