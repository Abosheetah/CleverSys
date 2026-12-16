using CleverSys.Application.Features.Reports;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// تقرير الركود وتقرير الصلاحية على قاعدة في الذاكرة:
/// استثناء الأصناف الموقوفة، حد الـ20% بين الراكد والبطيء، والدفعات المنتهية والتي هتنتهي.
/// </summary>
public sealed class DeadStockAndExpiryReportTests
{
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static AppDbContext NewContext()
        => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"reports-{Guid.NewGuid():N}")
            .Options);

    private static async Task<(Item Item, ItemUnit Unit)> SeedItemAsync(
        AppDbContext context,
        string code,
        decimal openingQuantity,
        bool isActive = true)
    {
        var piece = await context.UnitOfMeasures.FirstOrDefaultAsync(u => u.Name == "قطعة");
        if (piece is null)
        {
            piece = UnitOfMeasure.Create("قطعة", "ق", isBaseUnit: true);
            context.UnitOfMeasures.Add(piece);
            await context.SaveChangesAsync();
        }

        var item = Item.Create(code, "صنف " + code, 10m, 100m);
        var unit = item.AddUnit(piece.Id, 1m, 10m, 100m);
        item.AddStock(WarehouseId, openingQuantity: openingQuantity, dangerQuantity: 0m);
        item.SeedAverageCostFromOpeningStock(10m);
        if (!isActive)
        {
            item.SetActive(false);
        }

        context.Items.Add(item);
        await context.SaveChangesAsync();

        return (item, unit);
    }

    private static async Task SellAsync(AppDbContext context, Item item, ItemUnit unit, decimal quantity, DateTime when)
    {
        var invoice = SalesInvoice.Create($"SI-{Guid.NewGuid():N}"[..14], when, null, WarehouseId, PaymentType.Cash);
        invoice.AddItem(item.Id, unit.Id, quantity, 100m, 100m);
        invoice.MarkPosted();
        context.SalesInvoices.Add(invoice);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task DeadStockReport_ExcludesStoppedItems()
    {
        using var context = NewContext();
        var (active, _) = await SeedItemAsync(context, "DS-ACTIVE", 10m);
        var (stopped, _) = await SeedItemAsync(context, "DS-STOPPED", 20m, isActive: false);

        var handler = new GetDeadStockReportQueryHandler(
            new Repository<Item>(context),
            new Repository<SalesInvoiceItem>(context));

        var result = await handler.Handle(new GetDeadStockReportQuery(90), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;
        Assert.Contains(report.Rows, r => r.ItemId == active.Id);
        Assert.DoesNotContain(report.Rows, r => r.ItemId == stopped.Id);

        // قيمة المخزون الإجمالية للأصناف النشطة بس: 10 × 10 = 100
        Assert.Equal(100m, report.TotalStockValue);
        Assert.Equal(1, report.DeadCount);
    }

    [Fact]
    public async Task DeadStockReport_TwentyPercentBoundary_IsNotSlow()
    {
        using var context = NewContext();
        var (exactlyTwenty, exactlyUnit) = await SeedItemAsync(context, "DS-20", 100m);
        var (underTwenty, underUnit) = await SeedItemAsync(context, "DS-19", 100m);

        await SellAsync(context, exactlyTwenty, exactlyUnit, 20m, DateTime.Today.AddDays(-5));
        await SellAsync(context, underTwenty, underUnit, 19m, DateTime.Today.AddDays(-5));

        var handler = new GetDeadStockReportQueryHandler(
            new Repository<Item>(context),
            new Repository<SalesInvoiceItem>(context));

        var result = await handler.Handle(new GetDeadStockReportQuery(90), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;

        // ٢٠٪ بالظبط مش بطيء — الحد نفسه مش داخل البطء.
        Assert.DoesNotContain(report.Rows, r => r.ItemId == exactlyTwenty.Id);
        // ١٩٪ بطيء.
        Assert.Contains(report.Rows, r => r.ItemId == underTwenty.Id && r.IsSlow && !r.IsDead);
    }

    [Fact]
    public async Task ExpiryReport_ListsExpiredAndExpiring_AndSkipsLotsWithoutExpiry()
    {
        using var context = NewContext();
        var fifo = new FifoCostService(context);
        var (item, _) = await SeedItemAsync(context, "EXP-ITEM", 12m);

        var today = DateOnly.FromDateTime(DateTime.Today);

        // دفعة منتهية: ٥ × ١٠ = ٥٠
        fifo.AddLayer(item.Id, WarehouseId, 5m, 10m, DateTime.Today.AddDays(-30), "PurchaseReceipt",
            lotNumber: "LOT-EXPIRED", expiryDate: today.AddDays(-5));
        // دفعة هتنتهي خلال المدة: ٤ × ١٠ = ٤٠
        fifo.AddLayer(item.Id, WarehouseId, 4m, 10m, DateTime.Today.AddDays(-10), "PurchaseReceipt",
            lotNumber: "LOT-SOON", expiryDate: today.AddDays(10));
        // دفعة بدون صلاحية: مش بتظهر في تقرير الصلاحية
        fifo.AddLayer(item.Id, WarehouseId, 3m, 10m, DateTime.Today.AddDays(-2), "PurchaseReceipt",
            lotNumber: "LOT-NO-EXPIRY");
        await context.SaveChangesAsync();

        var handler = new GetExpiryReportQueryHandler(
            new Repository<InventoryCostLayer>(context),
            new Repository<Item>(context));

        var result = await handler.Handle(new GetExpiryReportQuery(WithinDays: 30), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;

        Assert.Equal(2, report.Rows.Count);
        Assert.DoesNotContain(report.Rows, r => r.LotNumber == "LOT-NO-EXPIRY");

        var expired = report.Rows.Single(r => r.LotNumber == "LOT-EXPIRED");
        Assert.True(expired.IsExpired);
        Assert.Equal(-5, expired.DaysLeft);
        Assert.Equal(50m, expired.StockValue);

        var expiring = report.Rows.Single(r => r.LotNumber == "LOT-SOON");
        Assert.False(expiring.IsExpired);
        Assert.Equal(10, expiring.DaysLeft);
        Assert.Equal(40m, expiring.StockValue);

        Assert.Equal(1, report.ExpiredCount);
        Assert.Equal(50m, report.ExpiredValue);
        Assert.Equal(1, report.ExpiringCount);
        Assert.Equal(40m, report.ExpiringValue);
    }
}
