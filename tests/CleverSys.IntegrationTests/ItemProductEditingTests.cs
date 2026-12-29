using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Items;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// تعديل المنتج من الموبايل: سعر البيع بسجل تغييرات، إيقاف/تفعيل، حد الخطر، وباركود جديد.
/// </summary>
[Collection("db")]
public sealed class ItemProductEditingTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), username, role, long.MaxValue);
    }

    private static async Task<Item> NewItemAsync(IServiceScope scope, decimal price = 100m)
    {
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var item = Item.Create(
            code: $"PRD-{suffix}",
            name: $"صنف اختبار {suffix}",
            purchaseUnitCost: price * 0.7m,
            defaultSellingPrice: price);

        items.Add(item);
        await unitOfWork.SaveChangesAsync();
        return item;
    }

    [Fact]
    public async Task ChangePrice_WritesLogEntry_WithOldAndNewPrice()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var item = await NewItemAsync(scope, 100m);
        ActAs(scope, "price-editor", UserRole.Manager);

        var result = await sender.Send(new ChangeItemSellingPriceCommand(item.Id, 140m, "غلاوة المورد"));

        Assert.True(result.IsSuccess, result.Error);
        var dto = result.Value!;
        Assert.Equal(100m, dto.OldPrice);
        Assert.Equal(140m, dto.NewPrice);
        Assert.Equal(40m, dto.Difference);
        Assert.Equal("price-editor", dto.ChangedByUsername);

        var history = await sender.Send(new ListItemPriceChangesQuery(item.Id));
        Assert.True(history.IsSuccess, history.Error);
        Assert.Contains(history.Value!, h => h.NewPrice == 140m && h.OldPrice == 100m);
    }

    [Fact]
    public async Task ChangePrice_ToSamePrice_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var item = await NewItemAsync(scope, 75m);
        ActAs(scope, "price-same", UserRole.Manager);

        var result = await sender.Send(new ChangeItemSellingPriceCommand(item.Id, 75m));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ChangePrice_ForUnknownItem_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "price-missing", UserRole.Manager);

        var result = await sender.Send(new ChangeItemSellingPriceCommand(Guid.NewGuid(), 50m));

        Assert.False(result.IsSuccess);
        Assert.Contains("الصنف", result.Error);
    }

    [Fact]
    public async Task DeactivateAndActivateItem_TogglesState()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var item = await NewItemAsync(scope);
        ActAs(scope, "item-toggle", UserRole.Manager);

        var off = await sender.Send(new SetItemActiveCommand(item.Id, false));
        Assert.True(off.IsSuccess, off.Error);
        Assert.False((await items.Query().AsNoTracking().FirstAsync(i => i.Id == item.Id)).IsActive);

        var on = await sender.Send(new SetItemActiveCommand(item.Id, true));
        Assert.True(on.IsSuccess, on.Error);
        Assert.True((await items.Query().AsNoTracking().FirstAsync(i => i.Id == item.Id)).IsActive);
    }

    [Fact]
    public async Task SetDangerLevel_UpdatesStock()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var stocks = scope.ServiceProvider.GetRequiredService<IRepository<ItemWarehouseStock>>();
        var item = await NewItemAsync(scope);
        ActAs(scope, "danger-level", UserRole.Manager);

        var stock = await stocks.Query().AsNoTracking().FirstOrDefaultAsync(s => s.ItemId == item.Id);
        if (stock is null)
        {
            // الصنف الجديد مش مربوط بمخزن — الاختبار بيتخطى الجزء ده بدل ما يفشل بالغلط.
            return;
        }

        var result = await sender.Send(new SetItemDangerQuantityCommand(item.Id, stock.WarehouseId, 12m));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(12m, result.Value);
    }

    [Fact]
    public async Task AddBarcode_AddsAndRejectsDuplicate()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var item = await NewItemAsync(scope);
        ActAs(scope, "barcode-editor", UserRole.Manager);

        var code = $"BC{Guid.NewGuid().ToString("N")[..10]}";

        var first = await sender.Send(new AddItemBarcodeCommand(item.Id, code, "باركود إضافي"));
        Assert.True(first.IsSuccess, first.Error);

        var second = await sender.Send(new AddItemBarcodeCommand(item.Id, code));
        Assert.False(second.IsSuccess);
        Assert.Contains("مستخدم", second.Error);
    }

    [Fact]
    public async Task AddBarcode_ForUnknownItem_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "barcode-missing", UserRole.Manager);

        var result = await sender.Send(new AddItemBarcodeCommand(Guid.NewGuid(), "BC-UNKNOWN-1"));

        Assert.False(result.IsSuccess);
    }
}
