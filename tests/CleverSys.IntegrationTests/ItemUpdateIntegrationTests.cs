using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Items;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class ItemUpdateIntegrationTests(TestFixture fixture)
{
    /// <summary>
    /// تعديل صنف موجود يجب أن يُحدّث وحدته في مكانها (نفس المعرّف الذي تُشير إليه
    /// فواتير المبيعات/المشتريات) وأن يربط الباركود بنفس سجل الوحدة.
    /// </summary>
    [Fact]
    public async Task UpdateItem_ExistingUnitKeepsIdentity_AndBarcodeResolvesToIt()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-1", "صنف تحديث", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000101", true, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var originalUnitId = created.Value.Units[0].Id;
        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف معدّل", null, null, null, null,
            12m, 120m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 12m, 120m, 120m)],
            [new BarcodeRequest("6290000000101", true, piece.Id, null, created.Value.Barcodes[0].Id)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.Equal(originalUnitId, result.Value.Units[0].Id);
        Assert.Equal(originalUnitId, result.Value.Barcodes[0].ItemUnitId);

        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Units).SingleAsync(i => i.Id == created.Value.Id);
        Assert.Equal(originalUnitId, Assert.Single(persisted.Units).Id);
    }

    [Fact]
    public async Task UpdateItem_BarcodeUnitOfMeasureResolvesToItemUnit()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var measures = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        var piece = await measures.Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await measures.Query().FirstAsync(u => u.Name == "كرتونة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-2", "صنف باركود وحدة", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
             new ItemUnitRequest(carton.Id, 2, 18m, 150m, 150m)],
            [new BarcodeRequest("6290000000202", true, carton.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var cartonUnitId = created.Value.Units.Single(u => u.UnitOfMeasureId == carton.Id).Id;
        var barcodeId = created.Value.Barcodes[0].Id;

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف باركود وحدة معدّل", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
             new ItemUnitRequest(carton.Id, 2, 20m, 160m, 160m)],
            [new BarcodeRequest("6290000000202", true, carton.Id, null, barcodeId)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);

        var cartonUnit = result.Value.Units.Single(u => u.UnitOfMeasureId == carton.Id);
        Assert.Equal(cartonUnitId, cartonUnit.Id);
        Assert.Equal(2m, cartonUnit.ConversionFactor);
        Assert.Equal(cartonUnit.Id, Assert.Single(result.Value.Barcodes).ItemUnitId);
    }

    [Fact]
    public async Task UpdateItem_EditedBarcodeKeepsItsRowId()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-3", "صنف باركودين", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000303", true, piece.Id),
             new BarcodeRequest("6290000000304", false, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var editedId = created.Value.Barcodes.Single(b => b.Barcode == "6290000000303").Id;
        var untouchedId = created.Value.Barcodes.Single(b => b.Barcode == "6290000000304").Id;

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف باركودين معدّل", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000399", true, piece.Id, "نكهة فراولة", editedId),
             new BarcodeRequest("6290000000304", false, piece.Id, null, untouchedId)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.Barcodes.Count);

        var edited = Assert.Single(result.Value.Barcodes, b => b.Id == editedId);
        Assert.Equal("6290000000399", edited.Barcode);
        Assert.Equal("نكهة فراولة", edited.Description);
        Assert.Contains(result.Value.Barcodes, b => b.Id == untouchedId && b.Barcode == "6290000000304");
    }

    /// <summary>
    /// Reusing a stale barcode's value for another row in the same save must not
    /// trip the unique index while the stale row is still present.
    /// </summary>
    [Fact]
    public async Task UpdateItem_ReusedStaleBarcodeValue_Succeeds()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-4", "صنف باركود مكرر", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000404", true, piece.Id),
             new BarcodeRequest("6290000000405", false, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var originalUnitId = created.Value.Units[0].Id;
        var first = created.Value.Barcodes.Single(b => b.Barcode == "6290000000404");
        var stale = created.Value.Barcodes.Single(b => b.Barcode == "6290000000405");

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف باركود مكرر معدّل", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest(stale.Barcode, true, piece.Id, null, first.Id)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);

        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Units)
            .Include(i => i.Barcodes)
            .SingleAsync(i => i.Id == created.Value.Id);
        var persistedBarcode = Assert.Single(persisted.Barcodes);
        Assert.Equal(stale.Barcode, persistedBarcode.Barcode);
        Assert.Equal(originalUnitId, Assert.Single(persisted.Units).Id);
    }

    [Fact]
    public async Task UpdateItem_ZeroUnitConversionFactor_ReturnsArabicFailure()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "كرتونة");

        var result = await sender.Send(new UpdateItemCommand(Guid.NewGuid(), "صنف", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
             new ItemUnitRequest(carton.Id, 0, 20m, 160m, 160m)], []));

        Assert.False(result.IsSuccess);
        Assert.Contains("معامل تحويل الوحدة", result.Error);
    }

    [Fact]
    public async Task UpdateItem_NegativeUnitPrices_ReturnArabicFailure()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "كرتونة");

        var result = await sender.Send(new UpdateItemCommand(Guid.NewGuid(), "صنف", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
             new ItemUnitRequest(carton.Id, 2, -1m, -2m, 160m)], []));

        Assert.False(result.IsSuccess);
        Assert.Contains("تكلفة الشراء", result.Error);
        Assert.Contains("سعر البيع", result.Error);
    }

    /// <summary>
    /// Adding a barcode during an edit must INSERT a new row. EF tracks the
    /// client-generated Guid key as an existing row when the entity is reached
    /// through a tracked parent, which used to produce a zero-row UPDATE.
    /// </summary>
    [Fact]
    public async Task UpdateItem_NewBarcodeRow_IsInserted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-5", "صنف باركود جديد", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000505", true, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف باركود جديد معدّل", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000505", true, piece.Id, null, created.Value.Barcodes[0].Id),
             new BarcodeRequest("6290000000506", false, piece.Id)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.Barcodes.Count);

        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Barcodes)
            .SingleAsync(i => i.Id == created.Value.Id);
        Assert.Equal(2, persisted.Barcodes.Count);
        Assert.Contains(persisted.Barcodes, b => b.Barcode == "6290000000506");
    }

    /// <summary>
    /// Legacy items may have no barcode rows. The SKU fallback creates one during
    /// the edit; that new row must be inserted, not updated.
    /// </summary>
    [Fact]
    public async Task UpdateItem_ItemWithoutBarcodes_AddsSkuFallbackBarcode()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var barcodes = scope.ServiceProvider.GetRequiredService<IRepository<ItemBarcode>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-6", "صنف بلا باركود", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000606", true, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var existingBarcode = await barcodes.Query().SingleAsync(b => b.ItemId == created.Value.Id);
        barcodes.Remove(existingBarcode);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف بلا باركود معدّل", null, null, null, null,
            11m, 110m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 11m, 110m, 110m)], []));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Barcodes)
            .SingleAsync(i => i.Id == created.Value.Id);
        var fallback = Assert.Single(persisted.Barcodes);
        Assert.Equal("ITM-UPD-6", fallback.Barcode);
        Assert.True(fallback.IsPrimary);
    }

    /// <summary>
    /// Adding a unit of measure during an edit must also INSERT its ItemUnit row.
    /// </summary>
    [Fact]
    public async Task UpdateItem_NewUnitOfMeasure_IsInserted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var measures = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var piece = await measures.Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await measures.Query().FirstAsync(u => u.Name == "كرتونة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-7", "صنف وحدة جديدة", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000707", true, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف وحدة جديدة معدّل", null, null, null, null,
            10m, 100m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
             new ItemUnitRequest(carton.Id, 12, 120m, 1200m, 1200m)],
            [new BarcodeRequest("6290000000707", true, piece.Id, null, created.Value.Barcodes[0].Id)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.Units.Count);

        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Units)
            .SingleAsync(i => i.Id == created.Value.Id);
        Assert.Equal(2, persisted.Units.Count);
        Assert.Contains(persisted.Units, u => u.UnitOfMeasureId == carton.Id && u.ConversionFactor == 12m);
    }

    [Fact]
    public async Task UpdateItem_ExpiryBeforeProduction_FriendlyFailure()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var result = await sender.Send(new UpdateItemCommand(Guid.NewGuid(), "صنف", null, null, null, null,
            0m, 1m, null, new DateOnly(2026, 6, 1), new DateOnly(2026, 5, 1), null, true,
            [new ItemUnitRequest(piece.Id, 1, 0m, 1m)], []));

        Assert.False(result.IsSuccess);
        Assert.Contains("تاريخ الانتهاء", result.Error);
    }
}
