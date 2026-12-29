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
/// باركود أساسي، وصنفين بنفس الكود (واحد منهم بيحجز كود التاني كباركود أساسي).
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
    /// صنف مالوش باركود متسجل: الحفظ بيحوّل كود الصنف لباركود أساسي، ولازم الحالة دي
    /// تنجح وتفضل بنفس الباركود بدل ما ترمي duplicate key.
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
    public async Task UpdateItem_BarcodeOfAnotherItem_ReturnsArabicMessageNamingTheOwner()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var piece = await PieceIdAsync(scope);

        var holderCode = NewCode("ITM-");
        var holderBarcode = NewCode("BC-");
        var holder = await CreateAsync(sender, holderCode, piece, holderBarcode);
        Assert.True(holder.IsSuccess, holder.Error);

        var created = await CreateAsync(sender, NewCode("ITM-"), piece, NewCode("BC-"));
        Assert.True(created.IsSuccess, created.Error);
        var item = created.Value!;

        var requests = AsRequests(item, piece);
        requests[0] = requests[0] with { Barcode = holderBarcode };

        var result = await sender.Send(EditCommand(item, piece, requests));

        Assert.False(result.IsSuccess);
        Assert.Contains(holderCode, result.Error);
        Assert.DoesNotContain("سجل مكرر", result.Error);
    }

    /// <summary>
    /// بيانات قديمة: صنف بكود X وبدون صفوف باركود، وصنف تاني بيحجز X كباركود.
    /// لما الأول يتعدّل، الكود بيرجع باركود أساسي افتراضي، فبيصطدم بالباركود المحجوز،
    /// وكان بيرمي duplicate key من غير ما يقول السبب.
    ///
    /// ملاحظة: سيناريو «صنفين بنفس الكود» مستحيل في القاعدة — فيه فهرس فريد
    /// IX_Items_Code من أول هجرة، فأي محاولة إدخال مكرر بترمي DbUpdateException.
    /// الاختبار ده بيغطي الحالة اللي بتوصل فعلاً للفحص.
    /// </summary>
    [Fact]
    public async Task UpdateItem_CodeUsedAsAnotherItemsBarcode_ReturnsMessageNamingTheOtherItem()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var piece = await PieceIdAsync(scope);

        var code = NewCode("DUP-");
        var first = await CreateAsync(sender, NewCode("OWN-"), piece, code);
        Assert.True(first.IsSuccess, first.Error);

        // صنف قديم بكود يساوي الباركود المحجوز، ومتسجل مباشرة في القاعدة بدون صفوف باركود
        // (زي بيانات سبقت قاعدة «الكود بيرجع باركود أساسي»).
        var legacy = Item.Create(code, "صنف قديم بنفس الكود", 10m, 100m);
        legacy.AddUnit(piece, 1, 10m, 100m);
        items.Add(legacy);
        await unitOfWork.SaveChangesAsync();

        var dto = await sender.Send(new GetItemQuery(legacy.Id));
        Assert.True(dto.IsSuccess, dto.Error);

        var result = await sender.Send(EditCommand(dto.Value!, piece, [], "اسم جديد"));

        Assert.False(result.IsSuccess);
        Assert.Contains(code, result.Error);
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
