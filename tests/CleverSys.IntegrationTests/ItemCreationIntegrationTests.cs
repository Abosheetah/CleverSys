using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Items;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class ItemCreationIntegrationTests(TestFixture fixture)
{
    /// <summary>
    /// إعادة إنتاج خطأ «إضافة صنف جديد»: شاشة الإنشاء ترسل معرّف وحدة القياس في
    /// حقل «الوحدة (اختياري)» للباركود، بينما القيد الأجنبي
    /// FK_ItemBarcodes_ItemUnits_ItemUnitId يُشير لسجل وحدة الصنف. يجب أن يربط
    /// الحفظ الباركود بسجلّ الوحدة المُنشأ حديثاً بدل ضرب القيد.
    /// </summary>
    [Fact]
    public async Task CreateItem_BarcodeBoundToItemUnit_SavesAndResolves()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var barcodes = scope.ServiceProvider.GetRequiredService<IRepository<ItemBarcode>>();
        var measures = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        var piece = await measures.Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await measures.Query().FirstAsync(u => u.Name == "كرتونة");

        var result = await sender.Send(new CreateItemCommand(
            Code: "ITM-UOM-1",
            Name: "صنف وحدات-1",
            MainCategoryId: null,
            SubCategoryId: null,
            BrandId: null,
            DefaultSupplierId: null,
            PurchaseUnitCost: 10m,
            DefaultSellingPrice: 100m,
            FinalSellingPrice: null,
            ProductionDate: null,
            ExpiryDate: null,
            Notes: null,
            Units:
            [
                new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m),
                new ItemUnitRequest(carton.Id, 2, 18m, 150m, 150m),
            ],
            Barcodes:
            [
                new BarcodeRequest("6290000000001", IsPrimary: true, carton.Id, "نكهة فراولة"),
            ],
            InitialStocks: []));

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);

        var saved = await barcodes.Query()
            .Include(b => b.ItemUnit)
            .SingleAsync(b => b.ItemId == result.Value.Id);

        Assert.NotNull(saved.ItemUnitId);
        Assert.Equal(carton.Id, saved.ItemUnit!.UnitOfMeasureId);
        Assert.Equal(2m, saved.ItemUnit.ConversionFactor);
    }

    /// <summary>
    /// وحدة باركود غير موجودة ضمن وحدات الصنف → فشل واضح بدل استثناء أجنبي خام.
    /// </summary>
    [Fact]
    public async Task CreateItem_BarcodeBoundToUnknownUnit_FriendlyFailure()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var measures = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        var piece = await measures.Query().FirstAsync(u => u.Name == "قطعة");

        var result = await sender.Send(new CreateItemCommand(
            Code: "ITM-UOM-2",
            Name: "صنف وحدات-2",
            MainCategoryId: null,
            SubCategoryId: null,
            BrandId: null,
            DefaultSupplierId: null,
            PurchaseUnitCost: 10m,
            DefaultSellingPrice: 100m,
            FinalSellingPrice: null,
            ProductionDate: null,
            ExpiryDate: null,
            Notes: null,
            Units: [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            Barcodes:
            [
                new BarcodeRequest("6290000000002", IsPrimary: true, Guid.NewGuid(), null),
            ],
            InitialStocks: []));

        Assert.False(result.IsSuccess);
        Assert.Contains("غير مطابقة", result.Error);
    }

    /// <summary>
    /// إعادة إنتاج خلل «مسح الباركود في نقطة البيع»: الاستعلام كان يضمّن
    /// Item→Barcodes في استعلام AsNoTracking يبدأ من ItemBarcode فيكوّن حلقة
    /// يرفضها EF Core (Cycles are not allowed in no-tracking queries)، فيسقط
    /// الشاشة. عند مسح باركود مسجّل يجب أن ينجح البحث ويُرجِع نفس الصنف
    /// مع وحدة الباركود المفضّلة.
    /// </summary>
    [Fact]
    public async Task FindItemByBarcode_RegisteredBarcode_ResolvesWithoutNoTrackingCycle()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var measures = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        var piece = await measures.Query().FirstAsync(u => u.Name == "قطعة");
        var carton = await measures.Query().FirstAsync(u => u.Name == "كرتونة");

        const string barcode = "8002660039354";

        var created = await sender.Send(new CreateItemCommand(
            Code: "ITM-SCAN-1",
            Name: "صنف سكان-1",
            MainCategoryId: null,
            SubCategoryId: null,
            BrandId: null,
            DefaultSupplierId: null,
            PurchaseUnitCost: 5m,
            DefaultSellingPrice: 20m,
            FinalSellingPrice: null,
            ProductionDate: null,
            ExpiryDate: null,
            Notes: null,
            Units:
            [
                new ItemUnitRequest(piece.Id, 1, 5m, 20m, 20m),
                new ItemUnitRequest(carton.Id, 12, 55m, 220m, 220m),
            ],
            Barcodes:
            [
                new BarcodeRequest(barcode, IsPrimary: true, carton.Id, null),
            ],
            InitialStocks: []));

        Assert.True(created.IsSuccess, created.Error);
        Assert.NotNull(created.Value);

        var lookup = await sender.Send(new FindItemByBarcodeQuery(barcode));

        Assert.True(lookup.IsSuccess, lookup.Error);
        Assert.Equal(created.Value.Id, lookup.Value.Item.Id);

        var resolvedUnit = lookup.Value.Item.Units.FirstOrDefault(u => u.Id == lookup.Value.ItemUnitId);
        Assert.NotNull(resolvedUnit);
        Assert.Equal(carton.Id, resolvedUnit.UnitOfMeasureId);
    }
}