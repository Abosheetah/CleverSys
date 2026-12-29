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
/// أسعار الجملة والتجزئة: سعرين للوحدة، وسعر الجملة بيتسجل ويتقرأ صح.
/// </summary>
[Collection("db")]
public sealed class ItemWholesalePriceTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), username, role, long.MaxValue);
    }

    private static async Task<(Item Item, ItemUnit Unit)> NewItemWithUnitAsync(IServiceScope scope, decimal retail = 100m)
    {
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var item = Item.Create(
            code: $"WS-{suffix}",
            name: $"صنف جملة {suffix}",
            purchaseUnitCost: retail * 0.6m,
            defaultSellingPrice: retail);

        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var unit = ItemUnit.Create(item.Id, piece.Id, conversionFactor: 1m, purchaseCost: retail * 0.6m, defaultSellingPrice: retail);
        scope.ServiceProvider.GetRequiredService<IRepository<ItemUnit>>().Add(unit);
        await unitOfWork.SaveChangesAsync();

        return (item, unit);
    }

    [Fact]
    public async Task SetWholesalePrice_SavesAndReadsBack()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var (_, unit) = await NewItemWithUnitAsync(scope, 100m);
        ActAs(scope, "wholesale-editor", UserRole.Manager);

        var set = await sender.Send(new SetItemUnitWholesalePriceCommand(unit.Id, 80m));
        Assert.True(set.IsSuccess, set.Error);
        Assert.Equal(80m, set.Value);

        var prices = await sender.Send(new GetItemUnitPricesQuery(unit.Id));
        Assert.True(prices.IsSuccess, prices.Error);
        Assert.Equal(100m, prices.Value!.RetailPrice);
        Assert.Equal(80m, prices.Value.WholesalePrice);
    }

    [Fact]
    public async Task ClearingWholesalePrice_FallsBackToRetail()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var (_, unit) = await NewItemWithUnitAsync(scope, 60m);
        ActAs(scope, "wholesale-clear", UserRole.Manager);

        await sender.Send(new SetItemUnitWholesalePriceCommand(unit.Id, 50m));
        var cleared = await sender.Send(new SetItemUnitWholesalePriceCommand(unit.Id, null));

        Assert.True(cleared.IsSuccess, cleared.Error);
        Assert.Null(cleared.Value);

        var prices = await sender.Send(new GetItemUnitPricesQuery(unit.Id));
        Assert.Null(prices.Value!.WholesalePrice);
        Assert.Equal(60m, prices.Value.RetailPrice);
    }

    [Fact]
    public async Task NegativeWholesalePrice_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var (_, unit) = await NewItemWithUnitAsync(scope);
        ActAs(scope, "wholesale-negative", UserRole.Manager);

        var result = await sender.Send(new SetItemUnitWholesalePriceCommand(unit.Id, -5m));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task UnknownUnit_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "wholesale-missing", UserRole.Manager);

        var result = await sender.Send(new SetItemUnitWholesalePriceCommand(Guid.NewGuid(), 10m));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ItemDetails_IncludeWholesalePricePerUnit()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var (item, unit) = await NewItemWithUnitAsync(scope, 90m);
        ActAs(scope, "wholesale-item", UserRole.Manager);

        await sender.Send(new SetItemUnitWholesalePriceCommand(unit.Id, 75m));

        var details = await sender.Send(new GetItemQuery(item.Id));
        Assert.True(details.IsSuccess, details.Error);
        Assert.Contains(details.Value!.Units, u => u.Id == unit.Id && u.WholesalePrice == 75m);
    }
}
