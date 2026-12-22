using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Items;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// حالات حفظ الصنف اللي كانت بتنتهي برسالة «تعذّر الحفظ: سجل مكرر — الكود أو الباركود
/// يجب أن يكون فريداً» من الفهرس الفريد على ItemBarcodes:
/// تعديل من غير أي تغيير في الباركود، تبديل الباركود الأساسي، طلب فيه أكتر من
/// باركود أساسي، وباركود أساسي افتراضي (كود الصنف) محجوز لصنف تاني.
/// </summary>
[Collection("db")]
public sealed class ItemBarcodeUniquenessTests(TestFixture fixture)
{
    private static string NewCode(string prefix) => prefix + Guid.NewGuid().ToString("N")[..12];

    private static async Task<Guid> PieceIdAsync(IServiceScope scope) =>
        (await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة")).Id;

    private static List<ItemUnitRequest> BaseUnit(Guid piece) =>
        [new ItemUnitRequest(piece, 1, 10m, 100m, 100m)];

    private static Task<CleverSys.Shared.Result<ItemDto>> CreateAsync(
        ISender sender, string code, Guid piece, params string[] barcodes)
    {
        var requests = barcodes
            .Select((value, index) => new BarcodeRequest(value, index == 0, piece))
            .ToList();

        return sender.Send(new CreateItemCommand(code, $"صنف {code}", null, null, null, null,
            10m, 100m, null, null, null, null, BaseUnit(piece), requests, []));
    }

    /// <summary>يبني أمر تعديل من بيانات الصنف الحالية، مع تعديل الباركودات لو المطلوب.</summary>
    private static UpdateItemCommand EditCommand(
        ItemDto item, Guid piece, IEnumerable<BarcodeRequest> barcodes, string? name = null) =>
        new(item.Id,
            name ?? item.Name,
            item.MainCategoryId,
            item.SubCategoryId,
            item.BrandId,
            item.DefaultSupplierId,
            item.PurchaseUnitCost,
            item.DefaultSellingPrice,
            item.FinalSellingPrice,
            item.ProductionDate,
            item.ExpiryDate,
            item.Notes,
            item.IsActive,
            BaseUnit(piece),
            barcodes.ToList(),
            item.IsWeighed,
            item.WeightCode);

    private static List<BarcodeRequest> AsRequests(ItemDto item, Guid piece) =>
        item.Barcodes
            .Select(b => new BarcodeRequest(b.Barcode, b.IsPrimary, piece, b.Description, b.Id))
            .ToList();

    [Fact]
    public async Task UpdateItem_ChangingOnlyTheName_Succeeds()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var created = await CreateAsync(sender, NewCode("ITM-"), piece, NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;

        var result = await sender.Send(EditCommand(item, piece, AsRequests(item, piece), "اسم جديد"));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("اسم جديد", result.Value!.Name);
        Assert.Equal(item.Barcodes.Single().Barcode, result.Value!.Barcodes.Single().Barcode);
    }

    /// <summary>
    /// صنف مالوش باركود متسجل: الحفظ بيحوّل كود الصنف لباركود أساسي. الحالة دي كانت
    /// بترمي duplicate key لو القيمة محجوزة، ولازم دلوقتي تنجح لما القيمة فاضية.
    /// </summary>
    [Fact]
    public async Task UpdateItem_ItemWithoutBarcode_KeepsSkuAsPrimaryBarcode()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var code = NewCode("ITM-");
        var created = await CreateAsync(sender, code, piece);
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;
        Assert.Equal(code, item.Barcodes.Single().Barcode);

        var result = await sender.Send(EditCommand(item, piece, [], "اسم تاني"));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(code, result.Value!.Barcodes.Single().Barcode);
        Assert.True(result.Value!.Barcodes.Single().IsPrimary);
    }

    [Fact]
    public async Task UpdateItem_SwitchingPrimaryBarcode_LeavesExactlyOnePrimary()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var created = await CreateAsync(sender, NewCode("ITM-"), piece, NewCode("BC-"), NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;
        var oldPrimary = item.Barcodes.Single(b => b.IsPrimary);
        var newPrimary = item.Barcodes.Single(b => !b.IsPrimary);

        var requests = new List<BarcodeRequest>
        {
            new(oldPrimary.Barcode, false, piece, oldPrimary.Description, oldPrimary.Id),
            new(newPrimary.Barcode, true, piece, newPrimary.Description, newPrimary.Id),
        };

        var result = await sender.Send(EditCommand(item, piece, requests));

        Assert.True(result.IsSuccess, result.Error);
        var primary = Assert.Single(result.Value!.Barcodes.Where(b => b.IsPrimary));
        Assert.Equal(newPrimary.Id, primary.Id);
    }

    /// <summary>
    /// الشاشة ممكن تبعت صفّين معلّمين كأساسيين في نفس الحفظ؛ الفهرس الفريد بيرفض ده،
    /// فالمطلوب إن الحفظ ينجح بباركود أساسي واحد بدل ما يرمي «سجل مكرر».
    /// </summary>
    [Fact]
    public async Task UpdateItem_TwoBarcodesMarkedPrimaryInRequest_LeavesExactlyOnePrimary()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var created = await CreateAsync(sender, NewCode("ITM-"), piece, NewCode("BC-"), NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;

        var requests = item.Barcodes
            .Select(b => new BarcodeRequest(b.Barcode, true, piece, b.Description, b.Id))
            .ToList();

        var result = await sender.Send(EditCommand(item, piece, requests));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Single(result.Value!.Barcodes.Where(b => b.IsPrimary));
    }

    [Fact]
    public async Task UpdateItem_BarcodeOfAnotherItem_ReturnsArabicMessage()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var holderBarcode = NewCode("BC-");
        var holder = await CreateAsync(sender, NewCode("ITM-"), piece, holderBarcode);
        Assert.True(holder.IsSuccess, holder.Error);

        var created = await CreateAsync(sender, NewCode("ITM-"), piece, NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;

        var requests = AsRequests(item, piece);
        requests[0] = requests[0] with { Barcode = holderBarcode };

        var result = await sender.Send(EditCommand(item, piece, requests));

        Assert.False(result.IsSuccess);
        Assert.Contains("مسجّل مسبقاً", result.Error);
        Assert.DoesNotContain("سجل مكرر", result.Error);
    }

    /// <summary>
    /// كود الصنف نفسه محجوز كباركود لصنف تاني: تحويل الكود لباركود أساسي تلقائي
    /// لازم يرجع رسالة مفهومة، مش duplicate key من القاعدة.
    /// </summary>
    [Fact]
    public async Task UpdateItem_DefaultSkuBarcodeHeldByAnotherItem_ReturnsArabicMessage()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var sku = NewCode("ITM-");
        var created = await CreateAsync(sender, sku, piece, NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;

        // صنف تاني حاجز كود الصنف ده كباركود.
        var holder = await CreateAsync(sender, NewCode("ITM-"), piece, sku);
        Assert.True(holder.IsSuccess, holder.Error);

        var result = await sender.Send(EditCommand(item, piece, [], "اسم جديد"));

        Assert.False(result.IsSuccess);
        Assert.Contains("كود الصنف", result.Error);
        Assert.DoesNotContain("سجل مكرر", result.Error);
    }

    [Fact]
    public async Task CreateItem_DefaultSkuBarcodeHeldByAnotherItem_ReturnsArabicMessage()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var sku = NewCode("ITM-");
        var holder = await CreateAsync(sender, NewCode("ITM-"), piece, sku);
        Assert.True(holder.IsSuccess, holder.Error);

        var result = await CreateAsync(sender, sku, piece);

        Assert.False(result.IsSuccess);
        Assert.Contains("كود الصنف", result.Error);
        Assert.DoesNotContain("سجل مكرر", result.Error);
    }
}
