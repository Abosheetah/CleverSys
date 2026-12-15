using CleverSys.Application.Features.Reports;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// مسارات التكلفة الحقيقية (خدمة FIFO/FEFO وتقرير الربح) على قاعدة بيانات في الذاكرة:
/// مرتجع بيع جزئي متكرر، مرتجع شراء بيسحب من طبقة الفاتورة، وتقرير ربح تاريخي
/// ما بيتغيرش لما يشتري بسعر جديد.
/// </summary>
public sealed class CostFlowTests
{
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static AppDbContext NewContext()
        => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"costflow-{Guid.NewGuid():N}")
            .Options);

    [Fact]
    public async Task SuccessivePartialReturns_RestoreTheOriginalLayerEachTime()
    {
        var itemId = Guid.NewGuid();
        var salesLineId = Guid.NewGuid();

        using var context = NewContext();
        var fifo = new FifoCostService(context);

        fifo.AddLayer(itemId, WarehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt");
        await context.SaveChangesAsync();

        var sold = await fifo.ConsumeAsync(
            itemId, WarehouseId, 10m, 99m, "SalesIssue", new DateTime(2026, 12, 2), null, salesLineId);
        Assert.Equal(100m, sold.Value);
        await context.SaveChangesAsync();

        var firstReturn = await fifo.RestoreAsync(
            itemId, WarehouseId, salesLineId, 4m, 99m, "SalesReturn", new DateTime(2026, 12, 3));
        Assert.Equal(40m, firstReturn.Value);

        // المرتجع التاني الجزئي لازم يرجع من نفس الطبقة بنفس تكلفتها (10)،
        // مش بمتوسط الصنف (99) — ده اللي كان بيحصل قبل الإصلاح.
        var secondReturn = await fifo.RestoreAsync(
            itemId, WarehouseId, salesLineId, 6m, 99m, "SalesReturn", new DateTime(2026, 12, 4));
        Assert.Equal(60m, secondReturn.Value);

        await context.SaveChangesAsync();

        var layer = await context.InventoryCostLayers.AsNoTracking().SingleAsync();
        Assert.Equal(10m, layer.RemainingQuantity);
    }

    [Fact]
    public async Task SuccessivePartialReturns_SpanningTwoLayers_RestoreEachLayerAtItsOwnCost()
    {
        var itemId = Guid.NewGuid();
        var salesLineId = Guid.NewGuid();

        using var context = NewContext();
        var fifo = new FifoCostService(context);

        fifo.AddLayer(itemId, WarehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt");
        fifo.AddLayer(itemId, WarehouseId, 10m, 20m, new DateTime(2026, 12, 2), "PurchaseReceipt");
        await context.SaveChangesAsync();

        // بيع 12: 10 من الطبقة الأولى و2 من الثانية.
        var sold = await fifo.ConsumeAsync(
            itemId, WarehouseId, 12m, 99m, "SalesIssue", new DateTime(2026, 12, 3), null, salesLineId);
        Assert.Equal(140m, sold.Value);

        await context.SaveChangesAsync();

        // مرتجع 5: كلهم من الطبقة الأولى (10) = 50.
        var firstReturn = await fifo.RestoreAsync(
            itemId, WarehouseId, salesLineId, 5m, 99m, "SalesReturn", new DateTime(2026, 12, 4));
        Assert.Equal(50m, firstReturn.Value);

        await context.SaveChangesAsync();

        // مرتجع 7: 5 الباقيين من الأولى (10) + 2 من الثانية (20) = 90.
        var secondReturn = await fifo.RestoreAsync(
            itemId, WarehouseId, salesLineId, 7m, 99m, "SalesReturn", new DateTime(2026, 12, 5));
        Assert.Equal(90m, secondReturn.Value);

        await context.SaveChangesAsync();

        var layers = await context.InventoryCostLayers.AsNoTracking().OrderBy(l => l.UnitCost).ToListAsync();
        Assert.Equal(10m, layers[0].RemainingQuantity);
        Assert.Equal(10m, layers[1].RemainingQuantity);
    }

    [Fact]
    public async Task PurchaseReturn_LeavesTheRestOfTheBatch_AndLaterSalesCrossLayersCorrectly()
    {
        var itemId = Guid.NewGuid();
        var purchaseInvoiceId = Guid.NewGuid();

        using var context = NewContext();
        var fifo = new FifoCostService(context);

        fifo.AddLayer(
            itemId, WarehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt", purchaseInvoiceId, "PUR-1");
        await context.SaveChangesAsync();

        // رجّعنا 5 للمورد: لازم يخرجوا من طبقة الفاتورة نفسها.
        var returned = await fifo.ConsumeFromPurchaseAsync(
            itemId, WarehouseId, purchaseInvoiceId, 5m, 15m, "PurchaseReturn",
            new DateTime(2026, 12, 2), null, Guid.NewGuid());
        Assert.Equal(50m, returned.Value);

        await context.SaveChangesAsync();
        var purchaseLayer = await context.InventoryCostLayers.AsNoTracking().SingleAsync();
        Assert.Equal(5m, purchaseLayer.RemainingQuantity);

        // بيع الـ5 الباقيين من نفس الدفعة بتكلفتها هي.
        var firstSale = await fifo.ConsumeAsync(
            itemId, WarehouseId, 5m, 99m, "SalesIssue", new DateTime(2026, 12, 3), null, Guid.NewGuid());
        Assert.Equal(50m, firstSale.Value);

        // شراء جديد بسعر 20: البيع بعده لازم ياخد 20 مش تكلفة الدفعة القديمة.
        fifo.AddLayer(itemId, WarehouseId, 5m, 20m, new DateTime(2026, 12, 4), "PurchaseReceipt", Guid.NewGuid(), "PUR-2");
        await context.SaveChangesAsync();

        var secondSale = await fifo.ConsumeAsync(
            itemId, WarehouseId, 5m, 99m, "SalesIssue", new DateTime(2026, 12, 5), null, Guid.NewGuid());
        Assert.Equal(100m, secondSale.Value);
    }

    [Fact]
    public async Task PurchaseReturn_BeyondTheInvoiceLayer_DoesNotTouchOtherBatches()
    {
        var itemId = Guid.NewGuid();
        var purchaseInvoiceId = Guid.NewGuid();
        var otherInvoiceId = Guid.NewGuid();

        using var context = NewContext();
        var fifo = new FifoCostService(context);

        // دفعة قديمة أرخص من دفعة الفاتورة اللي بنرجع منها.
        fifo.AddLayer(itemId, WarehouseId, 10m, 5m, new DateTime(2026, 11, 1), "PurchaseReceipt", otherInvoiceId, "PUR-OLD");
        fifo.AddLayer(itemId, WarehouseId, 3m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt", purchaseInvoiceId, "PUR-NEW");
        await context.SaveChangesAsync();

        // بنرجع 5 للمورد والفاتورة نفسها ماعندهاش غير 3: الناقص بسعر الفاتورة (10)،
        // والدفعة التانية ما تتلمسش.
        var returned = await fifo.ConsumeFromPurchaseAsync(
            itemId, WarehouseId, purchaseInvoiceId, 5m, 10m, "PurchaseReturn",
            new DateTime(2026, 12, 2), null, Guid.NewGuid());
        Assert.Equal(50m, returned.Value);

        await context.SaveChangesAsync();

        var layers = await context.InventoryCostLayers.AsNoTracking().OrderBy(l => l.UnitCost).ToListAsync();
        Assert.Equal(10m, layers[0].RemainingQuantity);
        Assert.Equal(0m, layers[1].RemainingQuantity);
    }

    [Fact]
    public async Task LegacyRestoredRow_IsTreatedAsClosed_AndNotRestoredAgain()
    {
        var itemId = Guid.NewGuid();
        var salesLineId = Guid.NewGuid();

        using var context = NewContext();
        var fifo = new FifoCostService(context);

        fifo.AddLayer(itemId, WarehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt");
        await context.SaveChangesAsync();

        var sold = await fifo.ConsumeAsync(
            itemId, WarehouseId, 10m, 99m, "SalesIssue", new DateTime(2026, 12, 2), null, salesLineId);
        Assert.Equal(100m, sold.Value);
        await context.SaveChangesAsync();

        // محاكاة سطر قديم اتعلّم «مرجّع» بالطريقة القديمة (بدون حركة عكسية).
        var legacyRow = await context.InventoryCostConsumptions.SingleAsync();
        legacyRow.MarkRestored();
        await context.SaveChangesAsync();

        // المرتجع بعد كده ما يرجعش كمية للطبقة تاني — بيتحسب بالمتوسط بس.
        var restored = await fifo.RestoreAsync(
            itemId, WarehouseId, salesLineId, 2m, 99m, "SalesReturn", new DateTime(2026, 12, 3));
        Assert.Equal(198m, restored.Value);

        await context.SaveChangesAsync();
        var layer = await context.InventoryCostLayers.AsNoTracking().SingleAsync();
        Assert.Equal(0m, layer.RemainingQuantity);
    }

    [Fact]
    public async Task ProfitReport_UsesTheCostRecordedAtSaleTime_NotTodaysAverage()
    {
        using var context = NewContext();
        var fifo = new FifoCostService(context);

        var piece = UnitOfMeasure.Create("قطعة", "ق", isBaseUnit: true);
        context.UnitOfMeasures.Add(piece);

        var item = Item.Create("ITM-COST-REPORT", "صنف تقرير الربح", 10m, 100m);
        var itemUnit = item.AddUnit(piece.Id, 1m, 10m, 100m);
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var invoice = SalesInvoice.Create(
            "SI-COST-1", new DateTime(2026, 12, 2, 10, 0, 0), null, WarehouseId, PaymentType.Cash);
        invoice.AddItem(item.Id, itemUnit.Id, 2m, 100m, 100m);
        invoice.MarkPosted();
        context.SalesInvoices.Add(invoice);
        await context.SaveChangesAsync();

        var salesLine = invoice.Items.Single();

        fifo.AddLayer(item.Id, WarehouseId, 10m, 10m, new DateTime(2026, 12, 1), "PurchaseReceipt", Guid.NewGuid());
        await context.SaveChangesAsync();

        var soldCost = await fifo.ConsumeAsync(
            item.Id, WarehouseId, 2m, 10m, "SalesIssue", invoice.InvoiceDate, invoice.Id, salesLine.Id);
        Assert.Equal(20m, soldCost.Value);
        await context.SaveChangesAsync();

        var stored = await context.InventoryCostConsumptions.AsNoTracking().ToListAsync();
        Assert.Single(stored);
        Assert.Equal("SalesIssue", stored[0].SourceType);
        Assert.Equal(salesLine.Id, stored[0].SourceLineId);

        // شراء جديد بسعر أعلى بعد البيع: متوسط الصنف بقى 13.8462
        item.ApplyPurchaseCost(8m, 5m, 20m, new DateTime(2026, 12, 10));
        await context.SaveChangesAsync();
        Assert.Equal(13.8462m, item.AverageCost);

        var handler = new GetItemProfitReportQueryHandler(
            new Repository<SalesInvoiceItem>(context),
            new Repository<InventoryCostConsumption>(context),
            new Repository<SalesReturnItem>(context));

        var result = await handler.Handle(
            new GetItemProfitReportQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var row = result.Value!.Rows.Single();
        Assert.Equal(200m, row.Revenue);
        Assert.Equal(20m, row.Cost);
        Assert.Equal(180m, row.Profit);
    }

    [Fact]
    public async Task ProfitReport_ShowsReturnsSeparately_AndSubtractsThemFromProfit()
    {
        using var context = NewContext();
        var fifo = new FifoCostService(context);

        var piece = UnitOfMeasure.Create("قطعة", "ق", isBaseUnit: true);
        context.UnitOfMeasures.Add(piece);

        var item = Item.Create("ITM-RET-PROFIT", "صنف مرتجع", 10m, 100m);
        var itemUnit = item.AddUnit(piece.Id, 1m, 10m, 100m);
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var invoice = SalesInvoice.Create(
            "SI-RET-1", new DateTime(2026, 12, 2, 10, 0, 0), null, WarehouseId, PaymentType.Cash);
        invoice.AddItem(item.Id, itemUnit.Id, 10m, 100m, 100m);
        invoice.MarkPosted();
        context.SalesInvoices.Add(invoice);
        await context.SaveChangesAsync();

        var salesLine = invoice.Items.Single();

        fifo.AddLayer(item.Id, WarehouseId, 10m, 6m, new DateTime(2026, 12, 1), "PurchaseReceipt", Guid.NewGuid());
        await context.SaveChangesAsync();

        var soldCost = await fifo.ConsumeAsync(
            item.Id, WarehouseId, 10m, 6m, "SalesIssue", invoice.InvoiceDate, invoice.Id, salesLine.Id);
        Assert.Equal(60m, soldCost.Value);
        await context.SaveChangesAsync();

        // مرتجع ٢ وحدات في نفس الفترة بسعر البيع نفسه.
        var salesReturn = SalesReturn.Create(
            "SR-RET-1", invoice.Id, WarehouseId, null, PaymentType.Cash, null, new DateTime(2026, 12, 5));
        salesReturn.AddItem(salesLine.Id, item.Id, itemUnit.Id, 2m, 100m);
        context.SalesReturns.Add(salesReturn);
        await context.SaveChangesAsync();

        var restored = await fifo.RestoreAsync(
            item.Id, WarehouseId, salesLine.Id, 2m, 6m, "SalesReturn", salesReturn.ReturnDate);
        Assert.Equal(12m, restored.Value);
        await context.SaveChangesAsync();

        var handler = new GetItemProfitReportQueryHandler(
            new Repository<SalesInvoiceItem>(context),
            new Repository<InventoryCostConsumption>(context),
            new Repository<SalesReturnItem>(context));

        var result = await handler.Handle(
            new GetItemProfitReportQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;
        var row = report.Rows.Single();

        // إجمالي البيع زي الأول.
        Assert.Equal(1000m, row.Revenue);
        Assert.Equal(60m, row.Cost);
        Assert.Equal(940m, row.Profit);

        // المرتجع ظاهر في أعمدة لوحدها.
        Assert.Equal(2m, row.ReturnsQuantity);
        Assert.Equal(200m, row.ReturnsRevenue);
        Assert.Equal(12m, row.ReturnsCost);

        // والصافي بعد المرتجعات.
        Assert.Equal(800m, row.NetRevenue);
        Assert.Equal(48m, row.NetCost);
        Assert.Equal(752m, row.NetProfit);
        Assert.Equal(800m, report.TotalNetRevenue);
        Assert.Equal(752m, report.TotalNetProfit);
        Assert.Equal(200m, report.TotalReturnsRevenue);
    }

    [Fact]
    public async Task ProfitReport_FallsBackToItemAverage_ForInvoicesWithoutCostMovements()
    {
        using var context = NewContext();

        var piece = UnitOfMeasure.Create("قطعة", "ق", isBaseUnit: true);
        context.UnitOfMeasures.Add(piece);

        var item = Item.Create("ITM-OLD", "صنف قديم", 7m, 100m);
        var itemUnit = item.AddUnit(piece.Id, 1m, 7m, 100m);
        item.SeedAverageCostFromOpeningStock(10m);
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var invoice = SalesInvoice.Create(
            "SI-OLD-1", new DateTime(2026, 12, 5, 10, 0, 0), null, WarehouseId, PaymentType.Cash);
        invoice.AddItem(item.Id, itemUnit.Id, 3m, 100m, 100m);
        invoice.MarkPosted();
        context.SalesInvoices.Add(invoice);
        await context.SaveChangesAsync();

        var handler = new GetItemProfitReportQueryHandler(
            new Repository<SalesInvoiceItem>(context),
            new Repository<InventoryCostConsumption>(context),
            new Repository<SalesReturnItem>(context));

        var result = await handler.Handle(
            new GetItemProfitReportQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
        var row = result.Value!.Rows.Single();
        Assert.Equal(21m, row.Cost);
    }
}
